using log4net;
using System.Collections.Concurrent;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.TradeHandler.OrderManager;

namespace Ugochukwu_TWS_CS.ibkr
{
    /// <summary>
    /// Manages trailing take-profit logic for open positions, 
    /// dynamically tightening the trailing distance as profits increase.
    /// </summary>
    public class TrailingTakeProfitManager
    {
        private static ILog logger = LogManager.GetLogger(typeof(TrailingTakeProfitManager));
        private readonly StopLossManager _stopLossManager;
        private readonly ConcurrentDictionary<string, double> _maxProfitTracker = new();
        public StopLossManager StopLossMgr { get { return _stopLossManager; } }

        public TrailingTakeProfitManager(StopLossManager stopLossManager)
        {
            _stopLossManager = stopLossManager;
        }

        /// <summary>
        /// Updates the highest profit observed for the symbol and returns the 
        /// updated trailing take-profit percentage based on new distance thresholds.
        /// returns updated trail percentage
        /// </summary>
        public double? UpdateAndGetTrailingTpPctg(string symbol, double entryPrice, double currentPrice, bool isSell, out bool updatedTrailDistance, out double? updatedTrailingPct)
        {
            logger.Info($"Start UpdateAndGetTrailingTpPctg: symbol: {symbol}, entryPrice: {entryPrice}, isSell: {isSell}, ");

            updatedTrailDistance = false;
            updatedTrailingPct = null;

            var config = TradedSymbolConfig.GetSymbolProfile(symbol);


            if (!_maxProfitTracker.TryGetValue(symbol, out double maxProfit))
                maxProfit = 0.0;

            double currentProfit = isSell
                ? (entryPrice - currentPrice) / entryPrice * 100.0
                : (currentPrice - entryPrice) / entryPrice * 100.0;

            if (currentProfit > maxProfit)
            {
                _maxProfitTracker[symbol] = currentProfit;
                maxProfit = currentProfit;
            }

            double newTrailingDistance = config.TrailingDistancePct;

            if (maxProfit >= 7.0 && config.TrailingDistancePct != 0.5)
            {
                newTrailingDistance = 0.5;
                updatedTrailDistance = true;
            }
            else if (maxProfit >= 5.0 && config.TrailingDistancePct != 0.7)
            {
                newTrailingDistance = 0.7;
                updatedTrailDistance = true;
            }
            else if (maxProfit >= 3.0 && config.TrailingDistancePct != 1.0)
            {
                newTrailingDistance = 1.0;
                updatedTrailDistance = true;
            }

            if (updatedTrailDistance)
            {
                config.TrailingDistancePct = newTrailingDistance;
                updatedTrailingPct = newTrailingDistance;
            }

            logger.Info($"Complete UpdateAndGetTrailingTpPctg: symbol: {symbol}, entryPrice: {entryPrice}, isSell: {isSell}, updatedTrailingPct: {updatedTrailingPct}, " +
                $"updatedTrailDistance: {updatedTrailDistance}, newTrailingDistancePctg: {newTrailingDistance}, currentProfit: {currentProfit}, maxProfit: {maxProfit}, " +
                $"ExitingTrailingDistancePct: {config.TrailingDistancePct}");

            return updatedTrailingPct;
        }



        /// <summary>
        /// Evaluates whether the current price has breached the trailing take-profit threshold based on stored peak.
        /// </summary>
        public double? EvaluateTrailingTP(string symbol, double currentPrice, double trailPct, bool isSell)
        {
            if (!_maxProfitTracker.TryGetValue(symbol, out var peak)) return null;

            double trailMove = peak * (trailPct / 100.0);

            return isSell
                ? (currentPrice <= peak - trailMove ? currentPrice : null)
                : (currentPrice >= peak + trailMove ? currentPrice : null);
        }

        /// <summary>
        /// Resets the max profit tracker for a symbol (e.g., after position exit).
        /// </summary>
        public void Reset(string symbol)
        {
            _maxProfitTracker.TryRemove(symbol, out _);
        }
    }
}
