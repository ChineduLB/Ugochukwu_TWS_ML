using IBApi;
using log4net;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.Data;
using System.Globalization;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.Model;  // your IbkrService namespace

namespace Ugochukwu_TWS_CS.BackTest
{


    public sealed class IbkrHistoryOptions
    {
        public string[] Symbols { get; set; } = new[] { "QBTS", "QUBT", "RIOT" };
        public int DaysBack { get; set; } = 120;            // total lookback goal
        public string ChunkDuration { get; set; } = "10 D"; // each IB page
        public string BarSize { get; set; } = "1 min";
        public string WhatToShow { get; set; } = "TRADES";
        public bool UseRth { get; set; } = true;
        public int SleepBetweenChunksMs { get; set; } = 11000;
        public bool RunOnceOnStartup { get; set; } = true;
    }

    public sealed class SqlIngestOptions
    {
        public string ConnectionString { get; set; } = "";
        public string DestinationTable { get; set; } = "dbo.IBKR_HistoricalBars_Staging";
    }

    /// <summary>
    /// One-Shot, One Time ingest service: get history bars from IBKR.
    /// Requests history bars from IBKR and the bars a handled in historicalData callback in EWrapper
    /// </summary>
    public class IbkrHistoryIngestService : BackgroundService
    {
        private static ILog logger = LogManager.GetLogger(typeof(IbkrHistoryOptions));
        private readonly IbkrService _ib;               // existing service with ClientSocket+EWrapper
        private readonly IbkrHistoryOptions _cfg;
        private readonly SqlIngestOptions _sql;

        private readonly ConcurrentDictionary<int, List<IBApi.Bar>> _bars = new();
        private readonly ConcurrentDictionary<int, TaskCompletionSource<bool>> _done = new();
        //private int _nextReqId = 9000000; // avoid clashes with live reqIds

        public IbkrHistoryIngestService(IbkrService ib, IOptions<IbkrHistoryOptions> cfg, IOptions<SqlIngestOptions> sql)
        {
            _ib = ib;
            _cfg = cfg.Value;
            _sql = sql.Value;

            // subscribe to historical callbacks
            _ib.HistoricalBar += OnHistoricalBar;
            _ib.HistoricalDataEnded += OnHistoricalDataEnd;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_cfg.RunOnceOnStartup)
            {
                logger.Info("IbkrHistoryIngestService: RunOnceOnStartup=false; idle.");
                return;
            }

            // Wait for IBKR connection (your IbkrService handles connecting)
            var deadline = DateTime.UtcNow.AddSeconds(60);
            while (!_ib.IsConnected() && DateTime.UtcNow < deadline)
                await Task.Delay(500, stoppingToken);

            if (!_ib.IsConnected())
            {
                logger.Error("IBKR not connected; aborting history ingest.");
                return;
            }

            try
            {
                foreach (var sym in TradedSymbolConfig.AllTradedSymbols)
                {

                    logger.Info($"Start BackFill for symbol {sym}");

                    if (stoppingToken.IsCancellationRequested) break;
                    await BackfillSymbol(sym, stoppingToken);

                    logger.Info($"Complete BackFill for symbol {sym}");
                }
            }
            catch (OperationCanceledException) { /* normal */ }
            catch (Exception ex)
            {
                logger.Error($"Error during history ingest. {ex}");
            }
            finally
            {
                logger.Info("IbkrHistoryIngestService finished.");
            }
        }

        private async Task BackfillSymbol(string symbol, CancellationToken ct)
        {
            logger.Info($"Backfilling {_cfg.DaysBack} days for {symbol}");
            var persIdGen = new PersistentIntegerGen(Model.Constants.BidAskMktData);

            var contract = new Contract
            {
                Symbol = symbol,
                SecType = "STK",
                Exchange = "SMART",
                Currency = "USD"
            };

            // RESUME LOGIC:
            // If we already have rows, we continue paging OLDER bars.
            // endDateTime = MIN(BarTime) (oldest) in staging, formatted for IB.
            // If none present, start from "" (now) and go back in 10D chunks.
            string? end = await GetResumeEndDateEstAsIbString(symbol, ct);  // e.g., "20240115 09:30:00" or null
            if (string.IsNullOrWhiteSpace(end)) end = ""; // "" = now

            int daysLeft = _cfg.DaysBack;
            while (daysLeft > 0 && !ct.IsCancellationRequested)
            {
                var duration = daysLeft >= 10 ? _cfg.ChunkDuration : $"{daysLeft} D";

                var reqId = persIdGen.GetNext();
                _bars[reqId] = new List<IBApi.Bar>(16_000);
                _done[reqId] = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

                _ib.ClientSocket.reqHistoricalData(
                    tickerId: reqId,
                    contract: contract,
                    endDateTime: end,
                    durationStr: duration,
                    barSizeSetting: _cfg.BarSize,
                    whatToShow: _cfg.WhatToShow,
                    useRTH: _cfg.UseRth ? 1 : 0,
                    formatDate: 2,
                    keepUpToDate: false,
                    chartOptions: null
                );

                await _done[reqId].Task;

                var rows = _bars.TryGetValue(reqId, out var list) ? list : new List<IBApi.Bar>();
                _bars.TryRemove(reqId, out _);
                _done.TryRemove(reqId, out _);

                if (rows.Count == 0)
                {
                    logger.Info($"[{symbol}] No bars returned for chunk {duration}, stopping.");
                    break;
                }
                else
                {
                    logger.Info($"[{symbol}] returned {rows.Count} bars for chunk {duration}, Continuing.");
                }

                // Bulk insert (dedupe protected by unique index)
                await BulkInsertAsync(symbol, rows, ct);

                // For next page, IB wants endDateTime = OLDEST bar's time of *this* batch.
                var oldestEst = rows.Min(b => ParseIbBarTimeAsEst(symbol, b.Time));
                end = FormatIbStringFromEst(oldestEst);
                daysLeft -= 10;

                await Task.Delay(_cfg.SleepBetweenChunksMs, ct); // pacing
            }

            logger.Info($"Done backfilling {symbol}");
        }

        // ------------- SQL utils -------------

        private async Task<string?> GetResumeEndDateEstAsIbString(string symbol, CancellationToken ct)
        {
            // If we already have (Symbol, MIN(BarTime)) in EST, resume from that MIN (keep paging older).
            // If table is empty for this symbol, return null to start from now.
            using var conn = new SqlConnection(_sql.ConnectionString);
            await conn.OpenAsync(ct);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
            SELECT MIN(BarTime) 
            FROM dbo.IBKR_HistoricalBars_Staging WITH (NOLOCK) 
            WHERE Symbol = @sym;
        ";
            cmd.Parameters.Add(new SqlParameter("@sym", symbol));
            var obj = await cmd.ExecuteScalarAsync(ct);
            if (obj == null || obj == DBNull.Value) return null;

            var estMin = (DateTime)obj; // already EST in DB
            return FormatIbStringFromEst(estMin);
        }

        // ------------- Insert -------------

        private async Task BulkInsertAsync(string symbol, List<IBApi.Bar> bars, CancellationToken ct)
        {
            var dt = new DataTable();
            dt.Columns.Add("Symbol", typeof(string));
            dt.Columns.Add("BarTime", typeof(DateTime));     // EST
            dt.Columns.Add("OpenPrice", typeof(double));
            dt.Columns.Add("HighPrice", typeof(double));
            dt.Columns.Add("LowPrice", typeof(double));
            dt.Columns.Add("ClosePrice", typeof(double));
            dt.Columns.Add("Volume", typeof(double));
            dt.Columns.Add("VWAP", typeof(double));
            dt.Columns.Add("BarCount", typeof(int));
            dt.Columns.Add("IngestedAtEst", typeof(DateTime));

            var estTz = FindEasternTz();
            var nowEst = TimeZoneInfo.ConvertTime(DateTime.UtcNow, estTz);

            foreach (var b in bars)
            {
                var r = dt.NewRow();
                r["Symbol"] = symbol;
                r["BarTime"] = ParseIbBarTimeAsEst(symbol, b.Time); // EST
                r["OpenPrice"] = b.Open;
                r["HighPrice"] = b.High;
                r["LowPrice"] = b.Low;
                r["ClosePrice"] = b.Close;
                r["Volume"] = b.Volume;
                r["VWAP"] = (object?)b.WAP ?? DBNull.Value;
                r["BarCount"] = (object?)b.Count ?? DBNull.Value;
                r["IngestedAtEst"] = nowEst;
                dt.Rows.Add(r);
            }

            using var conn = new SqlConnection(_sql.ConnectionString);
            await conn.OpenAsync(ct);
            using var bulk = new SqlBulkCopy(conn)
            {
                DestinationTableName = _sql.DestinationTable,
                BatchSize = 8000,
                BulkCopyTimeout = 0
            };
            await bulk.WriteToServerAsync(dt, ct);

            logger.Info($"Inserted {bars.Count} rows for {symbol} into {_sql.DestinationTable}");
        }

        // ------------- Time helpers (EST) -------------

        private static TimeZoneInfo FindEasternTz()
        {
            var id = OperatingSystem.IsWindows() ? "Eastern Standard Time" : "America/New_York";
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }

        private static DateTime ParseIbBarTimeAsEst(string symbol, string time)
        {
            try
            {
                var s = time;
                // IB returns seconds since epoch as string when formatDate=2
                if (!long.TryParse(s?.Trim(), out var seconds))
                    throw new FormatException($"Unexpected IB time format: '{s}'");

                var utc = DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;

                // Convert to EST clock time
                var est = FindEasternTz();
                var estLocal = TimeZoneInfo.ConvertTimeFromUtc(utc, est);

                // Keep as "EST local" (unspecified kind) for DB consistency
                return DateTime.SpecifyKind(estLocal, DateTimeKind.Unspecified);
            }
            catch (Exception ex)
            {
                logger.Error($"[{symbol}] Failed to parse IB bar Time='{time}'");
                throw;
            }
        }

        private static string FormatIbStringFromEst(DateTime est)
        {
            // IB expects "yyyyMMdd HH:mm:ss"
            return est.ToString("yyyyMMdd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        // ------------- Event sinks -------------

        private void OnHistoricalBar(int reqId, IBApi.Bar bar)
        {
            if (_bars.TryGetValue(reqId, out var list))
                list.Add(bar);
        }

        private void OnHistoricalDataEnd(int reqId, string start, string end)
        {
            if (_done.TryGetValue(reqId, out var tcs))
                tcs.TrySetResult(true);
        }
    }
}

