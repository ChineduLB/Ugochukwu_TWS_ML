using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr.L2MktDepth
{

    public sealed class SpreadService
    {
        private readonly TopOfBookSpreadCalculator _top;
        private readonly AverageSpreadCalculator _avg;

        public SpreadService(TopOfBookSpreadCalculator top, AverageSpreadCalculator avg)
        { 
            _top = top; 
            _avg = avg; 
        }

        public double? GetTopOfBookSpreadFraction(double bestBid, double bestAsk)
            => _top.GetSpreadFraction(bestBid, bestAsk);

        public double? GetAverageSpreadFraction(string symbol,
            Func<string, (List<DepthLevel>, List<DepthLevel>)?> snapshotProvider,
            int levels = 5)
            => _avg.GetSpreadFraction(symbol, snapshotProvider, levels);

        // Optional percent helpers:
        public double? GetTopOfBookSpreadPercent(double bestBid, double bestAsk)
            => GetTopOfBookSpreadFraction(bestBid, bestAsk) * 100.0;

        public double? GetAverageSpreadPercent(string s, Func<string, (List<DepthLevel>, List<DepthLevel>)?> snap, int levels = 5)
            => GetAverageSpreadFraction(s, snap, levels) * 100.0;
    }


}
