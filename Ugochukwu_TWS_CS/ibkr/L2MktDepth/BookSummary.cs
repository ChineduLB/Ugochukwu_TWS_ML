using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.ibkr.L2MktDepth
{

    public partial class L2UpdateCache
    {
        private class DepthBook
        {
            public SortedDictionary<int, DepthLevel> Bids { get; } = new();
            public SortedDictionary<int, DepthLevel> Asks { get; } = new();
            public object BidsLock { get; } = new();
            public object AsksLock { get; } = new();

            // Cached running totals (all levels)
            public double TotalBidVol { get; set; } = 0.0;
            public double TotalAskVol { get; set; } = 0.0;

            // Cached best quotes
            public double BestBidPrice { get; set; } = 0.0;
            public decimal BestBidSize { get; set; } = 0m;
            public double BestAskPrice { get; set; } = 0.0;
            public decimal BestAskSize { get; set; } = 0m;

            public DateTime LastUpdate { get; set; } = TimeHelper.EstNow;

            public long LastUpdateTicks;      // atomic read via Interlocked
            public long SubscribedAtTicks;    // for grace period after (re)subscribe
        }

        private readonly struct BookSummary
        {
            public readonly double BestBid;
            public readonly double BestAsk;
            public readonly decimal BestBidSize;
            public readonly decimal BestAskSize;
            public readonly double TotalBidVol;
            public readonly double TotalAskVol;
            public readonly DateTime Timestamp;

            public BookSummary(double bb, double ba, decimal bbSz, decimal baSz, double tb, double ta, DateTime ts)
            {
                BestBid = bb; BestAsk = ba; BestBidSize = bbSz; BestAskSize = baSz;
                TotalBidVol = tb; TotalAskVol = ta; Timestamp = ts;
            }
        }

        /// <summary>
        /// Single-lock snapshot for scalping: use top K positions and/or price window bps around mid.
        /// Set either parameter to 0 to disable that filter.
        /// </summary>
        private static bool TryBuildSummary(DepthBook book, int topLevels, double priceWindowBps, out BookSummary s)
        {
            // Lock BOTH in a fixed order
            lock (book.BidsLock)
                lock (book.AsksLock)
                {
                    // Top-of-book via position 0
                    if (!book.Bids.TryGetValue(0, out var topBid) || !book.Asks.TryGetValue(0, out var topAsk))
                    { s = default; return false; }

                    var bestBid = topBid.Price;
                    var bestAsk = topAsk.Price;
                    if (bestBid <= 0 || bestAsk <= 0) { s = default; return false; }

                    var mid = (bestBid + bestAsk) * 0.5;
                    double bidSum = 0, askSum = 0;

                    bool limitByLevels = topLevels > 0;
                    bool limitByWindow = priceWindowBps > 0;
                    double windowFrac = priceWindowBps / 10_000.0; // e.g. 25 bps -> 0.0025
                    double maxBidPrice = limitByWindow ? mid * (1 + windowFrac) : double.MaxValue;
                    double minAskPrice = limitByWindow ? mid * (1 - windowFrac) : double.MinValue;

                    // Iterate by position (0..N-1) to avoid dictionary scans.
                    // Bids
                    int count = 0;
                    foreach (var kv in book.Bids)
                    {
                        if (limitByLevels && count++ >= topLevels) break;
                        var lvl = kv.Value;
                        if (limitByWindow && lvl.Price > maxBidPrice) break;
                        bidSum += (double)lvl.Size;
                    }
                    // Asks
                    count = 0;
                    foreach (var kv in book.Asks)
                    {
                        if (limitByLevels && count++ >= topLevels) break;
                        var lvl = kv.Value;
                        if (limitByWindow && lvl.Price < minAskPrice) break;
                        askSum += (double)lvl.Size;
                    }

                    s = new BookSummary(bestBid, bestAsk, topBid.Size, topAsk.Size, bidSum, askSum, book.LastUpdate);
                    return true;
                }
        }

        private static readonly IReadOnlyDictionary<LiquidityTier, TimeSpan> BaseFreshness =
                                new Dictionary<LiquidityTier, TimeSpan>
                                {
                                    { LiquidityTier.VeryHigh, TimeSpan.FromSeconds(1.2) },
                                    { LiquidityTier.High,     TimeSpan.FromSeconds(1.8) },
                                    { LiquidityTier.Medium,   TimeSpan.FromSeconds(2.5) },
                                    { LiquidityTier.Low,      TimeSpan.FromSeconds(4.0) },
                                };

        private static readonly TimeSpan GraceAfterSubscribe = TimeSpan.FromSeconds(2); // don’t mark stale right after subscribe
        private static readonly TimeSpan MinClamp = TimeSpan.FromSeconds(0.5);
        private static readonly TimeSpan MaxClamp = TimeSpan.FromSeconds(8);

        private TimeSpan ComputeAdaptiveMaxAge(string symbol, DateTime nowEt)
        {
            var tier = TradedSymbolConfig.GetLiquidityTier(symbol);
            var baseAge = BaseFreshness.TryGetValue(tier, out var v) ? v : TimeSpan.FromSeconds(2.5);

            double mult = 1.0;

            // Extended hours: updates are sparser → allow more age
            if (MarketClock.IsOutSideTradingHours())
                mult *= 1.5;

            // First 5 minutes after regular open: extremely chatty → be stricter
            var sinceOpen = MarketClock.TimeSinceRegularOpenEt(nowEt);
            if (sinceOpen.HasValue && sinceOpen.Value.TotalMinutes < 5)
                mult *= 0.8;

            var result = TimeSpan.FromTicks((long)(baseAge.Ticks * mult));
            if (result < MinClamp) result = MinClamp;
            if (result > MaxClamp) result = MaxClamp;
            return result;
        }


        /// <summary>
        /// Given a static TimeSpan, Check if L2 data is stale
        /// </summary>
        public bool IsStale(string symbol, TimeSpan maxAge)
        {
            if (!_books.TryGetValue(symbol, out var book))
                return true;

            // atomic read of 64-bit value
            var lastTicks = System.Threading.Interlocked.Read(ref book.LastUpdateTicks);
            if (lastTicks == 0)
                return true; // never updated

            var last = new DateTime(lastTicks, DateTimeKind.Unspecified); // same kind as TimeHelper.EstNow
            return (TimeHelper.EstNow - last) > maxAge;
        }

        /// <summary>
        /// IBKR L2 cadence varies by symbol/session. 
        /// We scale maxAge by LiquidityTier and session to reduce false “stale” flags:
        /// </summary>
        /// <param name="symbol"></param>
        /// <returns></returns>
        public bool IsStaleAdaptive(string symbol)
        {
            if (!_books.TryGetValue(symbol, out var book)) return true;

            var now = TimeHelper.EstNow;

            // Grace after subscribe
            var subTicks = System.Threading.Interlocked.Read(ref book.SubscribedAtTicks);
            if (subTicks > 0)
            {
                var sinceSub = now - new DateTime(subTicks, DateTimeKind.Unspecified);
                if (sinceSub <= GraceAfterSubscribe) return false;
            }

            var lastTicks = System.Threading.Interlocked.Read(ref book.LastUpdateTicks);
            if (lastTicks == 0) return true;

            var last = new DateTime(lastTicks, DateTimeKind.Unspecified);
            var maxAge = ComputeAdaptiveMaxAge(symbol, now);
            return (now - last) > maxAge;
        }

    }
}
