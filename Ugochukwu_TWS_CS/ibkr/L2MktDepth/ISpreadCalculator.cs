using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr.L2MktDepth
{
    public interface ISpreadCalculator
    {

        /// <summary>
        /// Returns spread as a FRACTION (e.g., 0.002 == 0.20%) or null if unavailable.
        /// The snapshotProvider must return already-snapshotted and thread-safe lists.
        /// NOTE: 'levels' is used only by Average calculators; ignored by TopOfBook calculators.
        /// </summary>
        double? GetSpreadFraction(
            string symbol,
            Func<string, (List<DepthLevel> bids, List<DepthLevel> asks)?> snapshotProvider,
            int levels = 1);

        /// <summary>
        /// L1 overload: compute spread FRACTION directly from best bid/ask.
        /// Clamps crossed/locked to 0; returns null if inputs invalid.
        /// </summary>
        double? GetSpreadFraction(double bestBid, double bestAsk);
    }
}
