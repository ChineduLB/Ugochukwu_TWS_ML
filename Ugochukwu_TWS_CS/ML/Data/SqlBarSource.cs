using Dapper;
using log4net;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.Data;
using System.Runtime.CompilerServices;
using Ugochukwu_TWS_CS.ML.Models;
using Ugochukwu_TWS_CS.ML.Options;

namespace ScalpingMlLabeler.Data
{
    public interface ISqlBarSource
    {
        // Baseline: stream by explicit time range
        IAsyncEnumerable<BarRecord> StreamBarsAsync(
            IEnumerable<string> symbols,
            DateTime startEst,
            DateTime endEst,
            CancellationToken ct);

        // Weekly/rolling: stream only “high RVOL” days (either by threshold or Top-N per symbol)
        // If topNPerSymbol is provided (not null), it overrides minAvgRvol.
        IAsyncEnumerable<BarRecord> StreamBarsHighRvolAsync(
            IEnumerable<string> symbols,
            int daysBack,
            double? minAvgRvol,
            int? topNPerSymbol,
            CancellationToken ct);
    }

    public sealed class SqlBarSource : ISqlBarSource
    {
        private readonly string _connString;
        private readonly ILog _log = LogManager.GetLogger(typeof(SqlBarSource));
        private readonly BarSourceOptions _opt;

        // ---------- Base (range) SQL ----------
        private const string SqlRange = @"
SELECT
  Symbol, BarTime,
  OpenPrice, HighPrice, LowPrice, ClosePrice, Volume,
  VWAP, UpperVwap, LowerVwap, EmaShort, EmaMid, RSI, ATR, RVOL, LiquidityTier, LastTradedPrice,
  BestBidPrice, BestAskPrice, BestBidSize, BestAskSize,
  ObiImbalance, ObiTotalBidVolume, ObiTotalAskVolume, ObiTimestampUtc,
  OrderBookBias, BaseObiThreshold, AdjustedObiThreshold,
  MaxSpreadFrac, AvgSpreadFrac, TotalVolumeObi,
  HasBbo, RealSpreadFraction, SynthSpreadHLFrac, SpreadFraction_Final
FROM dbo.ML_Bars_RTH_Enriched WITH (NOLOCK)
WHERE Symbol IN (SELECT value FROM STRING_SPLIT(@symbolsCsv, ','))
 AND CAST(BarTime AS date) IN ('2025-09-23','2025-07-02','2025-07-07','2025-07-10','2025-07-11','2025-07-08','2025-09-25','2025-09-26')
ORDER BY Symbol, BarTime;";

        // ---------- Weekly / High-RVOL SQL ----------
        // Computes per-day RVOL summary (last @daysBack days, RTH only), then
        // either takes Top-N per symbol OR filters by @minAvgRVOL, and finally
        // streams bars from ML_Bars_RTH_Enriched only for those (Symbol, TradeDate).
        private const string SqlHighRvol = @"
;WITH sym AS (
    SELECT TRIM(value) AS Symbol
    FROM STRING_SPLIT(@symbolsCsv, ',')
    WHERE TRIM(value) <> ''
),
d AS (
    SELECT
        h.Symbol,
        CAST(h.BarTime AS DATE) AS TradeDate,
        AVG(h.RVOL)   AS AvgRVOL,
        SUM(h.Volume) AS DayVol
    FROM dbo.HistoricalData h WITH (NOLOCK)
    JOIN sym s ON s.Symbol = h.Symbol
    WHERE h.BarTime >= DATEADD(DAY, -@daysBack, CAST(GETDATE() AS DATE))  -- EST in your DB
      AND h.BarTime <  DATEADD(DAY, 1, CAST(GETDATE() AS DATE))
      AND DATEPART(WEEKDAY, h.BarTime) BETWEEN 2 AND 6                     -- Mon–Fri, locale-safe
      AND CONVERT(time, h.BarTime) BETWEEN '09:30:00' AND '16:00:00'       -- RTH only (EST)
    GROUP BY h.Symbol, CAST(h.BarTime AS DATE)
),
ranked AS (
    SELECT
        d.*,
        ROW_NUMBER() OVER (
            PARTITION BY d.Symbol
            ORDER BY d.AvgRVOL DESC, d.DayVol DESC, d.TradeDate DESC
        ) AS rn
    FROM d
),
picked AS (
    SELECT *
    FROM ranked
    WHERE (@topNPerSymbol IS NOT NULL AND rn <= @topNPerSymbol)
       OR (@topNPerSymbol IS NULL AND ranked.AvgRVOL >= @minAvgRVOL)       -- <- FIXED (ranked.AvgRVOL)
)
SELECT
  e.Symbol, e.BarTime,
  e.OpenPrice, e.HighPrice, e.LowPrice, e.ClosePrice, e.Volume,
  e.VWAP, e.UpperVwap, e.LowerVwap, e.EmaShort, e.EmaMid, e.RSI, e.ATR, e.RVOL, e.LiquidityTier, e.LastTradedPrice,
  e.BestBidPrice, e.BestAskPrice, e.BestBidSize, e.BestAskSize,
  e.ObiImbalance, e.ObiTotalBidVolume, e.ObiTotalAskVolume, e.ObiTimestampUtc,
  e.OrderBookBias, e.BaseObiThreshold, e.AdjustedObiThreshold,
  e.MaxSpreadFrac, e.AvgSpreadFrac, e.TotalVolumeObi,
  e.HasBbo, e.RealSpreadFraction, e.SynthSpreadHLFrac, e.SpreadFraction_Final
FROM dbo.ML_Bars_RTH_Enriched e WITH (NOLOCK)
JOIN picked p
  ON p.Symbol = e.Symbol
 AND p.TradeDate = CAST(e.BarTime AS DATE)
WHERE e.Symbol IN (SELECT Symbol FROM sym)
ORDER BY e.Symbol, e.BarTime;
";


        public SqlBarSource(IOptions<BarSourceOptions> opt, IConfiguration cfg)
        {
            _opt = opt.Value;
            _connString = cfg.GetConnectionString("TradingDb")
                          ?? throw new Exception("Missing ConnectionStrings:TradingDb");

            if (_opt.Symbols is null || _opt.Symbols.Length == 0)
                throw new InvalidOperationException("BarSource.Symbols is empty. Populate appsettings.json:BarSource:Symbols.");

            if (_opt.StartEst.Year < 1900 || _opt.EndEst.Year < 1900)
                throw new InvalidOperationException("BarSource StartEst/EndEst not set. Populate appsettings.json:BarSource:StartEst/EndEst.");

            if (_opt.EndEst <= _opt.StartEst)
                throw new InvalidOperationException("BarSource EndEst must be after StartEst.");
        }

        // ---------------- Baseline range reader ----------------
        public async IAsyncEnumerable<BarRecord> StreamBarsAsync(
            IEnumerable<string> symbols,
            DateTime startEst,
            DateTime endEst,
            [EnumeratorCancellation] CancellationToken ct)
        {
            var endExclusive = endEst;
            var symbolsCsv = string.Join(",", symbols);
            _log.Info($"SqlBarSource.Range: Symbols=[{symbolsCsv}] Start={startEst:o} EndExclusive={endExclusive:o}");

            await foreach (var br in StreamWithSqlAsync(
                SqlRange,
                new[]
                {
                    new SqlParameter("@symbolsCsv", SqlDbType.NVarChar){ Value = symbolsCsv },
                    new SqlParameter("@startEst",   SqlDbType.DateTime2){ Value = startEst },
                    new SqlParameter("@endExclusive",SqlDbType.DateTime2){ Value = endExclusive },
                },
                ct))
            {
                yield return br;
            }
        }

        // ---------------- Weekly / High-RVOL reader ----------------
        public async IAsyncEnumerable<BarRecord> StreamBarsHighRvolAsync(
            IEnumerable<string> symbols,
            int daysBack,
            double? minAvgRvol,
            int? topNPerSymbol,
            [EnumeratorCancellation] CancellationToken ct)
        {
            var symbolsCsv = string.Join(",", symbols);
            _log.Info($"SqlBarSource.HighRVOL: Symbols=[{symbolsCsv}] DaysBack={daysBack} MinAvgRVOL={minAvgRvol} TopNPerSymbol={topNPerSymbol}");

            // Guardrails
            if (daysBack <= 0) daysBack = 14;
            if (topNPerSymbol is null && (minAvgRvol is null or <= 0)) minAvgRvol = 1.20; // sensible default

            await foreach (var br in StreamWithSqlAsync(
                SqlHighRvol,
                new[]
                {
                    new SqlParameter("@symbolsCsv",   SqlDbType.NVarChar){ Value = symbolsCsv },
                    new SqlParameter("@daysBack",     SqlDbType.Int){ Value = daysBack },
                    new SqlParameter("@minAvgRVOL",   SqlDbType.Float){ Value = (object?)minAvgRvol ?? DBNull.Value },
                    new SqlParameter("@topNPerSymbol",SqlDbType.Int){ Value = (object?)topNPerSymbol ?? DBNull.Value },
                },
                ct))
            {
                yield return br;
            }
        }

        // ---------------- Shared low-GC streaming mapper ----------------
        private async IAsyncEnumerable<BarRecord> StreamWithSqlAsync(
            string sql,
            IEnumerable<SqlParameter> parameters,
            [EnumeratorCancellation] CancellationToken ct)
        {
            var firstSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var lastSeen = new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

            await using var conn = new SqlConnection(_connString);
            await conn.OpenAsync(ct);

            using var cmd = new SqlCommand(sql, conn)
            {
                CommandType = CommandType.Text,
                CommandTimeout = 0
            };
            foreach (var p in parameters) cmd.Parameters.Add(p);

            using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SequentialAccess, ct);

            // Ordinals (hot path)
            int iSym = reader.GetOrdinal("Symbol");
            int iBt = reader.GetOrdinal("BarTime");

            // Fast getters
            static double GetDouble(IDataRecord r, int idx) => r.IsDBNull(idx) ? 0d : Convert.ToDouble(r.GetValue(idx));
            static double? GetNDouble(IDataRecord r, int idx) => r.IsDBNull(idx) ? (double?)null : Convert.ToDouble(r.GetValue(idx));
            static decimal GetDec(IDataRecord r, int idx) => r.IsDBNull(idx) ? 0m : Convert.ToDecimal(r.GetValue(idx));
            static DateTime? GetNDate(IDataRecord r, int idx) => r.IsDBNull(idx) ? (DateTime?)null : r.GetDateTime(idx);
            static string? GetStr(IDataRecord r, int idx) => r.IsDBNull(idx) ? null : r.GetString(idx);

            // Build ordinal cache once
            var ord = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < reader.FieldCount; i++) ord[reader.GetName(i)] = i;

            while (await reader.ReadAsync(ct))
            {
                ct.ThrowIfCancellationRequested();

                var sym = reader.GetString(iSym);
                var bt = reader.GetDateTime(iBt);

                if (firstSeen.Add(sym)) _log.Info($"FIRST {sym}: {bt:o}");
                lastSeen[sym] = bt;

                yield return new BarRecord
                {
                    Symbol = sym,
                    BarTime = bt,

                    OpenPrice = GetDouble(reader, ord["OpenPrice"]),
                    HighPrice = GetDouble(reader, ord["HighPrice"]),
                    LowPrice = GetDouble(reader, ord["LowPrice"]),
                    ClosePrice = GetDouble(reader, ord["ClosePrice"]),
                    Volume = GetDouble(reader, ord["Volume"]),

                    VWAP = GetDouble(reader, ord["VWAP"]),
                    UpperVwap = GetDouble(reader, ord["UpperVwap"]),
                    LowerVwap = GetDouble(reader, ord["LowerVwap"]),
                    EmaShort = GetDouble(reader, ord["EmaShort"]),
                    EmaMid = GetDouble(reader, ord["EmaMid"]),
                    RSI = GetDouble(reader, ord["RSI"]),
                    ATR = GetDouble(reader, ord["ATR"]),
                    RVOL = GetDouble(reader, ord["RVOL"]),
                    LiquidityTier = GetStr(reader, ord["LiquidityTier"]) ?? "Not Set",
                    LastTradedPrice = GetDouble(reader, ord["LastTradedPrice"]),

                    BestBidPrice = GetDouble(reader, ord["BestBidPrice"]),
                    BestAskPrice = GetDouble(reader, ord["BestAskPrice"]),
                    BestBidSize = (double)GetDec(reader, ord["BestBidSize"]),
                    BestAskSize = (double)GetDec(reader, ord["BestAskSize"]),

                    ObiImbalance = GetDouble(reader, ord["ObiImbalance"]),
                    ObiTotalBidVolume = GetDouble(reader, ord["ObiTotalBidVolume"]),
                    ObiTotalAskVolume = GetDouble(reader, ord["ObiTotalAskVolume"]),
                    ObiTimestampUtc = GetNDate(reader, ord["ObiTimestampUtc"]),
                    OrderBookBias = GetStr(reader, ord["OrderBookBias"]) ?? "Unknown",
                    BaseObiThreshold = GetDouble(reader, ord["BaseObiThreshold"]),
                    AdjustedObiThreshold = GetDouble(reader, ord["AdjustedObiThreshold"]),
                    MaxSpreadFrac = GetDouble(reader, ord["MaxSpreadFrac"]),
                    AvgSpreadFrac = GetDouble(reader, ord["AvgSpreadFrac"]),
                    TotalVolumeObi = GetDouble(reader, ord["TotalVolumeObi"]),

                    HasBbo = GetDouble(reader, ord["HasBbo"]) > 0.5,
                    RealSpreadFraction = GetNDouble(reader, ord["RealSpreadFraction"]),
                    SynthSpreadHLFrac = GetDouble(reader, ord["SynthSpreadHLFrac"]),
                    SpreadFraction_Final = GetDouble(reader, ord["SpreadFraction_Final"]),
                };
            }

            foreach (var kv in lastSeen.OrderBy(k => k.Key))
                _log.Info($"LAST  {kv.Key}: {kv.Value:o}");
        }
    }
}
