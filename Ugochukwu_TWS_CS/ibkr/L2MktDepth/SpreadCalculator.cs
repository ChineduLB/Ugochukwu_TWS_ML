using DocumentFormat.OpenXml.Bibliography;
using log4net;
using System.Runtime.Intrinsics.X86;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr.L2MktDepth
{

    /// <summary>
    /// TopOfBookSpreadCalculator: best for live 1-min entry gating
    /// Entry determination (real-time) → use TopOfBookSpread% as hard cutoff.
    /// (If spread > 0.3% on MARA, skip the trade immediately.)
    /// This function calculates the weighted average bid-ask spread % across the top levels of the order book, 
    /// using liquidity at each level as a weight. 
    /// You use that number to decide if the market is “tight enough” to safely scalp.
    /// </summary>
    public sealed class TopOfBookSpreadCalculator : ISpreadCalculator
    {
        private static ILog logger = LogManager.GetLogger(typeof(TopOfBookSpreadCalculator));

        /// <summary>
        /// L1 overload (preferred for runtime)
        /// </summary>
        /// <param name="bestBid"></param>
        /// <param name="bestAsk"></param>
        /// <returns>double</returns>
        public double? GetSpreadFraction(double bestBid, double bestAsk)
        {
            if (bestBid <= 0 || bestAsk <= 0) return null;
            var mid = (bestAsk + bestBid) * 0.5;
            if (mid <= 0) return null;

            var spreadAbs = Math.Max(0.0, bestAsk - bestBid); // clamp crossed/locked
            var frac = spreadAbs / mid;
            return frac; // FRACTION (e.g., 0.003 == 0.30%)
        }

        /// <summary>
        /// not typically used for this calculator, but provided for interface completeness - 
        /// use GetSpreadFraction(double bestBid, double bestAsk) for Runtime HotPath )
        /// </summary>
        public double? GetSpreadFraction(string symbol, Func<string, (List<DepthLevel> bids, List<DepthLevel> asks)?> snapshotProvider, int levels = 1)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// AverageSpreadCalculator: best for symbol monitoring / research
    /// research / health metric to decide which stocks you even want in your scalping basket.
    /// Ongoing symbol monitoring / filtering → use AverageSpread% over sessions/days.
    /// (If symbol often runs > 0.5% avg spread, maybe exclude it from your daily scan list.)
    /// </summary>
    public sealed class AverageSpreadCalculator : ISpreadCalculator
    {
        private static ILog logger = LogManager.GetLogger(typeof(AverageSpreadCalculator));

        public double? GetSpreadFraction(string symbol, Func<string, (List<DepthLevel> bids, List<DepthLevel> asks)?> snapshotProvider, int levels = 5)
        {
            logger.Info($"Start GetAverageSpreadFraction for {symbol} (levels={levels})");

            if (levels <= 0) return null;

            var snap = snapshotProvider(symbol);
            if (snap is null) return null;

            var (allBids, allAsks) = snap.Value;
            if (allBids.Count == 0 || allAsks.Count == 0) return null;

            var bids = allBids.OrderByDescending(b => b.Price).Take(levels).ToList();
            var asks = allAsks.OrderBy(a => a.Price).Take(levels).ToList();

            var pairCount = Math.Min(bids.Count, asks.Count);
            if (pairCount == 0) return null;

            double totalWeighted = 0.0, totalWeight = 0.0;

            for (int i = 0; i < pairCount; i++)
            {
                var bid = bids[i];
                var ask = asks[i];

                double weight = (double)decimal.Min(bid.Size, ask.Size);
                if (weight <= 0) continue;

                var spreadAbs = Math.Max(0.0, ask.Price - bid.Price);
                var mid = (ask.Price + bid.Price) * 0.5;
                if (mid <= 0) continue;

                var frac = spreadAbs / mid;
                totalWeighted += frac * weight;
                totalWeight += weight;
            }
            var result = totalWeight > 0 ? totalWeighted / totalWeight : (double?)null;

            logger.Info(
                $"Complete GetAverageSpreadFraction for {symbol}, totalWeighted: {totalWeighted}, " +
                $"levelsUsed: {pairCount}, totalWeight: {totalWeight}, avgFrac: {result?.ToString("G6") ?? "null"}," +
                $"bids.Count; {bids.Count}, asks.Count: {asks.Count}, ");

            return result;
            
        }

        /// <summary>
        /// L1 overload (not typically used for this calculator, but provided for interface completeness)
        /// </summary>
        /// <param name="bestBid"></param>
        /// <param name="bestAsk"></param>
        /// <returns></returns>
        public double? GetSpreadFraction(double bestBid, double bestAsk)
        {
            if (bestBid <= 0 || bestAsk <= 0) return null;
            var mid = (bestAsk + bestBid) * 0.5;
            if (mid <= 0) return null;
            var spreadAbs = Math.Max(0.0, bestAsk - bestBid);
            return spreadAbs / mid; // FRACTION
        }
    }


}
