using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr
{
    public sealed class BboResolver
    {
        private readonly IBboCache _bbo;
        private readonly IL2TopOfBook _l2Top; // <— was L2UpdateCache

        public BboResolver(IBboCache bbo, IL2TopOfBook l2Top) // <— ctor changed
        {
            _bbo = bbo;
            _l2Top = l2Top;
        }

        public bool TryGetBbo(string symbol, TimeSpan maxAge, out BboQuote bbo)
        {
            if (_bbo.TryGet(symbol, out bbo) && !_bbo.IsStale(symbol, maxAge))
                return true;

            // Fallback: derive best levels from L2 position 0 if present/fresh
            if (_l2Top.TryGetTopOfBookFromL2(symbol, out var bidPx, out var bidSz, out var askPx, out var askSz, out var t))
            {
                if ((TimeHelper.EstNow - t) <= maxAge && bidPx > 0 && askPx > 0)
                {
                    bbo = new BboQuote
                    {
                        Bid = bidPx,
                        BidSize = bidSz,
                        Ask = askPx,
                        AskSize = askSz,
                        LastBidUpdate = t,
                        LastAskUpdate = t
                    };
                    return true;
                }
            }

            bbo = default!;
            return false;
        }
    }
}
