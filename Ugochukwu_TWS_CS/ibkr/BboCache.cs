using System.Collections.Concurrent;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr
{
    /// <summary>
    /// Uses tickPrice/tickSize (unlimited symbols) to maintain NBBO.
    /// Thread-safe per symbol with a tiny lock; reads are cheap.
    /// Exposes SpreadFraction and a staleness check you can use anywhere.
    /// </summary>
    public sealed class BboCache : IBboCache
    {
        private sealed class Mutable
        {
            public double Bid;
            public decimal BidSize;
            public double Ask;
            public decimal AskSize;
            public DateTime LastBidUpdate;
            public DateTime LastAskUpdate;
            public readonly object Lock = new();
        }

        private readonly ConcurrentDictionary<string, Mutable> _map = new(StringComparer.OrdinalIgnoreCase);

        public void UpdateFromTickPrice(string symbol, int tickType, double price, DateTime now)
        {
            var m = _map.GetOrAdd(symbol, _ => new Mutable());
            lock (m.Lock)
            {
                // IBApi.TickType constants:
                // BID = 1, ASK = 2, DELAYED_BID/ASK also exist; handle both.
                switch (tickType)
                {
                    case 1:     // BID
                    case 66:    // DELAYED_BID
                        if (price > 0) { m.Bid = price; m.LastBidUpdate = now; }
                        break;

                    case 2:     // ASK
                    case 67:    // DELAYED_ASK
                        if (price > 0) { m.Ask = price; m.LastAskUpdate = now; }
                        break;

                    // You can ignore LAST here; it’s not part of BBO
                    default:
                        break;
                }
            }
        }

        public void UpdateFromTickSize(string symbol, int tickType, decimal size, DateTime now)
        {
            var m = _map.GetOrAdd(symbol, _ => new Mutable());
            lock (m.Lock)
            {
                // IBApi.TickType: BID_SIZE = 0, ASK_SIZE = 3, DELAYED_* variants 69/70
                switch (tickType)
                {
                    case 0:     // BID_SIZE
                    case 69:    // DELAYED_BID_SIZE
                        if (size >= 0) { m.BidSize = size; m.LastBidUpdate = now; }
                        break;

                    case 3:     // ASK_SIZE
                    case 70:    // DELAYED_ASK_SIZE
                        if (size >= 0) { m.AskSize = size; m.LastAskUpdate = now; }
                        break;

                    default:
                        break;
                }
            }
        }



        public bool TryGet(string symbol, out BboQuote bbo)
        {
            if (_map.TryGetValue(symbol, out var m))
            {
                lock (m.Lock)
                {
                    bbo = new BboQuote
                    {
                        Bid = m.Bid,
                        BidSize = m.BidSize,
                        Ask = m.Ask,
                        AskSize = m.AskSize,
                        LastBidUpdate = m.LastBidUpdate,
                        LastAskUpdate = m.LastAskUpdate
                    };
                    // Return true only if we have BOTH sides
                    return bbo.HasBid && bbo.HasAsk;
                }
            }
            bbo = default!;
            return false;
        }

        public bool IsStale(string symbol, TimeSpan maxAge)
        {
            if (!_map.TryGetValue(symbol, out var m)) return true;
            var now = TimeHelper.EstNow;
            lock (m.Lock)
            {
                // Require both sides to be fresh
                return (now - m.LastBidUpdate) > maxAge || (now - m.LastAskUpdate) > maxAge;
            }
        }

        public void UpdateFromTickByTickBidAsk(string symbol, double bidPrice, double askPrice, decimal bidSize, decimal askSize, DateTime ts)
        {
            var m = _map.GetOrAdd(symbol, _ => new Mutable());
            lock (m.Lock)
            {
                if (bidPrice > 0) { m.Bid = bidPrice; m.LastBidUpdate = ts; }
                if (askPrice > 0) { m.Ask = askPrice; m.LastAskUpdate = ts; }
                if (bidSize >= 0) m.BidSize = (decimal)bidSize;
                if (askSize >= 0) m.AskSize = (decimal)askSize;
            }
        }
    }
}
