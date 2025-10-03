using log4net;
using System.Threading.Channels;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.BackTest
{
    public interface ISignalDbWriter
    {
        /// Enqueue a DB write ONLY when res.Passed == true. Returns false if dropped (queue full).
        bool WriteIfPassed(string side, string symbol, TradeAlert alert, CombinedSignalResult res);

        /// Async variant; if DropOnFull=false will await capacity.
        ValueTask<bool> EnqueueIfPassedAsync(string side, string symbol, TradeAlert alert, CombinedSignalResult res, CancellationToken ct = default);
    }

    public sealed class SignalDbWriter : BackgroundService, ISignalDbWriter
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private static ILog logger = LogManager.GetLogger(typeof(SignalDbWriter));

        // Internal tuning
        private const int Capacity = 3000;
        private const int MaxBatchSize = 200;
        private const int FlushIntervalMs = 500;
        private const bool UseTransactionPerBatch = true;
        private const bool DropOnFull = false;

        private readonly Channel<StockTradeEntryDetail> _channel =
            Channel.CreateBounded<StockTradeEntryDetail>(new BoundedChannelOptions(Capacity)
            {
                FullMode = DropOnFull ? BoundedChannelFullMode.DropOldest : BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false
            });

        public SignalDbWriter(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
        }

        // -------- Public API (hot path) --------

        public bool WriteIfPassed(string side, string symbol, TradeAlert alert, CombinedSignalResult res)
        {
            if (res is null || !res.Passed)
            {
                logger.Info($"SignalDbWriter SKIPPED WriteIfPassed for {symbol}, res.Passed: {res?.Passed ?? false}, side: {side}");
                return false;
            }

            logger.Info($"SignalDbWriter Start WriteIfPassed to DB for {symbol} {side} {alert.Time}");

            var row = MapToEntity(side, symbol, alert, res);
            var ok = _channel.Writer.TryWrite(row);
            if (!ok && DropOnFull)
            {
                logger.Warn($"SignalDbWriter WriteIfPassed -- queue full; dropped {symbol} {side} {alert.Time}");
            }
            else if (ok)
            {
                logger.Info($"SignalDbWriter WriteIfPassed -- Enqueued {symbol} {side} {alert.Time}");
            }
            return ok;
        }

        public async ValueTask<bool> EnqueueIfPassedAsync(string side, string symbol, TradeAlert alert, CombinedSignalResult res, CancellationToken ct = default)
        {
            logger.Info($"Start SignalDbWriter EnqueueIfPassedAsync for {symbol}, side: {side}, Passed: {res?.Passed ?? false}");

            if (res is null || !res.Passed)
            {
                logger.Info($"Skipped SignalDbWriter EnqueueIfPassedAsync for {symbol}, side: {side}, Passed: {res?.Passed ?? false}");
                return false;
            }

            var row = MapToEntity(side, symbol, alert, res);

            while (await _channel.Writer.WaitToWriteAsync(ct))
            {
                if (_channel.Writer.TryWrite(row))
                    return true;
            }
            return false;
        }

        // -------- Background loop (reentrancy-safe timer) --------

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            logger.Info($"SignalDbWriter started. Cap={Capacity}, Batch={MaxBatchSize}, FlushMs={FlushIntervalMs}, DropOnFull={DropOnFull}");
            var buffer = new List<StockTradeEntryDetail>(MaxBatchSize);
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(FlushIntervalMs));

            // Keep exactly one outstanding wait for both “readable” and “tick”
            Task<bool> readTask = _channel.Reader.WaitToReadAsync(stoppingToken).AsTask();
            Task<bool> tickTask = timer.WaitForNextTickAsync(stoppingToken).AsTask();

            try
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    // Fast-drain queue
                    while (_channel.Reader.TryRead(out var item))
                    {
                        buffer.Add(item);
                        if (buffer.Count >= MaxBatchSize)
                            await FlushAsync(buffer, stoppingToken);
                    }

                    // Wait for either: channel becomes readable OR timer ticks
                    var completed = await Task.WhenAny(readTask, tickTask);

                    if (completed == readTask)
                    {
                        // Consume result and re-arm readTask
                        var canRead = await readTask; // false => channel completed
                        if (!canRead)
                        {
                            // Channel completed: break the loop, then final flush in finally
                            break;
                        }

                        // Re-arm readTask for next readability notification
                        readTask = _channel.Reader.WaitToReadAsync(stoppingToken).AsTask();
                        // (No flush here; we flush on demand by size, or on tick)
                    }
                    else // timer tick fired
                    {
                        var ticked = await tickTask; // false if canceled/disposed
                        if (!ticked) break;

                        // Re-arm tick FIRST to avoid reentrancy issues
                        tickTask = timer.WaitForNextTickAsync(stoppingToken).AsTask();

                        if (buffer.Count > 0)
                            await FlushAsync(buffer, stoppingToken);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // graceful shutdown
            }
            catch (Exception ex)
            {
                logger.Error($"SignalDbWriter crashed; attempting final flush. {ex}");
            }
            finally
            {
                // Final drain and flush
                while (_channel.Reader.TryRead(out var item))
                    buffer.Add(item);

                if (buffer.Count > 0)
                {
                    try
                    {
                        await FlushAsync(buffer, CancellationToken.None);
                    }
                    catch (Exception ex)
                    {
                        logger.Error($"Final flush failed; dropped {buffer.Count} rows. {ex}");
                    }
                }

                logger.Info("SignalDbWriter stopping.");
            }
        }

        private async Task FlushAsync(List<StockTradeEntryDetail> buffer, CancellationToken ct)
        {
            if (buffer.Count == 0) return;

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TradingDbContext>();
            db.ChangeTracker.AutoDetectChangesEnabled = false;

            if (UseTransactionPerBatch)
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                db.Set<StockTradeEntryDetail>().AddRange(buffer);
                var affected = await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                logger.Info($"Flushed {buffer.Count} signal rows (affected {affected}).");
            }
            else
            {
                db.Set<StockTradeEntryDetail>().AddRange(buffer);
                var affected = await db.SaveChangesAsync(ct);
                logger.Info($"Flushed {buffer.Count} signal rows (affected {affected}).");
            }

            buffer.Clear();
        }

        // -------- Mapping (only when res.Passed) --------

        private static StockTradeEntryDetail MapToEntity(string side, string symbol, TradeAlert alert, CombinedSignalResult res)
        {
            var bbo = res.BboDetail;    // may be null in indicators-only mode
            var obi = res.ObiDetail;    // may be null in indicators-only mode

            string bboMsg = side == "LONG"
                            ? ((bbo?.EvalPassed ?? false) ? "Strong BUY Pressure" : "None")
                            : ((bbo?.EvalPassed ?? false) ? "Strong SELL Pressure" : "None");

            var entity = new StockTradeEntryDetail
            {
                Symbol = symbol,
                AlertTime = alert.Time,
                IsLong = side.Equals("LONG", StringComparison.OrdinalIgnoreCase),

                // OBI
                ObiImbalance = obi?.Imbalance ?? 0.0,
                ObiBaseThreshold = obi?.BaseObiThreshold ?? 0.0,
                ObiAdjThreshold = obi?.AdjustedObiThreshold ?? 0.0,
                TotalBidVolume = obi?.TotalBidVolume ?? 0.0,
                TotalAskVolume = obi?.TotalAskVolume ?? 0.0,
                OrderBookBias = obi?.OrderBookBias ?? string.Empty,
                ObiMessage = obi is null
                                ? "IndicatorsOnly"
                                : (obi.OrderBookBias == Model.Constants.BUY ? "Strong BUY Pressure"
                                   : obi.OrderBookBias == Model.Constants.SELL ? "Strong SELL Pressure"
                                   : "Neutral"),

                // BBO (may be null)
                BestBidSize = (double)(bbo?.BestBidSize ?? 0),
                BestAskSize = (double)(bbo?.BestAskSize ?? 0),
                BestBidPrice = (double)(bbo?.Bid ?? 0),
                BestAskPrice = (double)(bbo?.Ask ?? 0),
                BboMessage = bboMsg,

                // Prices/indicators from TradeAlert
                LastTradePrice = alert.LastTradedPrice,
                Close = alert.Close,
                Open = alert.Open,
                High = alert.High,
                Low = alert.Low,
                Volume = alert.Volume,
                VWAP = alert.VWAP,
                LowerVWAP = alert.LowerVWAP,
                UpperVWAP = alert.UpperVWAP,
                RSI = alert.RSI,
                RVOL = alert.RVOL,
                ATR = alert.ATR,
                EmaShort = alert.EmaShort,
                EmaMid = alert.EmaMid,

                // Extras from BBO detail
                LiquidityTier = bbo?.LiquidityTier.ToString() ?? string.Empty,
                Bid = bbo?.Bid ?? 0,
                Ask = bbo?.Ask ?? 0,
                Tick = bbo?.Tick ?? 0,
                SpreadPct = bbo?.SpreadPct ?? 0.0, // fraction
                GoodSpread = (bbo?.GoodSpread ?? false).ToString(),
                LiftingAsk = (bbo?.LiftingAsk ?? false).ToString(),
                HittingBid = (bbo?.HittingBid ?? false).ToString(),
            };

            // Indicators-only fallback tag
            if (res.BboDetail is null && res.ObiDetail is null)
            {
                if (string.IsNullOrWhiteSpace(entity.BboMessage))
                    entity.BboMessage = "IndicatorsOnly";
                if (string.IsNullOrWhiteSpace(entity.OrderBookBias))
                    entity.OrderBookBias = "NEUTRAL";
            }

            return entity;
        }
    }
}
