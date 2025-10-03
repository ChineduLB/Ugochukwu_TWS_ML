using IBApi;
using log4net;
using System.Collections.Concurrent;
using System.Diagnostics;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;

namespace Ugochukwu_TWS_CS.ibkr.L2MktDepth
{
    /// <summary>
    /// IBKR limits L2 market depth subscriptions to 3 concurrent symbols.
    /// - If the configured list has exactly 3, we subscribe once (non-rotation).
    /// - If it has more than 3, we rotate the active 3 every interval.
    /// </summary>
    public sealed class L2MarketDataSubscriptionService : BackgroundService
    {
        private static readonly ILog logger = LogManager.GetLogger(typeof(L2MarketDataSubscriptionService));

        // Tunables (could be moved to appsettings if you prefer)
        private static readonly TimeSpan MarketOpenHeartbeat = TimeSpan.FromSeconds(10);   // light heartbeat
        private static readonly TimeSpan ClosedHeartbeat = TimeSpan.FromSeconds(15);   // when market is closed
        private static readonly TimeSpan RotationInterval = TimeSpan.FromSeconds(10);   // rotate every 10s
        private const int DepthLevels = 5; // per your current request depth

        private readonly IbkrService _ib;                    // IBKR client holder
        private readonly object _gate = new();               // sync for subscribe/cancel calls
        private readonly HashSet<string> _active = new();    // currently active symbols (max 3)
        private readonly Queue<string> _rotationQueue;       // used only when >3 symbols
        private readonly List<string> _symbols;              // configured L2 symbols (priority order)
        private readonly Dictionary<string, int> _symbolToTickerId;
        private readonly Dictionary<string, Contract> _symbolContracts;

        private bool _subscriptionsInitialized;

        public L2MarketDataSubscriptionService(IbkrService ibClient, MarketDataIdGen requestIdGen)
        {
            _ib = ibClient ?? throw new ArgumentNullException(nameof(ibClient));
            _symbols = TradedSymbolConfig.L2Symbols?.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                       ?? new List<string>();

            _rotationQueue = new Queue<string>(_symbols);
            _symbolToTickerId = requestIdGen?.L2SymbolToTickerId
                                ?? throw new ArgumentNullException(nameof(requestIdGen.L2SymbolToTickerId));
            _symbolContracts = requestIdGen?.L2SymbolContracts
                                ?? throw new ArgumentNullException(nameof(requestIdGen.L2SymbolContracts));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            logger.Info($"L2MarketDataSubscriptionService starting. Symbols=[{string.Join(", ", _symbols)}]");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    if (MarketClock.IsBetweenFourAmAndEightPmEst())
                    {
                        if (!_subscriptionsInitialized)
                        {
                            InitializeSubscriptionsMode();
                            _subscriptionsInitialized = true;
                        }

                        if (_symbols.Count == 0)
                        {
                            // Nothing to do; just heartbeat.
                            await Task.Delay(MarketOpenHeartbeat, stoppingToken);
                            continue;
                        }

                        if (_symbols.Count <= 3)
                        {
                            // Non-rotation mode: ensure exactly these 3 (or fewer) are subscribed
                            EnsureNonRotatingSubscriptions();
                            await Task.Delay(MarketOpenHeartbeat, stoppingToken);
                        }
                        else
                        {
                            // Rotation mode
                            await RotateOnceAsync(stoppingToken);
                            await Task.Delay(RotationInterval, stoppingToken);
                        }
                    }
                    else
                    {
                        // Market closed
                        if (_active.Count > 0)
                        {
                            logger.Info("Market is closed; cancelling all active L2 subscriptions.");
                            CancelAllSubscriptions();
                        }
                        _subscriptionsInitialized = false;
                        await Task.Delay(ClosedHeartbeat, stoppingToken);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    // normal shutdown
                }
                catch (Exception ex)
                {
                    logger.Error($"Unhandled error in L2MarketDataSubscriptionService loop: {ex}");
                    // Brief backoff to avoid rapid crash/restart loops
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
            }
        }

        private void InitializeSubscriptionsMode()
        {
            if (_symbols.Count == 0)
            {
                logger.Warn("No symbols configured for L2 subscriptions.");
                return;
            }

            if (_symbols.Count <= 3)
            {
                logger.Info($"Non-rotation mode enabled (count={_symbols.Count}). Subscribing once.");
                EnsureNonRotatingSubscriptions();
            }
            else
            {
                logger.Info($"Rotation mode enabled (count={_symbols.Count}). Will rotate 3 active symbols every {RotationInterval.TotalSeconds:N0}s.");
                // Start with the first 3 in the queue
                RotateCore();
            }
        }

        /// <summary>
        /// Ensures the active set equals the configured list (<=3). No rotation.
        /// </summary>
        private void EnsureNonRotatingSubscriptions()
        {
            lock (_gate)
            {
                var target = _symbols.Take(3).ToHashSet(StringComparer.OrdinalIgnoreCase);

                // Unsubscribe anything not in target
                foreach (var sym in _active.Except(target).ToList())
                {
                    TryCancel(sym);
                    _active.Remove(sym);
                }

                // Subscribe anything missing
                foreach (var sym in target.Except(_active))
                {
                    if (TrySubscribe(sym))
                        _active.Add(sym);
                }
            }
        }

        /// <summary>
        /// Performs one rotation step: ensures exactly 3 active by sliding window over the queue.
        /// </summary>
        private void RotateCore()
        {
            lock (_gate)
            {
                // pick next 3 from rotation queue
                var nextBatch = DequeueUpTo(_rotationQueue, 3);
                while (nextBatch.Count < 3 && _rotationQueue.Count > 0)
                {
                    // in case of duplicates/short list, keep pulling
                    var filler = DequeueUpTo(_rotationQueue, 3 - nextBatch.Count);
                    nextBatch.AddRange(filler);
                }

                // we only want unique up to 3
                var target = nextBatch.Distinct(StringComparer.OrdinalIgnoreCase)
                                      .Take(3)
                                      .ToList();

                // return them to end of queue for next round
                foreach (var s in nextBatch)
                    _rotationQueue.Enqueue(s);

                // Cancel anything not in target
                foreach (var sym in _active.Except(target, StringComparer.OrdinalIgnoreCase).ToList())
                {
                    TryCancel(sym);
                    _active.Remove(sym);
                }

                // Subscribe new ones to reach 3
                foreach (var sym in target)
                {
                    if (_active.Count >= 3) break;
                    if (_active.Contains(sym)) continue;
                    if (TrySubscribe(sym))
                        _active.Add(sym);
                }

                logger.Info($"Rotation: Active=[{string.Join(", ", _active)}]");
            }
        }

        /// <summary>
        /// Rotation entry point with safety/logging.
        /// </summary>
        private Task RotateOnceAsync(CancellationToken ct)
        {
            if (_symbols.Count <= 3)
                return Task.CompletedTask;

            RotateCore();
            return Task.CompletedTask;
        }

        private static List<string> DequeueUpTo(Queue<string> q, int n)
        {
            var list = new List<string>(n);
            for (int i = 0; i < n && q.Count > 0; i++)
                list.Add(q.Dequeue());
            return list;
        }

        private bool TrySubscribe(string symbol)
        {
            try
            {
                if (!_symbolContracts.TryGetValue(symbol, out var contract))
                {
                    logger.Warn($"No contract found for {symbol}; skipping subscribe.");
                    return false;
                }
                if (!_symbolToTickerId.TryGetValue(symbol, out var tickerId))
                {
                    logger.Warn($"No tickerId found for {symbol}; skipping subscribe.");
                    return false;
                }

                _ib.ClientSocket.reqMarketDepth(tickerId, contract, DepthLevels, false, new List<TagValue>());
                logger.Info($"Subscribed L2: {symbol} (ReqId={tickerId})");
                return true;
            }
            catch (Exception ex)
            {
                logger.Error($"Error subscribing L2 for {symbol}: {ex}");
                return false;
            }
        }

        private void TryCancel(string symbol)
        {
            try
            {
                if (_symbolToTickerId.TryGetValue(symbol, out var tickerId))
                {
                    _ib.ClientSocket.cancelMktDepth(tickerId, false);
                    logger.Info($"Canceled L2: {symbol} (ReqId={tickerId})");
                }
                else
                {
                    logger.Warn($"No tickerId found to cancel L2 for {symbol}.");
                }
            }
            catch (Exception ex)
            {
                logger.Error($"Error canceling L2 for {symbol}: {ex}");
            }
        }

        public Dictionary<int, string> GetTickerMap() =>
            _symbolToTickerId.ToDictionary(kvp => kvp.Value, kvp => kvp.Key);

        private void CancelAllSubscriptions()
        {
            lock (_gate)
            {
                foreach (var sym in _active.ToList())
                {
                    TryCancel(sym);
                    _active.Remove(sym);
                }
            }
        }

        public override Task StopAsync(CancellationToken cancellationToken)
        {
            logger.Info("L2MarketDataSubscriptionService stopping; canceling all active L2 subs.");
            CancelAllSubscriptions();
            return base.StopAsync(cancellationToken);
        }
    }
}
