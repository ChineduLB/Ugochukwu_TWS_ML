using DocumentFormat.OpenXml.Drawing.Charts;
using log4net;
using System.Collections.Concurrent;
using System.Text;
using Ugochukwu_TWS_CS.BackTest;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using Ugochukwu_TWS_CS.Migrations;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using Ugochukwu_TWS_CS.TradeHandler.OrderManager;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr
{

    public sealed class EntrySignalManager
    {
        private static ILog logger = LogManager.GetLogger(typeof(EntrySignalManager));
        private readonly EntrySignalEvaluator _evaluator;
        private readonly L2UpdateCache _l2Cache;
        IbkrService _ibkrService;
        private readonly ISignalDbWriter _signalDbWriter;


        // prevent duplicate entries per symbol when multiple workers process concurrently
        private readonly ConcurrentDictionary<string, SemaphoreSlim> _symbolLocks = new();

        public EntrySignalManager(EntrySignalEvaluator evaluator, L2UpdateCache l2Cache,
            IbkrService ibkrService, ISignalDbWriter signalDbWriter)//, ISignalDbWriter signalDbWriter)
        {
            _evaluator = evaluator;
            _l2Cache = l2Cache;
            _ibkrService = ibkrService;
            _signalDbWriter = signalDbWriter;
        }

        // called by your worker threads
        public void OnEntry(string symbol, TradeAlert alert)
        {
            logger.Info($"Start Entry Signal Check for: {symbol}");

            // ensure one active decision per symbol at a time
            var gate = _symbolLocks.GetOrAdd(symbol, _ => new SemaphoreSlim(1, 1));
            if (!gate.Wait(0)) // someone else is already evaluating this symbol
            {
                logger.Debug($"Skip OnEntry: {symbol} evaluation already in progress.");
                return;
            }


            try
            {
                _ibkrService.OrderManager.LogAllOpenOrders(_ibkrService);
                var openOrders = _ibkrService.GetOpenOrdersBySymbol(alert.Symbol);

                _ibkrService.LogAllOpenPositions();
                Position openPosition = _ibkrService.GetPosition(alert.Symbol);

                if (_ibkrService.HasOpenPosition(openPosition) || _ibkrService.HasOpenOrders(openOrders))
                {
                    // Open Position with unfilled Orders... Manage existing orders
                    logger.Info($"Open Position or Orders Exists for {alert.Symbol}");
                    return;
                }

                if (!_ibkrService.RealTimeBarsExistFor(alert))
                {
                    logger.Warn($"Realtime Bars Not yet available for {alert.Symbol}");
                    return;
                }

                logger.Info($"Start Check Entry Possibility for: {symbol}, Open: {alert.Open}, Close: {alert.Close}, " +
                            $"VwapBand: {alert.VWAP}, UpperVvap: {alert.UpperVWAP}, lowerVap:{alert.LowerVWAP}. " +
                            $"EmaShort: {alert.EmaShort}, EmaShort: {alert.EmaMid}, RVOL: {alert.RVOL}, RSI: {alert.RSI}, ");



                bool isExtended = MarketClock.IsOutSideTradingHours();
                double lastTradedPrice = _ibkrService.GetLastTradePriceOrDefault(alert.Symbol);


                // Eval Long - log details to file and db if eval passed
                var longRes = _evaluator.EvaluateLongEntry(alert, lastTradedPrice, isExtended);
                SignalFileLogger.AppendCombinedSignalIfPassed("LONG", alert.Symbol, alert, longRes);
                WritePassResultToDB("LONG", alert.Symbol, alert, longRes, lastTradedPrice);

                // eval Short - log details to file and db if eval passed
                var shortRes = _evaluator.EvaluateShortEntry(alert, lastTradedPrice, isExtended);
                SignalFileLogger.AppendCombinedSignalIfPassed("SHORT", alert.Symbol, alert, shortRes);
                WritePassResultToDB("SHORT", alert.Symbol, alert, shortRes, lastTradedPrice);

                //bool longPassed = longRes.Passed || longRes.Score


                if (longRes.Passed && !shortRes.Passed)
                {
                    logger.Info($"LONG signal confirmed for {symbol}, Details: {longRes}");
                    PlaceLongOrder(symbol, alert, longRes, lastTradedPrice);   // your implementation
                }
                else if (shortRes.Passed && !longRes.Passed)
                {
                    logger.Info($"SHORT signal confirmed for {symbol}, Details: {shortRes}");
                    PlaceShortOrder(symbol, alert, shortRes, lastTradedPrice); // your implementation
                }
                else if (shortRes.Passed && longRes.Passed)
                {
                    logger.Info($"SHORT & LONG signal both passed for: {symbol} (rare), choose the stronger normalized edge");
                    // If both passed (rare) or both failed, choose the stronger normalized edge:
                    var longEdge = ComputeEdge(longRes, isLong: true);
                    var shortEdge = ComputeEdge(shortRes, isLong: false);

                    if (longEdge > 0 && longEdge > shortEdge)
                    {
                        logger.Info($"LONG chosen by edge for {symbol}. Edge={longEdge:F4} Details: {longRes}");
                        PlaceLongOrder(symbol, alert, longRes, lastTradedPrice);
                    }
                    else if (shortEdge > 0 && shortEdge > longEdge)
                    {
                        logger.Info($"SHORT chosen by edge for {symbol}. Edge={shortEdge:F4} Details: {shortRes}");
                        PlaceShortOrder(symbol, alert, shortRes, lastTradedPrice);
                    }
                    else
                    {
                        logger.Debug($"No entry for {symbol}. longEdge={longEdge:F4}, shortEdge={shortEdge:F4}");
                    }
                }
                else
                {
                    // No Vaiable Entry Found 
                    logger.Info($"No Vaiable Entry Found For {symbol}, ShortEntry: {shortRes.Passed}, LongEntry: {longRes.Passed}");
                }

                logger.Info($"Complete Check Entry Possibility for: {symbol}, Open: {alert.Open}, Close: {alert.Close}, " +
                            $"VwapBand: {alert.VWAP}, UpperVvap: {alert.UpperVWAP}, lowerVap:{alert.LowerVWAP}. " +
                            $"EmaShort: {alert.EmaShort}, EmaShort: {alert.EmaMid}, RVOL: {alert.RVOL}, RSI: {alert.RSI}, ");
            }
            catch (Exception ex)
            {
                logger.Error($"OnEntry failed for {symbol}, \n{ex}");
            }
            finally
            {
                gate.Release();
            }
        }

        private static double ComputeEdge(CombinedSignalResult res, bool isLong)
        {
            if (res.ObiDetail != null || res.BboDetail != null)
            {
                // prefer OBI details; fall back to BBO-derived fields
                var obi = res.ObiDetail?.Imbalance ?? res.BboDetail?.ObiImbalance ?? 0.0;
                var thr = res.ObiDetail?.AdjustedObiThreshold ??
                          res.BboDetail?.ObiThreshold ??
                          double.MaxValue; // if unknown, edge will be negative

                return isLong ? obi - thr : -obi - thr;
            }

            // indicators-only
            return res.IndicatorEdge ?? 0.0;
        }

        // TODO: implement your order routing
        private void PlaceLongOrder(string symbol, TradeAlert alert, CombinedSignalResult ctx, double lastTradedPrice)
        {
            logger.Info($"Start PlaceLongOrder for {symbol}, Details: \n ctx");
            if (MarketClock.IswithingTradingHours())
                _ibkrService.PlaceLongEntryAndTrailStopOrder(alert);
            else
                _ibkrService.PlaceBuyStopLimitOrder(alert);
        }


        private void PlaceShortOrder(string symbol, TradeAlert alert, CombinedSignalResult ctx, double lastTradedPrice)
        {
            logger.Info($"Start PlaceShortOrder for {symbol}, Details: \n ctx");
            if (MarketClock.IswithingTradingHours())
                _ibkrService.PlaceShortEntryAndTrailStopOrder(alert);
            else
                _ibkrService.PlaceSellStopLimitOrder(alert);
        }

        /// <summary>
        /// Writes Passed evals to DB - Only Passed Evals are written
        /// </summary>
        private void WritePassResultToDB(string side, string symbol, TradeAlert alert, CombinedSignalResult res, double lastTradedPrice)
        {
            if (res is null || !res.Passed)
            {
                logger.Info($"SKIPPED WritePassResultToDB for {symbol}, res.Passed: {res.Passed}, side: {side}, lastTradedPrice: {lastTradedPrice}," +
                    $"AlertTime: {alert.Time}, Close: {alert.Close}, Open: {alert.Open}, High: {alert.High}, Low: {alert.Low}");
                return;
            }

            // hot path: just enqueue; background service writes to DB
            logger.Info($"Start Enqueue WritePassResultToDB for  {symbol}, res.Passed: {res.Passed}, side: {side}, " +
                $"lastTradedPrice: {lastTradedPrice}");

            alert.LastTradedPrice = lastTradedPrice;
            var accepted = _signalDbWriter.WriteIfPassed(side, symbol, alert, res);
            if (!accepted)
                logger.Warn($"SignalDbWriter dropped row (queue full or not passed). {symbol} {alert.Time} {side}");
            else
                logger.Info($"Complete Enqueue WritePassResultToDB for {symbol}, res.Passed: {res.Passed}, side: {side}, lastTradedPrice: {lastTradedPrice}  ");
        }
    }
}
