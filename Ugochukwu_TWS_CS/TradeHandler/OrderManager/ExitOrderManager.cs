using System.Collections.Concurrent;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.Model;
using System;
using System.Collections.Generic;
using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using log4net;
using log4net.Layout.Arrangements;


namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    public class ExitOrderManager
    {
        private static ILog logger = LogManager.GetLogger(typeof(ExitOrderManager));
        private readonly IServiceProvider _serviceProvider;
        private readonly IbkrService _ibkrService;
        private readonly ExitTrendAnalyzer _exitTrendAnalyzer;
        private readonly ExitOrderPlacementManager _exitOrderPlcmntMgr;
        private readonly UnfilledExitOrderHandler _unfldExitOrderHndlr;

        public ExitOrderManager(IbkrService ibkrService, ExitTrendAnalyzer exitTrendAnalyzer, 
            ExitOrderPlacementManager exitOrderPlacementManager, UnfilledExitOrderHandler unfilledExitOrderHandler)
        {
            _ibkrService = ibkrService;
            _exitTrendAnalyzer = exitTrendAnalyzer;
            _exitOrderPlcmntMgr = exitOrderPlacementManager;
            _unfldExitOrderHndlr = unfilledExitOrderHandler;
        }

        /// <summary>
        /// This is called from Realtime Bar Tick from IBKR
        /// alert contains the latest HLOCV from IBKR -  all populated in EntryExitManager.ManageOpenPositionsOnBarTick
        /// Check for take-profit / stop-loss based on trailing stop %
        /// </summary>
        /// <param name="symbol"></param>
        public void OnTick(string symbol, TradeAlert alert)
        {
            // Currently handling just TP/SL



            var position = _ibkrService.GetPosition(symbol);
            var openOrders = _ibkrService.GetOpenOrdersBySymbol(symbol);

            // If no Position return...
            if (position == null || position.Quantity == 0)
                return;

            if (position.RecentBars.Count < 1)
            {
                logger.Error($"Missing Recent Bars for Position on {position.Symbol}");
                return;
            }

            logger.Info($"Position Values before Update with RealtimeBar Detail. Price: {position.RecentBars[^1].Price}, Open: {position.RecentBars[^1].Open}, " +
                $"Close: {position.RecentBars[^1].Close}, High: {position.RecentBars[^1].High}, Low: {position.RecentBars[^1].Low}, Vol: {position.RecentBars[^1].Volume}, ");

            // this is called from Realtime Bar Tick from IBKR
            // alert contains the latest HLOCV from IBKR
            // all populated in EntryExitManager.ManageOpenPositionsOnBarTick
            position.RecentBars[^1].Price = alert.Price;
            position.RecentBars[^1].Open = alert.Open;
            position.RecentBars[^1].Close = alert.Close;
            position.RecentBars[^1].High = alert.High;
            position.RecentBars[^1].Low = alert.Low;
            position.RecentBars[^1].Volume = alert.Volume;
            var latestBar = position.RecentBars[^1];

            logger.Info($"Position Values after Update with RealtimeBar Detail. Price: {latestBar.Price}, Open: {latestBar.Open}, " +
                $"Close: {latestBar.Close}, High: {latestBar.High}, Low: {latestBar.Low}, Vol: {latestBar.Volume}, ");


            bool isLong = position.IsLong;
            double currentPrice = latestBar.Close;

            // Update Ticks for TrendAnalyser
            _exitTrendAnalyzer.RecordTick(symbol, currentPrice);


            // Update Position PNL
            _ibkrService.UpdatePositionPnl(symbol, currentPrice);


            // Check Exit order
            (bool hasOpenExitOrder, List<OrderDetail> orderDetails) = _ibkrService.HasOpenExitOrders(symbol);
            if (hasOpenExitOrder)
            {
                if (orderDetails.Count > 1 || openOrders.Count > 1)
                {
                    throw new Exception($"Multiple ExitOrder Orders for: {symbol}, Count: {orderDetails?.Count}, Cancelling all");
                }
                else
                {
                    logger.Info($"[UpdatePositionPnlOnPriceTick]... Start Handle Unfilled ExitOrder orders for Symbol:  {symbol}");

                    var order = orderDetails.FirstOrDefault();
                    _unfldExitOrderHndlr.HandleUnfilledExitOrders(symbol, currentPrice, order, position, latestBar);

                    logger.Info($"[UpdatePositionPnlOnPriceTick]... Complete Handle Unfilled ExitOrder orders for Symbol: {symbol} ");
                }
            }
            else
            {
                // ==========  Has No Existing Exit Orders ==============


                logger.Info($"Start Handle {position.PositionType} Position with no Exit Order for {position.Symbol}");
                double entryPrice = position.EntryPrice;

                // isSell refers to the child order, if Position is Long(BUY), then Exit order action is SELL
                // if Position is Short(SELL), the Exit Order action is BUY
                bool isSell = position.IsShort;
                string action = position.IsShort ? "BUY" : "SELL";

                // ✅ Check Stop Loss - Checks if the current price has breached the calculated stop-loss threshold
                // If so, an exit order is submitted and tracking state is cleared.
                var stopLossTrigger = _ibkrService._stopLossManager.CheckStopLossBreachedOrInProfitForExistingPosition(symbol, entryPrice, currentPrice, position);
                if (stopLossTrigger.Action != StopOrderAction.None)
                {
                    if (stopLossTrigger.Action == StopOrderAction.PlaceStaticStopLoss)
                    {
                        logger.Info($"Start stopLossTrigger CreateLimitOrder for {symbol}, currentPrice: {currentPrice}, action: {action}, StopPrice: {stopLossTrigger.StopPrice.Value}");
                        var stopOrder = OrderFactory.CreateLimitOrder(action, Math.Abs(position.Quantity), symbol, (double)stopLossTrigger.StopPrice.Value);
                        stopOrder.IsExit = true;
                        _exitOrderPlcmntMgr.SubmitExitOrder(symbol, stopOrder);
                    }
                    else if (stopLossTrigger.Action == StopOrderAction.PlaceTrailingStop)
                    {
                        logger.Info($"Start stopLossTrigger CreateTrailStop for {symbol}, currentPrice: {currentPrice}, action: {action}, TrailPercent: {stopLossTrigger.TrailPercent.Value}");
                        var trailpOrder = OrderFactory.CreateTrailingStopOrder(action, Math.Abs(position.Quantity), stopLossTrigger.TrailPercent.Value, symbol, currentPrice);
                        trailpOrder.IsExit = true;
                        _exitOrderPlcmntMgr.SubmitExitOrder(symbol, trailpOrder);
                    }

                    _ibkrService._trailingTPManager.Reset(symbol);
                    return;
                }

                // ✅ Check Take Profit - Submit Trailing or Limit Exit Order depending on live scenario -
                // ✅ return null if not in profit
                OrderDetail? orderDetail = _ibkrService._stopLossManager.CheckTakeProfit(symbol, entryPrice, currentPrice, isSell, position);
                if (orderDetail != null)
                {
                    logger.Info($"Start takeProfit Create {orderDetail.OrderType} for {symbol}, currentPrice: {currentPrice}, action: {orderDetail.Action}, \n{orderDetail}");
                    orderDetail.IsExit = true;
                    _exitOrderPlcmntMgr.SubmitExitOrder(symbol, orderDetail);
                    _ibkrService._trailingTPManager.Reset(symbol);
                    return;
                }

                // ✅ Update and tighten Trailing TP - Tracks the maximum profit % seen so far for this symbol.
                // If profit exceeds certain thresholds (3%, 5%, 7%), it tightens the configured TrailingDistancePct.
                // Calculates the new trailing TP price using that updated tighter %
                // If the current price is far enough from the new peak, a Trailing TP exit is submitted
                // This allows your stop to move up/down with price, and lock in gains without exiting too early.
                bool updated;
                double? newTrailPct;
                var trailingTP = _ibkrService._trailingTPManager.UpdateAndGetTrailingTpPctg(symbol, entryPrice, currentPrice, isSell, out updated, out newTrailPct);
                if (updated && trailingTP.HasValue)
                {
                    logger.Info($"Start trailingTP CreateTrailingStopOrder for {symbol}, currentPrice: {currentPrice}, action: {action}, trailingTP.Value: {trailingTP.Value}, new newTrailPct: {newTrailPct}");
                    var trailOrder = OrderFactory.CreateTrailingStopOrder(action, position.Quantity, trailingTP.Value, symbol, currentPrice);
                    trailOrder.IsExit = true;
                    _exitOrderPlcmntMgr.SubmitExitOrder(symbol, trailOrder);
                }
            }
        }
    }



}
