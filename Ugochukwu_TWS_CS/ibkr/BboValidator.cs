using DocumentFormat.OpenXml.Drawing.Charts;
using log4net;
using OfficeOpenXml.Packaging.Ionic.Zlib;
using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using Ugochukwu_TWS_CS.TradeHandler.OrderManager;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.ibkr
{
    public static class BboValidator
    {
        private static readonly ILog logger = LogManager.GetLogger(typeof(BboValidator));

        // BBO-only imbalance (fallback if full-book OBI unavailable)
        private static decimal ComputeBboObi(BestBidOffer bbo)
        {
            var bidSz = bbo.BestBidSize;
            var askSz = bbo.BestAskSize;
            var sum = bidSz + askSz;
            return sum > 0 ? (bidSz - askSz) / sum : 0m; // -1..+1
        }

        public static (EvalResult, BboValidationDetail) IsBboConfirmingLong(TradeAlert alert, double lastTradePrice, OrderBookImbalanceResult? obiDetail, L2UpdateCache l2UpdateCache)
        {
            string symbol = alert.Symbol;
            var bbo = BestBidOffer.FromBboQuote(alert.Bbo);
            //var bbo = l2UpdateCache.GetBestBidOffer(symbol);
            if (bbo == null)
            {
                var msg = $"BBO missing for {symbol}";
                logger.Error(msg);
                return (new EvalResult(false, msg), new BboValidationDetail());
            }

            // ---- Inputs & quick guards ----
            var tier = GetLiquidityTier(symbol);
            var ask = bbo.BestAskPrice;
            var bid = bbo.BestBidPrice;
            var mid = (ask + bid) * 0.5;
            if (ask <= 0 || bid <= 0 || mid <= 0)
                return (new EvalResult(false, $"Invalid BBO for {symbol}"), new BboValidationDetail());

            // L1 spread (FRACTION)
            var topSpreadFrac = Math.Max(0.0, (ask - bid) / mid);

            // Policy spread cap (FRACTION)
            var isExtendedHours = MarketClock.IsOutSideTradingHours();
            var maxAllowedSpreadFrac = SpreadPolicy.GetMaxAllowedSpreadFraction(symbol, lastTradePrice, alert.ATR, isExtendedHours);

            // Fast gate on spread
            bool goodSpread = topSpreadFrac <= maxAllowedSpreadFrac;

            // Tick proximity: are we lifting the ask?
            var tick = TradedSymbolConfig.GetSymbolProfile(symbol).SymbolMinTicks;
            bool liftingAsk = lastTradePrice >= (double)ask - (double)tick;

            // Prefer full-book OBI, else BBO OBI
            bool usedBookObi = obiDetail is not null;
            decimal obi = usedBookObi ? (decimal)obiDetail!.Imbalance : ComputeBboObi(bbo);

            // Use the OBI threshold from the full-book detail if available; else compute
            double threshold =
                usedBookObi
                ? obiDetail!.AdjustedObiThreshold
                : l2UpdateCache.GetObiThreshold(symbol, lastTradePrice, alert.ATR, alert.RVOL);

            // No extra RVOL loosening here (ComputeThreshold already adapts)
            bool pass = (double)obi >= threshold && liftingAsk && goodSpread;

            string retmsg =
                $"IsBboConfirmingLong={pass}, Sym={symbol}, OBI={obi:F3} src={(usedBookObi ? "book" : "bbo")}, " +
                $"thr={threshold:F3}, LiftingAsk={liftingAsk}, BidSz={bbo.BestBidSize}, AskSz={bbo.BestAskSize}, " +
                $"Bid={bid}, Ask={ask}, TopSpread={topSpreadFrac:P2}, MaxAllowed={maxAllowedSpreadFrac:P2}, Tier={tier}, " +
                $"Tick={tick}, RVOL={alert.RVOL:F2}";

            var eval = new EvalResult(pass, retmsg);
            var detail = new BboValidationDetail
            {
                Symbol = symbol,
                EvalPassed = pass,
                ObiImbalance = (double)obi,
                ObiThreshold = threshold,
                UsedBookObi = usedBookObi,
                GoodSpread = goodSpread,
                MaxAllowedSpreadPct = maxAllowedSpreadFrac, // NOTE: FRACTION; format with P2 in UI
                Spread = ask - bid,
                SpreadPct = topSpreadFrac,                 // NOTE: FRACTION
                LiftingAsk = liftingAsk,
                LiquidityTier = tier,
                BestBidSize = bbo.BestBidSize,
                BestAskSize = bbo.BestAskSize,
                Bid = bid,
                Ask = ask
            };
            return (eval, detail);
        }

        public static (EvalResult, BboValidationDetail) IsBboConfirmingShort(TradeAlert alert, double lastTradePrice, OrderBookImbalanceResult? obiDetail, L2UpdateCache l2UpdateCache = null)
        {
            string symbol = alert.Symbol;
            var bbo = BestBidOffer.FromBboQuote(alert.Bbo);

            if (bbo == null)
            {
                var msg = $"BBO missing for {symbol}";
                logger.Error(msg);
                return (new EvalResult(false, msg), new BboValidationDetail());
            }

            var tier = GetLiquidityTier(symbol);
            var ask = bbo.BestAskPrice;
            var bid = bbo.BestBidPrice;
            var mid = (ask + bid) * 0.5;
            if (ask <= 0 || bid <= 0 || mid <= 0)
                return (new EvalResult(false, $"Invalid BBO for {symbol}"), new BboValidationDetail());

            var topSpreadFrac = Math.Max(0.0, (ask - bid) / mid);
            var isExtendedHours = MarketClock.IsOutSideTradingHours();
            var maxAllowedSpreadFrac = SpreadPolicy.GetMaxAllowedSpreadFraction(symbol, lastTradePrice, alert.ATR, isExtendedHours);
            bool goodSpread = topSpreadFrac <= maxAllowedSpreadFrac;

            // Prefer full-book OBI
            bool usedBookObi = obiDetail is not null;
            decimal obi = usedBookObi ? (decimal)obiDetail!.Imbalance : ComputeBboObi(bbo);

            // Tick proximity: are we hitting the bid?
            var tick = TradedSymbolConfig.GetSymbolProfile(symbol).SymbolMinTicks;
            bool hittingBid = lastTradePrice <= (double)bid + (double)tick;

            // Threshold source
            double threshold =
                usedBookObi
                ? obiDetail!.AdjustedObiThreshold
                : l2UpdateCache.GetObiThreshold(symbol, lastTradePrice, alert.ATR, alert.RVOL);

            bool pass = (double)obi <= -threshold && hittingBid && goodSpread;

            string retmsg =
                $"IsBboConfirmingShort={pass}, Sym={symbol}, OBI={obi:F3} src={(usedBookObi ? "book" : "bbo")}, " +
                $"thr={threshold:F3}, HittingBid={hittingBid}, BidSz={bbo.BestBidSize}, AskSz={bbo.BestAskSize}, " +
                $"Bid={bid}, Ask={ask}, TopSpread={topSpreadFrac:P2}, MaxAllowed={maxAllowedSpreadFrac:P2}, Tier={tier}, " +
                $"Tick={tick}, RVOL={alert.RVOL:F2}";

            var eval = new EvalResult(pass, retmsg);
            var detail = new BboValidationDetail
            {
                Symbol = symbol,
                EvalPassed = pass,
                ObiImbalance = (double)obi,
                ObiThreshold = threshold,
                UsedBookObi = usedBookObi,
                GoodSpread = goodSpread,
                MaxAllowedSpreadPct = maxAllowedSpreadFrac, // FRACTION
                Spread = ask - bid,
                SpreadPct = topSpreadFrac,                 // FRACTION
                HittingBid = hittingBid,
                LiquidityTier = tier,
                BestBidSize = bbo.BestBidSize,
                BestAskSize = bbo.BestAskSize,
                Bid = bid,
                Ask = ask
            };
            return (eval, detail);
        }
    }

}
