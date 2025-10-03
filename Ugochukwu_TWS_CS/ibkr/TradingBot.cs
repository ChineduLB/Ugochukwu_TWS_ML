using IBApi;
using log4net;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using static System.Runtime.InteropServices.JavaScript.JSType;
using Constants = Ugochukwu_TWS_CS.Model.Constants;

namespace Ugochukwu_TWS_CS.ibkr
{
    public partial class IbkrService
    {
        public IbkrUtils _ibkrUtils { get; } = new IbkrUtils();



        private OrderCancel GetOrderCancel()
        {
            OrderCancel orderCancel = new OrderCancel();
            return orderCancel;
        }

        public void CancelOrder(int orderid, string ticker)
        {
            try
            {
                // Cancels the Order, Order is removed from orders dictionary on OrderStatus callback
                logger.Info($"Start Canceling Order for _ticker: {ticker}, OrderId:{orderid}");
                ClientSocket.cancelOrder(orderid, GetOrderCancel());
                logger.Info($"Complete Canceling Order for _ticker: {ticker}, OrderId:{orderid}");
            }
            catch (Exception ex)
            {
                logger.Error($"Error Canceling Order for _ticker: {ticker}, OrderId:{orderid} \n{ex}");
            }
        }

        public int PlaceSellLimitOrder(TradeAlert tradeAlert)
        {
            logger.Info($"Start PlaceLimitOrder for {tradeAlert.Ticker}");

            Contract contract = new Contract();
            contract.Symbol = tradeAlert.Ticker.ToUpper();
            contract.SecType = tradeAlert.SecType.ToUpper();
            contract.Exchange = tradeAlert.Exchange.ToUpper();
            contract.Currency = tradeAlert.Currency.ToUpper();

            Order orderInfo = new Order();
            //NextOrderId++;
            orderInfo.OrderId = NextOrderId;
            orderInfo.OrderType = "LMT";
            orderInfo.Action = Model.Constants.SELL;
            orderInfo.TotalQuantity = Math.Abs(Convert.ToInt32(tradeAlert.TotalQuantity));
            orderInfo.LmtPrice = tradeAlert.Price;
            orderInfo.Transmit = true;
            //orderInfo.OutsideRth = true;
            orderInfo.Tif = "GTC"; //_tradeAlert.Tif -- "GTC" OR "DAY";

            //orderInfo.AllOrNone = true;
            PlaceIbkrOrder(orderInfo.OrderId, contract, orderInfo);
            LogPlaceOrderCompleteDetails(contract, orderInfo, "PlaceSellLimitOrder");
            return orderInfo.OrderId;
        }

        public void LogPlaceOrderCompleteDetails(Contract contract, Order orderInfo, string funcname)
        {
            logger.Info($"Complete Execute {funcname} for _ticker: {contract.Symbol}, Type: {orderInfo.OrderType}, Action: {orderInfo.Action}, TotalQty: {orderInfo.TotalQuantity}," +
                $" LimitPrice: {orderInfo.LmtPrice}, TIF: {orderInfo.Tif}, OrderID: {orderInfo.OrderId}, TrailPctg: {orderInfo.TrailingPercent}, TrailStopPrice: {orderInfo.TrailStopPrice}," +
                $" AuxPrice: {orderInfo.AuxPrice}, ParentId:  {orderInfo.ParentId}, PermId: {orderInfo.ParentId}");
        }

        public int PlaceBuyLimitOrder(TradeAlert tradeAlert)
        {
            logger.Info($"Start Place Buy LimitOrder for {tradeAlert.Ticker}");

            Contract contract = new Contract();
            contract.Symbol = tradeAlert.Ticker.ToUpper();
            contract.SecType = tradeAlert.SecType.ToUpper();
            contract.Exchange = tradeAlert.Exchange.ToUpper();
            contract.Currency = tradeAlert.Currency.ToUpper();

            Order orderInfo = new Order();
            //NextOrderId++;
            orderInfo.OrderId = NextOrderId;
            orderInfo.OrderType = "LMT";
            orderInfo.Action = Model.Constants.BUY;
            orderInfo.TotalQuantity = Math.Abs(Convert.ToInt32(tradeAlert.TotalQuantity));
            orderInfo.LmtPrice = tradeAlert.Price;
            orderInfo.Transmit = true;
            //orderInfo.OutsideRth = true;
            orderInfo.Tif = "GTC"; //_tradeAlert.Tif -- "GTC" OR "DAY";
            //orderInfo.AllOrNone = true;

            PlaceIbkrOrder(orderInfo.OrderId, contract, orderInfo);
            LogPlaceOrderCompleteDetails(contract, orderInfo, "PlaceBuyLimitOrder");

            return orderInfo.OrderId;
        }

        public int PlaceBuyStopLimitOrder(TradeAlert tradeAlert)
        {
            logger.Info($"Start Place Stop Limit Buy LimitOrder for {tradeAlert.Ticker}");

            Contract contract = new Contract();
            contract.Symbol = tradeAlert.Ticker.ToUpper();
            contract.SecType = tradeAlert.SecType.ToUpper();
            contract.Exchange = tradeAlert.Exchange.ToUpper();
            contract.Currency = tradeAlert.Currency.ToUpper();

            Order orderInfo = new Order();
            orderInfo.OrderId = NextOrderId;
            orderInfo.OrderType = "STP LMT";
            orderInfo.Action = Model.Constants.BUY;
            orderInfo.TotalQuantity = Math.Abs(Convert.ToInt32(tradeAlert.TotalQuantity));
            orderInfo.LmtPrice = tradeAlert.Price;
            var minusPctg = Math.Round((orderInfo.LmtPrice * 0.002), 2, MidpointRounding.AwayFromZero);
            orderInfo.AuxPrice = Math.Round((orderInfo.LmtPrice - minusPctg), 2, MidpointRounding.AwayFromZero);
            orderInfo.Transmit = true;
            orderInfo.Tif = "GTC"; //_tradeAlert.Tif -- "GTC" OR "DAY";

            PlaceIbkrOrder(orderInfo.OrderId, contract, orderInfo);
            LogPlaceOrderCompleteDetails(contract, orderInfo, "PlaceBuyStopLimitOrder");

            return orderInfo.OrderId;
        }

        public int PlaceSellStopLimitOrder(TradeAlert tradeAlert)
        {
            logger.Info($"Start PlaceSellStopLimitOrder for {tradeAlert.Ticker}");

            Contract contract = new Contract();
            contract.Symbol = tradeAlert.Ticker.ToUpper();
            contract.SecType = tradeAlert.SecType.ToUpper();
            contract.Exchange = tradeAlert.Exchange.ToUpper();
            contract.Currency = tradeAlert.Currency.ToUpper();

            Order orderInfo = new Order();
            //NextOrderId++;
            orderInfo.OrderId = NextOrderId;
            orderInfo.OrderType = "STP LMT";
            orderInfo.Action = Model.Constants.SELL;
            orderInfo.TotalQuantity = Math.Abs(Convert.ToInt32(tradeAlert.TotalQuantity));
            orderInfo.LmtPrice = tradeAlert.Price;
            var plusPctg = Math.Round((orderInfo.LmtPrice * 0.002), 2, MidpointRounding.AwayFromZero);
            orderInfo.AuxPrice = orderInfo.LmtPrice + plusPctg;
            orderInfo.Transmit = true;
            orderInfo.Tif = "GTC"; //_tradeAlert.Tif -- "GTC" OR "DAY";

            PlaceIbkrOrder(orderInfo.OrderId, contract, orderInfo);
            LogPlaceOrderCompleteDetails(contract, orderInfo, "PlaceSellStopLimitOrder");
            return orderInfo.OrderId;
        }


        public int PlaceLongEntryAndTrailStopOrder(TradeAlert tradeAlert)
        {
            logger.Info($"=================  Start PlaceLongEntryAndTrailStopOrder for {tradeAlert.Ticker} =================");

            Order parentOrder = new Order();
            Order stopLossOrder = new Order();
            Contract contract = new Contract();

            contract.Symbol = tradeAlert.Ticker.ToUpper(); // "EUR"
            contract.SecType = tradeAlert.SecType.ToUpper(); // "CASH";
            contract.Exchange = tradeAlert.Exchange.ToUpper(); // "IDEALPRO";
            contract.Currency = tradeAlert.Currency.ToUpper(); // "USD";

            // EntryOrder Order Details
            //NextOrderId++;
            parentOrder.OrderId = NextOrderId;
            parentOrder.OrderType = "STP LMT";
            parentOrder.LmtPrice = GetDecimalRounding(tradeAlert, tradeAlert.Price);
            var minusPctg = Math.Round((parentOrder.LmtPrice * 0.002), 2, MidpointRounding.AwayFromZero);
            parentOrder.AuxPrice = Math.Round((parentOrder.LmtPrice - minusPctg), 2, MidpointRounding.AwayFromZero);
            parentOrder.Action = Model.Constants.BUY;
            parentOrder.TotalQuantity = Math.Abs(Convert.ToInt32(tradeAlert.TotalQuantity));
            parentOrder.Transmit = false; // set to false so it desn't get transmitted by itself
            parentOrder.Tif = "GTC"; // Time in Force --> Good Till Cancelled
            //parentOrder.OutsideRth = true;

            // Stop Loss Order Details
            stopLossOrder.OrderId = NextOrderId;
            stopLossOrder.Action = Model.Constants.SELL;
            stopLossOrder.TotalQuantity = Math.Abs(Convert.ToInt32(tradeAlert.TotalQuantity));
            stopLossOrder.OrderType = "TRAIL";
            stopLossOrder.LmtPrice = parentOrder.LmtPrice;
            var trailValue = _stopLossManager.CalculateEntryStopLossPercentage(tradeAlert, PositionType.Long);// Model.Constants.GetInitialTrailPctgValue(tradeAlert);
            stopLossOrder.TrailingPercent = Math.Round(trailValue, 2, MidpointRounding.ToZero);
            stopLossOrder.ParentId = parentOrder.OrderId;
            stopLossOrder.Transmit = true; // set this to True so it activates the parent order
            stopLossOrder.Tif = "GTC"; // Time in Force --> Good Till Cancelled
            //stopLossOrder.OutsideRth = true;

            //orderInfo. = true;
            PlaceIbkrOrder(parentOrder.OrderId, contract, parentOrder);
            PlaceIbkrOrder(stopLossOrder.OrderId, contract, stopLossOrder, false, true);

            LogPlacedTrailOrderCompleteDetail(contract, parentOrder, stopLossOrder, "PlaceLongEntryAndTrailStopOrder");
            return 0;
        }

        public void LogPlacedTrailOrderCompleteDetail(Contract contract, Order parentOrder, Order stopLossOrder, string funcname)
        {
            var profCfg = TradedSymbolConfig.GetSymbolProfile(contract.Symbol);
            double takeProfitPctg = profCfg.MaxRecTakeProfitPctg;
            double takeProfitPrice = 0.0;

            if (parentOrder.Action == Model.Constants.SELL)
                takeProfitPrice = parentOrder.LmtPrice * (1 - (takeProfitPctg / 100.0));
            else
                takeProfitPrice = parentOrder.LmtPrice * (1 + (takeProfitPctg / 100.0));


            logger.Info($"================= Complete {funcname} for: {contract.Symbol}, \nparentOrderId: {parentOrder.OrderId}, parentOrderType: {parentOrder.OrderType}" +
                $", parentOrderLmtPrice: {parentOrder.LmtPrice}, parentOrderAuxPrice: {parentOrder.AuxPrice}, parentOrderAction: {parentOrder.Action}, " +
                $" parentOrderTotalQty: {parentOrder.TotalQuantity}, parentOrderTif: {parentOrder.Tif}\n stopLossOrderId: {stopLossOrder.OrderId}, " +
                $" stopLossOrderAction: {stopLossOrder.Action}, stopLossOrderTotalQty: {stopLossOrder.TotalQuantity}, stopLossOrderType: {stopLossOrder.OrderType}, " +
                $" stopLossOrderTrailingPercent: {stopLossOrder.TrailingPercent}, stopLossOrderParentId: {stopLossOrder.ParentId}, stopLossOrderTif: {stopLossOrder.Tif} " +
                $"takeProfitPctg: {takeProfitPctg}, takeProfitPrice: {takeProfitPrice}, ");
        }

        /// <summary>
        /// Rounds Decimal for Stocks to 2 decimal places, returns forex prices as is
        /// </summary>
        /// <param name="tradeAlert"></param>
        /// <param name="price"></param>
        /// <returns></returns>
        internal double GetDecimalRounding(TradeAlert tradeAlert, double price)
        {
            if (tradeAlert.SecType == Model.Constants.STK)
                return Math.Round(price, 2, MidpointRounding.ToZero);
            else
                return price;
        }

        public int PlaceShortEntryAndTrailStopOrder(TradeAlert tradeAlert)
        {
            logger.Info($"================= Start PlaceShortEntryAndTrailStopOrder for {tradeAlert.Ticker} =================");

            Order parentOrder = new Order();
            Order stopLossOrder = new Order();
            Contract contract = new Contract();

            contract.Symbol = tradeAlert.Ticker.ToUpper(); // "EUR"
            contract.SecType = tradeAlert.SecType.ToUpper(); // "CASH";
            contract.Exchange = tradeAlert.Exchange.ToUpper(); // "IDEALPRO";
            contract.Currency = tradeAlert.Currency.ToUpper(); // "USD";

            // EntryOrder Order Details
            //NextOrderId++;
            parentOrder.OrderId = NextOrderId;
            parentOrder.OrderType = "STP LMT";
            parentOrder.LmtPrice = GetDecimalRounding(tradeAlert, tradeAlert.Price);// Math.Round(_tradeAlert.Price, 2, MidpointRounding.AwayFromZero);
            var plusPctg = Math.Round((parentOrder.LmtPrice * 0.002), 2, MidpointRounding.AwayFromZero);
            parentOrder.AuxPrice = parentOrder.LmtPrice + plusPctg;
            parentOrder.Action = "SELL";
            parentOrder.TotalQuantity = Math.Abs(Convert.ToInt32(tradeAlert.TotalQuantity));
            parentOrder.Transmit = false; // set to false so it desn't get transmitted by itself
            parentOrder.Tif = "GTC"; // Time in Force --> Good Till Cancelled

            // Stop Loss Order Details
            stopLossOrder.OrderId = NextOrderId;
            stopLossOrder.Action = "BUY";
            stopLossOrder.LmtPrice = parentOrder.LmtPrice;
            stopLossOrder.TotalQuantity = Math.Abs(Convert.ToInt32(tradeAlert.TotalQuantity));
            stopLossOrder.OrderType = "TRAIL";
            var trailValue = _stopLossManager.CalculateEntryStopLossPercentage(tradeAlert, PositionType.Short);//Model.Constants.GetInitialTrailPctgValue(tradeAlert);
            stopLossOrder.TrailingPercent = Math.Round(trailValue, 2, MidpointRounding.AwayFromZero);
            stopLossOrder.ParentId = parentOrder.OrderId;
            stopLossOrder.Transmit = true; // set this to True so it activates the parent order
            stopLossOrder.Tif = "GTC"; // Time in Force --> Good Till Cancelled

            //orderInfo. = true;
            PlaceIbkrOrder(parentOrder.OrderId, contract, parentOrder);
            PlaceIbkrOrder(stopLossOrder.OrderId, contract, stopLossOrder, false, true);

            LogPlacedTrailOrderCompleteDetail(contract, parentOrder, stopLossOrder, "PlaceShortEntryAndTrailStopOrder");

            return 0;
        }

        public void ReplaceExitOrderWithTrailOrder(OrderDetail oldOrder, double currentPrice)
        {
            logger.Info($"Start Replace ExitOrder Trail Order With Market Order for  \n{oldOrder.Ticker}");

            Contract contract = new Contract();
            contract.Symbol = oldOrder.Ticker.ToUpper(); // "EUR"
            contract.SecType = oldOrder.SecType.ToUpper(); // "CASH";
            contract.Exchange = oldOrder.Exchange.ToUpper(); // "IDEALPRO";
            contract.Currency = oldOrder.Currency.ToUpper(); // "USD";

            Order orderInfo = new Order();
            orderInfo.OrderId = oldOrder.OrderId;
            orderInfo.Action = oldOrder.Action;
            orderInfo.TotalQuantity = Math.Abs(Convert.ToInt32(oldOrder.TotalQty)); // 500
            orderInfo.Tif = "GTC"; //adeAlert.Tif -- "GTC" OR "DAY";
            orderInfo.Transmit = true;
            orderInfo.OrderType = oldOrder.ReplacementOrderType; // "TRAIL";
            orderInfo.TrailingPercent = oldOrder.TrailPercentage;

            PlaceIbkrOrder(orderInfo.OrderId, contract, orderInfo);

            logger.Info($"Complete Replace ExitOrder Trail Order With MarketOrder \n{oldOrder}");
        }

        public void ReplaceExitOrderWithMarketOrder(OrderDetail oldOrder, double currentPrice)
        {
            logger.Info($"Start Replace ExitOrder Trail Order With Market Order for  \n{oldOrder.Ticker}");

            Contract contract = new Contract();
            contract.Symbol = oldOrder.Ticker.ToUpper(); // "EUR"
            contract.SecType = oldOrder.SecType.ToUpper(); // "CASH";
            contract.Exchange = oldOrder.Exchange.ToUpper(); // "IDEALPRO";
            contract.Currency = oldOrder.Currency.ToUpper(); // "USD";

            Order orderInfo = new Order();
            orderInfo.OrderId = oldOrder.OrderId;
            orderInfo.Action = oldOrder.Action;
            orderInfo.TotalQuantity = Math.Abs(Convert.ToInt32(oldOrder.TotalQty)); // 500
            orderInfo.Tif = "GTC"; //adeAlert.Tif -- "GTC" OR "DAY";
            orderInfo.Transmit = true;

            if (MarketClock.IsOutSideTradingHours())
            {
                logger.Warn($"Cant Place Market Orders outside trading hours, TimeNow: {TimeHelper.EstNow}.. Placing ExitOrder Limit Order for {oldOrder.Ticker}");
                orderInfo.OrderType = Model.Constants.LimitOrderType;
                orderInfo.LmtPrice = currentPrice;
            }
            else
            {
                orderInfo.OrderType = Model.Constants.MarketOrderType;
            }

            PlaceIbkrOrder(orderInfo.OrderId, contract, orderInfo);

            logger.Info($"Complete Replace ExitOrder Trail Order With MarketOrder \n{oldOrder}");

        }

        public void ReplaceExitTrailOrderWithLimitOrder(OrderDetail oldOrder, double currentPrice)
        {
            logger.Info($"Start Replace ExitOrder Order With Limit Order for  \n{oldOrder.Ticker}");

            Contract contract = new Contract();
            contract.Symbol = oldOrder.Ticker.ToUpper(); // "EUR"
            contract.SecType = oldOrder.SecType.ToUpper(); // "CASH";
            contract.Exchange = oldOrder.Exchange.ToUpper(); // "IDEALPRO";
            contract.Currency = oldOrder.Currency.ToUpper(); // "USD";

            Order orderInfo = new Order();
            orderInfo.OrderId = oldOrder.OrderId;
            orderInfo.Action = oldOrder.Action;
            orderInfo.TotalQuantity = Math.Abs(Convert.ToInt32(oldOrder.TotalQty)); // 500
            orderInfo.Tif = "GTC"; //adeAlert.Tif -- "GTC" OR "DAY";
            orderInfo.Transmit = true;
            orderInfo.OrderType = Model.Constants.LimitOrderType;
            orderInfo.LmtPrice = currentPrice;

            PlaceIbkrOrder(orderInfo.OrderId, contract, orderInfo);

            logger.Info($"Complete Replace ExitOrder Trail Order With MarketOrder \n{oldOrder}");

        }



        /// <summary>
        /// Called from ExitOrderPlacementManager.
        /// SubmitExitOrder ExitOrder Order for Take Profit or Stop Loss
        /// </summary>
        /// <param name="symbol"></param>
        /// <param name="orderDetail"></param>
        /// <exception cref="NotImplementedException"></exception>
        internal void PlaceExitOrder(string symbol, OrderDetail orderDetail)
        {
            if (orderDetail.OrderType == Model.Constants.TrailStopOrderType)
                PlaceTrailStopExitOrder(orderDetail);
            else if (orderDetail.OrderType == Model.Constants.MarketOrderType)
                PlaceMarketExitOrder(orderDetail);
            else if (orderDetail.OrderType == Model.Constants.LimitOrderType)
                PlaceLimitExitOrder(orderDetail);
            else
                throw new Exception($"Unknown Order type !!!");
        }

        /// <summary>
        /// Place ExitOrder Market Order for Taking Profit or Stopping Loss for open position
        /// </summary>
        /// <param name="orderDetail"></param>
        /// <returns></returns>
        public int PlaceMarketExitOrder(OrderDetail orderDetail)
        {
            logger.Info($"Start Place Market ExitOrder Order for  \n{orderDetail}");

            if (MarketClock.IsOutSideTradingHours())
            {
                logger.Warn($"Cant Place Market Orders outside trading hours, TimeNow: {TimeHelper.EstNow}.. Placing Limit Order for {orderDetail.Ticker}");
                orderDetail.LmtPrice = orderDetail.Price;
                return PlaceLimitExitOrder(orderDetail);
            }

            Contract contract = new Contract();
            contract.Symbol = orderDetail.Ticker.ToUpper(); // "EUR"
            contract.SecType = orderDetail.SecType.ToUpper(); // "CASH";
            contract.Exchange = orderDetail.Exchange.ToUpper(); // "IDEALPRO";
            contract.Currency = orderDetail.Currency.ToUpper(); // "USD";

            Order orderInfo = new Order();
            //NextOrderId++;
            orderInfo.OrderId = NextOrderId;
            orderInfo.OrderType = Model.Constants.MarketOrderType;
            orderInfo.Action = orderDetail.Action;
            orderInfo.TotalQuantity = Math.Abs(Convert.ToInt32(orderDetail.TotalQty)); // 500
            orderInfo.Tif = "GTC"; //adeAlert.Tif -- "GTC" OR "DAY";
            orderInfo.Transmit = true;

            PlaceIbkrOrder(orderInfo.OrderId, contract, orderInfo);

            logger.Info($"Complete Place Market Sell Order for \n{orderDetail}");

            return orderInfo.OrderId;
        }


        /// <summary>
        /// Place ExitOrder Limit Order for Taking Profit or Stopping Loss open position
        /// </summary>
        /// <param name="orderDetail"></param>
        /// <returns></returns>
        public int PlaceLimitExitOrder(OrderDetail orderDetail)
        {
            // Place ExitOrder Limit Order for Taking Profit or Stopping Loss open position
            logger.Info($"Start PlaceLimitExitOrder for {orderDetail.Ticker}");

            Contract contract = new Contract();
            contract.Symbol = orderDetail.Ticker.ToUpper();
            contract.SecType = orderDetail.SecType.ToUpper();
            contract.Exchange = orderDetail.Exchange.ToUpper();
            contract.Currency = orderDetail.Currency.ToUpper();

            Order orderInfo = new Order();
            //NextOrderId++;
            orderInfo.OrderId = NextOrderId;
            orderInfo.OrderType = Model.Constants.LimitOrderType; // "LMT";
            orderInfo.Action = orderDetail.Action;
            orderInfo.TotalQuantity = Math.Abs(Convert.ToInt32(orderDetail.TotalQty));
            orderInfo.LmtPrice = orderDetail.Price;
            orderInfo.Transmit = true;
            //orderInfo.OutsideRth = true;
            orderInfo.Tif = "GTC"; //_tradeAlert.Tif -- "GTC" OR "DAY";
            //orderInfo.AllOrNone = true;
            PlaceIbkrOrder(orderInfo.OrderId, contract, orderInfo);

            LogPlaceOrderCompleteDetails(contract, orderInfo, "PlaceLimitExitOrder");

            return orderInfo.OrderId;
        }



        /// <summary>
        /// Place ExitOrder Trail Stop Order for Taking Profit or Stopping Loss open position
        /// </summary>
        /// <param name="orderDetail"></param>
        /// <returns></returns>
        public int PlaceTrailStopExitOrder(OrderDetail orderDetail)
        {
            // Place ExitOrder Trail Stop Order for Taking Profit or Stopping Loss open position

            if (MarketClock.IsOutSideTradingHours())
            {
                logger.Warn($"Cant Place TrailStoP Orders outside trading hours, TimeNow: {TimeHelper.EstNow}.. Placing Limit Order for {orderDetail.Ticker}");
                orderDetail.LmtPrice = orderDetail.Price;
                return PlaceLimitExitOrder(orderDetail);
            }

            Order orderInfo = new Order();
            Contract contract = new Contract();
            try
            {
                logger.Info($"Start PlaceTrailStopExitOrder for {orderDetail.Ticker}");

                contract.Symbol = orderDetail.Ticker.ToUpper(); // "QUBT"
                contract.SecType = orderDetail.SecType.ToUpper(); // "STK";
                contract.Exchange = orderDetail.Exchange.ToUpper(); // "SMART";
                contract.Currency = orderDetail.Currency.ToUpper(); // "USD";


                //NextOrderId++;
                orderInfo.OrderId = NextOrderId;
                orderInfo.OrderType = Model.Constants.TrailStopOrderType; // "TRAIL";
                orderInfo.Action = orderDetail.Action;
                orderInfo.TotalQuantity = Math.Abs(Convert.ToInt32(orderDetail.TotalQty)); // 500
                //orderInfo.TrailStopPrice = 0;

                orderInfo.TrailingPercent = Math.Round(orderDetail.TrailPercentage);

                orderInfo.Tif = "GTC"; // Time in Force --> Good Till Cancelled
                orderInfo.Transmit = true;

                //orderInfo. = true;
                PlaceIbkrOrder(orderInfo.OrderId, contract, orderInfo);

                LogPlaceOrderCompleteDetails(contract, orderInfo, "PlaceTrailStopExitOrder");

                return orderInfo.OrderId;
            }
            catch (Exception ex)
            {
                logger.Error(ex);
                logger.Error($"Place Trail Stop ExitOrder Order Error, Ticker: {orderDetail.Ticker} -- Action: {orderDetail.Action.ToUpper()}, _tradeAlert Price: {orderDetail.Price}, Stop Price: {orderInfo.TrailStopPrice}");
                return -1;
            }

        }

        internal int ConvertBracketTrailToStopLimitOrder(OrderDetail existingParentOrder, OrderDetail existingChildOrder, TradeAlert tradeAlert)
        {
            logger.Info($"Start ConvertBracketTrailToStopLimitOrder for {existingParentOrder.Ticker}");

            Order parentOrder = new Order();
            Order stopLossOrder = new Order();
            Contract contract = new Contract();

            contract.Symbol = existingParentOrder.Ticker.ToUpper(); // "EUR"
            contract.SecType = existingParentOrder.SecType.ToUpper(); // "CASH";
            contract.Exchange = existingParentOrder.Exchange.ToUpper(); // "IDEALPRO";
            contract.Currency = existingParentOrder.Currency.ToUpper(); // "USD";

            // EntryOrder Order Details
            //NextOrderId++;
            parentOrder.OrderId = NextOrderId;
            parentOrder.OrderType = Model.Constants.StopLimitOrderType;
            parentOrder.LmtPrice = existingParentOrder.LmtPrice;
            parentOrder.AuxPrice = existingParentOrder.AuxPrice;
            parentOrder.Action = existingParentOrder.Action;
            parentOrder.TotalQuantity = Convert.ToInt32(existingParentOrder.TotalQty);
            parentOrder.Transmit = false; // set to false so it desn't get transmitted by itself
            parentOrder.Tif = Model.Constants.GTC; // Time in Force --> Good Till Cancelled

            // Stop Loss Order Details
            stopLossOrder.OrderId = NextOrderId;
            stopLossOrder.Action = existingChildOrder.Action;
            stopLossOrder.TotalQuantity = parentOrder.TotalQuantity;
            stopLossOrder.OrderType = Constants.StopLimitOrderType;

            //.05% offset betweent Stop Price and Limit price
            double limitOffset = existingParentOrder.AuxPrice * Model.Constants.StopLimitOffset;
            var (stopLossTriggerPrice, stopLossLimitPrice) = CalculateStopLimitPrices(stopLossOrder.Action, existingChildOrder.TrailPercentage, existingParentOrder.AuxPrice, limitOffset);
            stopLossOrder.LmtPrice = stopLossLimitPrice;
            stopLossOrder.AuxPrice = stopLossTriggerPrice;
            stopLossOrder.ParentId = parentOrder.OrderId;
            stopLossOrder.Transmit = true; // set this to True so it activates the parent order
            stopLossOrder.Tif = Model.Constants.GTC; // Time in Force --> Good Till Cancelled

            //orderInfo. = true;
            PlaceIbkrOrder(parentOrder.OrderId, contract, parentOrder);
            PlaceIbkrOrder(stopLossOrder.OrderId, contract, stopLossOrder, false, true);

            logger.Info($"Complete ConvertBracketTrailToStopLimitOrder for {existingParentOrder.Ticker}\n parentOrder.LmtPrice: {parentOrder.LmtPrice}, " +
                $"parentOrder.AuxPrice: {parentOrder.AuxPrice}, ChildLimitPrice: {stopLossOrder.LmtPrice}, Child AuxPrice: {stopLossOrder.AuxPrice}");

            return 0;
        }

        public static (double stopTriggerPrice, double limitPrice) CalculateStopLimitPrices(string action, double trailPercentage, double highestOrLowestPrice, double limitOffset)
        {
            double stopTriggerPrice, limitPrice;

            if (action == "SELL")
            {
                stopTriggerPrice = highestOrLowestPrice * (1 - (trailPercentage / 100));
                limitPrice = stopTriggerPrice - limitOffset;  // Ensures execution
            }
            else if (action == "BUY")
            {
                stopTriggerPrice = highestOrLowestPrice * (1 + (trailPercentage / 100));
                limitPrice = stopTriggerPrice + limitOffset;
            }
            else
            {
                throw new ArgumentException("Invalid action type. Must be 'BUY' or 'SELL'.");
            }

            return (stopTriggerPrice, limitPrice);
        }

        public int ModifyLimitOrder(OrderDetail openOrder, double newprice)
        {
            logger.Info($"Start Modify Buy Limit Order - Old Details: {openOrder.Ticker}, LmtPrice: {openOrder.LmtPrice}, AuxPrice: {openOrder.AuxPrice}, " +
                $" TrailStopPrice: {openOrder.TrailStopPrice}, TradeEntryStopLossTrailPctg: {openOrder.TrailStopPrice}, Quantity: {openOrder.TotalQty} ");

            Contract contract = new Contract();
            contract.Symbol = openOrder.Ticker.ToUpper();
            contract.SecType = openOrder.SecType.ToUpper();
            contract.Exchange = openOrder.Exchange.ToUpper();
            contract.Currency = openOrder.Currency.ToUpper();
            Order orderInfo = new Order();
            orderInfo.OrderId = openOrder.OrderId;

            orderInfo.OrderType = openOrder.OrderType;
            orderInfo.Action = openOrder.Action;
            orderInfo.TotalQuantity = openOrder.TotalQty;
            orderInfo.LmtPrice = newprice;
            orderInfo.Tif = "GTC"; //_tradeAlert.Tif -- "GTC" OR "DAY";
            orderInfo.Transmit = true;

            PlaceIbkrOrder(orderInfo.OrderId, contract, orderInfo);

            logger.Info($"Complete Modify Order - New Details: {openOrder.Ticker}, LmtPrice: {newprice}, AuxPrice: {orderInfo.AuxPrice}, " +
                $" TrailStopPrice: {orderInfo.TrailStopPrice}, TradeEntryStopLossTrailPctg: {orderInfo.TrailingPercent}, Quantity: {orderInfo.TotalQuantity} ");

            return orderInfo.OrderId;
        }

        /// <summary>
        /// Modify Existing ExitOrder Order from 5% Trail to 0.2% trail if profitable
        /// </summary>
        /// <param name="existingOrder"></param>
        public void ModifyInitialTrailOrderForProfit(OrderDetail existingOrder)
        {
            logger.Info($"Start Modify Initial Trail Order for Profit from 5% to 2% Trail Pctg," +
                $" Symbol: {existingOrder.Ticker}, Action: {existingOrder.Action}, QTY: {existingOrder.TotalQty}");

            bool enbleORTH = MarketClock.IsOutSideTradingHours() ? true : false;
            Order modifiedOrder = new Order
            {
                OrderId = existingOrder.OrderId,
                ParentId = existingOrder.ParentId,
                PermId = existingOrder.PermId,
                Action = existingOrder.Action,
                OrderType = existingOrder.OrderType,
                TotalQuantity = Math.Abs(existingOrder.TotalQty),
                TrailingPercent = Model.Constants.ModifyTrailPctForProfit,
                OutsideRth = enbleORTH,
                Tif = Model.Constants.GTC
            };

            Contract contract = new Contract();
            contract.Symbol = existingOrder.Ticker.ToUpper();
            contract.SecType = existingOrder.SecType.ToUpper();
            contract.Exchange = existingOrder.Exchange.ToUpper();
            contract.Currency = existingOrder.Currency.ToUpper();

            PlaceIbkrOrder(modifiedOrder.OrderId, contract, modifiedOrder);

            logger.Info($"Complete Modify Initial Trail Order for Profit from 5% to 2% Trail Pctg," +
                $" Symbol: {existingOrder.Ticker}, Action: {existingOrder.Action}, QTY: {existingOrder.TotalQty}");
        }

        // <summary>
        /// Modify Existing ExitOrder Order from 5% Trail to 0.2% trail if profitable
        /// </summary>
        /// <param name="existingOrder"></param>
        public void ModifyTrailOrderToLimitForProfit(OrderDetail existingOrder, TradeAlert tradeAlert)
        {
            logger.Info($"Start Modify Trail Order to Limit Order for Profit," +
                $" Symbol: {existingOrder.Ticker}, Action: {existingOrder.Action}, QTY: {existingOrder.TotalQty}");

            bool enbleORTH = MarketClock.IsOutSideTradingHours() ? true : false;
            Order modifiedOrder = new Order
            {
                OrderId = existingOrder.OrderId,
                ParentId = existingOrder.ParentId,
                PermId = existingOrder.PermId,
                Action = existingOrder.Action,
                OrderType = Model.Constants.LimitOrderType,
                TotalQuantity = Math.Abs(existingOrder.TotalQty),
                LmtPrice = tradeAlert.Price,
                OutsideRth = enbleORTH,
                Tif = Model.Constants.GTC
            };

            Contract contract = new Contract();
            contract.Symbol = existingOrder.Ticker.ToUpper();
            contract.SecType = existingOrder.SecType.ToUpper();
            contract.Exchange = existingOrder.Exchange.ToUpper();
            contract.Currency = existingOrder.Currency.ToUpper();

            PlaceIbkrOrder(modifiedOrder.OrderId, contract, modifiedOrder);

            logger.Info($"Complete Modify Trail Order to Limit Order for Profit," +
                $" Symbol: {existingOrder.Ticker}, Action: {existingOrder.Action}, QTY: {existingOrder.TotalQty}");
        }


    }
}
