using log4net;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using System.Data;
using System.Diagnostics;
using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using Ugochukwu_TWS_CS.Model;         // AggregatedBar (if you have it)
using Ugochukwu_TWS_CS.Services;      // IndicatorEngine + IndicatorConfig

namespace Ugochukwu_TWS_CS.BackTest
{
    

    namespace Ugochukwu_TWS_CS.BackTest
    {
        public sealed class HistoricalIndicatorOptions
        {
            //public string[] Symbols { get; set; } = new[] { "QBTS", "QUBT", "RIOT" };
            public string SourceTable { get; set; } = "dbo.IBKR_HistoricalBars_Staging";
            public string TargetTable { get; set; } = "dbo.HistoricalData";
            public string StageTable { get; set; } = "dbo.HistoricalIndicators_Stage";
            public bool UseStageTable { get; set; } = true;    // set false to UPDATE target directly
            public int BatchSize { get; set; } = 5000;

            // NEW
            public DateTime? SinceEst { get; set; }   // inclusive window start (EST)
            public DateTime? UntilEst { get; set; }   // inclusive window end (EST)
            public int WarmupBars { get; set; } = 200;
        }

        /// <summary>
        /// One-shot service: replays staging bars through the same indicator engine your live path uses,
        /// then writes VWAP/bands/EMA/RSI/ATR/RVOL into HistoricalData for (Symbol, BarTime).
        /// </summary>
        public class HistoricalIndicatorBackfillService : BackgroundService
        {
            private static readonly ILog logger = LogManager.GetLogger(typeof(HistoricalIndicatorBackfillService));
            private readonly IndicatorEngine _engine;            // uses your Ema/WilderRsi/Atr/RVOL logic
            private readonly HistoricalIndicatorOptions _opt;
            private readonly string _connStr;

            public HistoricalIndicatorBackfillService(
                IOptions<IndicatorConfig> indicatorCfg,          // you already bind this
                AnchoredVwapCalculator vwap,                     // you already have this
                L2UpdateCache l2,                                 // ok if empty
                IOptions<HistoricalIndicatorOptions> opt,
                IOptions<SqlIngestOptions> sqlOpt                // reuse the same conn string you used earlier
            )
            {
                _engine = new IndicatorEngine(indicatorCfg, vwap, l2);  // we’ll call WarmFromBar + BuildAlert
                _opt = opt.Value;
                _connStr = sqlOpt.Value.ConnectionString;
            }

            protected override async Task ExecuteAsync(CancellationToken stoppingToken)
            {
                logger.Error($"Start HistoricalIndicatorBackfillService ");
                // Run once and stop
                try
                {
                    foreach (var sym in TradedSymbolConfig.AllTradedSymbols)
                    {
                        logger.Info($"Start BackfillSymbol {sym}");

                        await BackfillSymbol(sym, stoppingToken);

                        logger.Info($"Complete BackfillSymbol {sym}");
                    }
                }
                catch (OperationCanceledException) { /* normal */ }
                catch (Exception ex)
                {
                    logger.Error($"HistoricalIndicatorBackfillService failed.{ex}");
                    throw;
                }
                
                logger.Info($"HistoricalIndicatorBackfillService finished.");
            }

            private async Task BackfillSymbol(string symbol, CancellationToken ct)
            {
                logger.Info($"Backfilling indicators for {symbol}...");

                var sw = Stopwatch.StartNew();
                var rows = await LoadBars(symbol, ct);
                logger.Info($"{symbol}: loaded {rows.Count} bars from staging.");

                if (rows.Count == 0) return;

                // Warm then compute exactly like live
                // IMPORTANT: same RVOL timing: compute using SMA of prior N volumes (engine does this)
                var outDt = CreateStageTableSchema();

                // Warm with the first N-1 bars so the first computed bar matches your live state,
                // or keep it simple: compute for every bar in chronological order (the engine handles warmup internally).
                foreach (var b in rows)
                {
                    // If you have AggregatedBar type, use it; otherwise, build a minimal one
                    var agg = new AggregatedBar
                    {
                        Symbol = b.Symbol,
                        // EndEt is EST; if your AggregatedBar expects DateTimeOffset, wrap as needed
                        EndEt = new DateTimeOffset(b.BarTime, TimeSpan.FromHours(-5)), // EST base; DST is fine since BarTime is already EST
                        Open = b.Open,
                        High = b.High,
                        Low = b.Low,
                        Close = b.Close,
                        Volume = (long)b.Volume
                    };

                    // BuildAlert computes: VWAP, EmaShort/Mid, RSI (Wilder), ATR (Wilder), RVOL (pre-add), bands, HCLOV
                    var alert = _engine.BuildAlert(agg);

                    var inApplyWindow = (!_opt.SinceEst.HasValue || b.BarTime >= _opt.SinceEst.Value)
                        && (!_opt.UntilEst.HasValue || b.BarTime <= _opt.UntilEst.Value);

                    if (!inApplyWindow)
                        continue; // skip staging/output for pre-warmup rows


                    var r = outDt.NewRow();
                    r["Symbol"] = b.Symbol;
                    r["BarTime"] = b.BarTime;
                    r["VWAP"] = alert.VWAP;
                    r["UpperVWAP"] = alert.UpperVWAP;
                    r["LowerVWAP"] = alert.LowerVWAP;
                    r["EmaShort"] = alert.EmaShort;
                    r["EmaMid"] = alert.EmaMid;
                    r["RSI"] = alert.RSI;
                    r["ATR"] = alert.ATR;
                    r["RVOL"] = alert.RVOL;   // may be null during warmup; fine
                    r["HCLOV"] = alert.HCLOV;
                    outDt.Rows.Add(r);

                    if (outDt.Rows.Count >= _opt.BatchSize)
                    {
                        await FlushToDb(outDt, ct);
                        outDt.Clear();
                    }
                }

                if (outDt.Rows.Count > 0) 
                    await FlushToDb(outDt, ct);
                sw.Stop();
                logger.Info($"{symbol}: indicator backfill complete in {sw.Elapsed.TotalSeconds:0.0}s");

                // Finally, apply to HistoricalData
                if (_opt.UseStageTable)
                    await ApplyStageToHistoricalData(symbol, ct);
            }

            private sealed record StagingBar(string Symbol, DateTime BarTime, double Open, double High, double Low, double Close, double Volume);

            private async Task<List<StagingBar>> LoadBars(string symbol, CancellationToken ct)
            {
                // We’ll fetch warm-up bars preceding SinceEst by WarmupBars (approximate with ORDER BY/OFFSET),
                // or simpler: pull from SinceEst - 3 days (cheap) if WarmupBars paging is cumbersome.

                var list = new List<StagingBar>(10_000);
                using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync(ct);

                // Compute a conservative warmup start: SinceEst minus 3 days (cheap & safe),
                // or if SinceEst is null, start from the very first bar for that symbol.
                var since = _opt.SinceEst;
                var warmupStart = since.HasValue ? since.Value.AddDays(-3) : (DateTime?)null;
                var until = _opt.UntilEst;

                using var cmd = conn.CreateCommand();
                cmd.CommandText = $@"
                    SELECT Symbol, BarTime, OpenPrice, HighPrice, LowPrice, ClosePrice, Volume
                    FROM   {_opt.SourceTable} WITH (NOLOCK)
                    WHERE  Symbol = @sym
                        AND (@warmupStart IS NULL OR BarTime >= @warmupStart)
                        AND (@until IS NULL OR BarTime <= @until)
                    ORDER BY BarTime ASC;";
                cmd.Parameters.Add(new SqlParameter("@sym", symbol));
                cmd.Parameters.Add(new SqlParameter("@warmupStart", (object?)warmupStart ?? DBNull.Value));
                cmd.Parameters.Add(new SqlParameter("@until", (object?)until ?? DBNull.Value));

                using var rdr = await cmd.ExecuteReaderAsync(ct);
                while (await rdr.ReadAsync(ct))
                {
                    list.Add(new StagingBar(
                        rdr.GetString(0),
                        rdr.GetDateTime(1),
                        rdr.GetDouble(2),
                        rdr.GetDouble(3),
                        rdr.GetDouble(4),
                        rdr.GetDouble(5),
                        rdr.GetDouble(6)
                    ));
                }
                return list;
            }


            private static DataTable CreateStageTableSchema()
            {
                var dt = new DataTable();
                dt.Columns.Add("Symbol", typeof(string));
                dt.Columns.Add("BarTime", typeof(DateTime));
                dt.Columns.Add("VWAP", typeof(double));
                dt.Columns.Add("UpperVWAP", typeof(double));
                dt.Columns.Add("LowerVWAP", typeof(double));
                dt.Columns.Add("EmaShort", typeof(double));
                dt.Columns.Add("EmaMid", typeof(double));
                dt.Columns.Add("RSI", typeof(double));
                dt.Columns.Add("ATR", typeof(double));
                dt.Columns.Add("RVOL", typeof(double));
                dt.Columns.Add("HCLOV", typeof(double));
                return dt;
            }

            private async Task FlushToDb(DataTable dt, CancellationToken ct)
            {
                using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync(ct);

                if (_opt.UseStageTable)
                {
                    using var bulk = new SqlBulkCopy(conn)
                    {
                        DestinationTableName = _opt.StageTable,
                        BatchSize = _opt.BatchSize,
                        BulkCopyTimeout = 0
                    };
                    await bulk.WriteToServerAsync(dt, ct);
                    logger.Info($"{dt.Rows.Count}: indicator backfill complete in {_opt.StageTable:0.0}s");
                }
                else
                {
                    // Direct UPDATE (row-by-row) — slower. Prefer stage+merge.
                    foreach (DataRow r in dt.Rows)
                    {
                        using var up = conn.CreateCommand();
                        up.CommandText = $@"
                        UPDATE {_opt.TargetTable}
                        SET    VWAP=@vwap, UpperVwap=@up, LowerVwap=@low,
                               EmaShort=@es, EmaMid=@em, RSI=@rsi, ATR=@atr, RVOL=@rvol
                        WHERE  Symbol=@sym AND BarTime=@bt;";
                        up.Parameters.Add(new SqlParameter("@vwap", (double)r["VWAP"]));
                        up.Parameters.Add(new SqlParameter("@up", (double)r["UpperVWAP"]));
                        up.Parameters.Add(new SqlParameter("@low", (double)r["LowerVWAP"]));
                        up.Parameters.Add(new SqlParameter("@es", (double)r["EmaShort"]));
                        up.Parameters.Add(new SqlParameter("@em", (double)r["EmaMid"]));
                        up.Parameters.Add(new SqlParameter("@rsi", (double)r["RSI"]));
                        up.Parameters.Add(new SqlParameter("@atr", (double)r["ATR"]));
                        up.Parameters.Add(new SqlParameter("@rvol", r["RVOL"] is DBNull ? (object)DBNull.Value : (double)r["RVOL"]));
                        up.Parameters.Add(new SqlParameter("@sym", (string)r["Symbol"]));
                        up.Parameters.Add(new SqlParameter("@bt", (DateTime)r["BarTime"]));
                        await up.ExecuteNonQueryAsync(ct);
                    }
                    logger.Info($"{dt.Rows.Count}: indicator backfill complete in {_opt.TargetTable:0.0}s");
                }
            }

            private async Task ApplyStageToHistoricalData(string symbol, CancellationToken ct)
            {
                logger.Info($"Start ApplyStageToHistoricalData for {symbol}");
                using var conn = new SqlConnection(_connStr);
                await conn.OpenAsync(ct);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = $@"
                ;WITH S AS (
                  SELECT * FROM {_opt.StageTable} WITH (NOLOCK) WHERE Symbol=@sym
                )
                UPDATE T
                SET
                  T.VWAP = S.VWAP,
                  T.UpperVwap = S.UpperVWAP,
                  T.LowerVwap = S.LowerVWAP,
                  T.EmaShort = S.EmaShort,
                  T.EmaMid = S.EmaMid,
                  T.RSI = S.RSI,
                  T.ATR = S.ATR,
                  T.RVOL = S.RVOL
                FROM {_opt.TargetTable} AS T
                INNER JOIN S
                  ON T.Symbol = S.Symbol AND T.BarTime = S.BarTime;

                -- optional: clear stage for this symbol
                DELETE FROM {_opt.StageTable} WHERE Symbol=@sym;
            ";
                cmd.Parameters.Add(new SqlParameter("@sym", symbol));
                var n = await cmd.ExecuteNonQueryAsync(ct);
                logger.Info($"{symbol}: applied {n} rows from {_opt.StageTable} to {_opt.TargetTable}.");
            }
        }
    }

}
