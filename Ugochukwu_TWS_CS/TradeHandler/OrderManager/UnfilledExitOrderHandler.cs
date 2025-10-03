using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.Drawing.Diagrams;
using DocumentFormat.OpenXml.Vml.Office;
using log4net;
using System;
using System.Net;
using System.Runtime.CompilerServices;
using Ugochukwu_TWS_CS.BackTest;
using Ugochukwu_TWS_CS.Controllers;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    /// <summary>
    /// Handles unfilled Take Profit Orders ONLY, cancels or replaces the others
    /// if currentPrice moved away, order been sitting for a while 
    /// or L2 imbalance flips.
    /// Replaces unfilled TP/SL trail or limit orders with Market orders 
    /// </summary>
    public class UnfilledExitOrderHandler
    {
        private static ILog logger = LogManager.GetLogger(typeof(UnfilledExitOrderHandler));
        private readonly ITrailAuditQueue _auditQueue;

        //public ExitOrderPlacementManager _replacementManager { get; set; }
        public IbkrService _ibkrService { get; set; }

        private readonly IServiceProvider _serviceProvider;
        public UnfilledExitOrderHandler(ITrailAuditQueue auditQueue, IbkrService ibkrService)
        {
            _auditQueue = auditQueue;
            _ibkrService = ibkrService;
        }

        /// <summary>
        /// Evaluate unfilled ExitOrder Orders, cancel or replace the others
        /// if currentPrice moved away, order has been sitting for a while 
        /// or L2 imbalance flips
        /// </summary>
        public void HandleUnfilledExitOrders(string symbol, double currentPrice, OrderDetail order, Position position, RealTimeBar latestBar)
        {
            logger.Info($"Start HandleUnfilledExitOrders: symbol: {symbol}, currentPrice: {currentPrice}, EntryPrice: {position.EntryPrice}, PositionType: {position.PositionType}, " +
                $"OrderType: {order.OrderType}, OrderId: {order.OrderId} LimitPrice: {order.LmtPrice}, TrailStopPrice: {order.TrailStopPrice}, " +
                $"TrailPercentage: {order.TrailPercentage}, AuxPrice: {order.AuxPrice}, TotalQty: {order.TotalQty}, Action: {order.Action}");

                var bbo = _ibkrService.GetBestBidOffer(symbol);
                _handleUnfilledExitOrders(symbol, currentPrice, order, position, bbo, latestBar);

            logger.Info($"Complete HandleUnfilledExitOrders: symbol: {symbol}, currentPrice: {currentPrice}, EntryPrice: {position.EntryPrice},  PositionType: {position.PositionType}, " +
                $"OrderType: {order.OrderType}, OrderId: {order.OrderId} LimitPrice: {order.LmtPrice}, TrailStopPrice: {order.TrailStopPrice}, " +
                $"TrailPercentage: {order.TrailPercentage}, AuxPrice: {order.AuxPrice}, TotalQty: {order.TotalQty}, Action: {order.Action}");
        }

        internal void _handleUnfilledExitOrders(string symbol, double currentPrice, OrderDetail order, Position position, BestBidOffer bbo, RealTimeBar latestBar)
        { 


            if (position == null || position.Symbol != order.Ticker || currentPrice == 0)
                return;

            var positionQty = position.Quantity;


            // ExitOrder orders have opposite side of current position
            bool isExitOrder = (order.Action == "SELL" && positionQty > 0) || (order.Action == "BUY" && positionQty < 0);

            if (!isExitOrder)
            {
                logger.Info($"No ExitOrder Order found for: {symbol}");
                return; 
            }

            // update Order
            order.IsExit = isExitOrder;

            TimeSpan timeOpen = TimeHelper.EstNow - order.SubmitTime; // you must track this yourself

            switch (order.OrderType)
            {
                case Model.Constants.LimitOrderType: //"LMT":
                    if (ShouldModifyLimitOrder(order, currentPrice, timeOpen, bbo, position, latestBar))
                        ModifyLimitOrder(order, currentPrice);
                    break;
                case Model.Constants.TrailStopOrderType: // "TRAIL":
                    if (ShouldModifyTrailOrder(order, currentPrice, timeOpen, position, latestBar))
                        ModifyTrailOrder(order, currentPrice);
                    break;
            }

        }

        private void ModifyTrailOrder(OrderDetail order, double currentPrice)
        {
            order.IsExit = true;
            if (MarketClock.IsOutSideTradingHours())
            {
                order.Price = currentPrice;
                order.OrderType = Model.Constants.LimitOrderType;
                _ibkrService.ReplaceExitTrailOrderWithLimitOrder(order, currentPrice);
            }
            else
            {
                if (order.ReplacementOrderType == Model.Constants.MarketOrderType)
                {
                    _ibkrService.ReplaceExitOrderWithMarketOrder(order, currentPrice);
                }
                else if (order.ReplacementOrderType == Model.Constants.TrailStopOrderType)
                {
                    _ibkrService.ReplaceExitOrderWithTrailOrder(order, currentPrice);
                }
                else if (order.ReplacementOrderType == Model.Constants.LimitOrderType)
                {
                    order.Price = currentPrice;
                    order.OrderType = Model.Constants.LimitOrderType;
                    _ibkrService.PlaceExitOrder(order.Ticker, order);
                }
            }
        }

        private void ModifyLimitOrder(OrderDetail order, double currentPrice)
        {
            order.IsExit = true;
            _ibkrService.ReplaceExitOrderWithMarketOrder(order, currentPrice);
        }

        private bool ShouldModifyLimitOrder(OrderDetail order, double currentPrice, TimeSpan timeOpen, BestBidOffer? bestBidOffer, Position position, RealTimeBar latestBar)
        {
            string symbol = position.Symbol;
            double entryPrice = position.EntryPrice;

            // The isSell parameter represents the nature of the current position held
            // not the action you are going to take.
            bool isSell = position.IsShort;

            logger.Info($"start ShouldModifyLimitOrder. currentPrice: {currentPrice}, Symbol: {symbol}, entryPrice: {entryPrice}, Quantity: {position.Quantity}");

            var stopLossTrigger = _ibkrService._stopLossManager.EvaluateStopLoss(symbol, entryPrice, currentPrice, isSell);
            var takeProfit = _ibkrService._stopLossManager.GetStaticTakeProfitPriceIfProfitable(symbol, entryPrice, currentPrice, isSell);
            bool l2flip = DetectL2ImbalanceAgainstExit(bestBidOffer, isSell, order.Ticker);
            var tpVal = takeProfit.HasValue ? takeProfit.Value : 0;
            var slValue = stopLossTrigger.HasValue ? stopLossTrigger.Value : 0;

            bool shouldModify = takeProfit.HasValue || stopLossTrigger.HasValue || l2flip;

            logger.Info($"ShouldModifyLimitOrder = {shouldModify}, Action: {order.Action}, TakeProfitValue: {tpVal}" +
                        $"OrderPrice: {order.LmtPrice}, MarketPrice: {currentPrice}, StopLossValue: {slValue}" +
                        $"StopLossCondition: {stopLossTrigger.HasValue}, takeProfit: {takeProfit.HasValue}, L2Flip: {l2flip}, " +
                        $"OrderDetails: \n{order}");

            return shouldModify;

        }

        private bool IsSignificantChange(double oldPrice, double newPrice, double thresholdPercent=0.3)
        {
            double diff = Math.Abs(newPrice - oldPrice);
            double threshold = oldPrice * (thresholdPercent / 100.0);
            return diff >= threshold;
        }

        /// <summary>
        /// Tighten an existing Trail Stop order if price moves in our favor
        /// </summary>
        private bool ShouldModifyTrailOrder(OrderDetail order, double currentPrice, TimeSpan timeOpen, Position position, RealTimeBar latestBar)
        {
            logger.Info($"Start ShouldModifyTrailOrder for {position.Symbol}, EntryPrice: {position.EntryPrice},  NewPrice: {currentPrice}, PositionQty: {order.TotalQty}, " +
                $"IsProfitable: {position.IsProfitable}, UnRealizedPnl: {position.UnrealizedPnL}, PositionType: {position.PositionType}, " +
                $"position.TakeProfitPrice: {position.TakeProfitPrice}, OrderTrailPctg: {order.TrailPercentage}, IsTrending: {position.IsTrending}, " +
                $"order.ReplacementOrderType: {order.ReplacementOrderType}, ATR: {latestBar.ATR}, RVOL: {latestBar.RVOL}, RSI: {latestBar.RSI}, " +
                $"EmaShort: {latestBar.EmaShort}, EmaMid: {latestBar.EmaMid}, VWAP: {latestBar.VWAP}, UpperVwap: {latestBar.UpperVwapBand}, " +
                $"LowerVwap: {latestBar.LowerVwapBand},  Close: {latestBar.Close}, High: {latestBar.High}, Open: {latestBar.Open}, " +
                $"Low: {latestBar.Low}, OrderDetails\n: {order.ToString()},");

            double entryPrice = position.EntryPrice;
            string action = position.IsShort ? Model.Constants.BUY : Model.Constants.SELL;
            bool isSell = position.IsShort;
            double prevTrailPctg = order.TrailPercentage;


            string symbol = position.Symbol;
            bool modifyExisting = false;
            
            // ✅ When a trailing stop order is already active for an open position and the price continues to move in your favor, you want to
            // 🧠 Dynamically tighten the trailing percentage,
            // 🔐 Still protect a portion of open profits,
            var tightenPctg = _ibkrService._stopLossManager.TryTightenTrailingStop(order, entryPrice, currentPrice, position, latestBar);
            if (tightenPctg.HasValue && tightenPctg.Value != prevTrailPctg)
            {
                order.ReplacementOrderType = Model.Constants.TrailStopOrderType;
                order.TrailPercentage = tightenPctg.Value;
                modifyExisting = true;

                // ✅ mark that this symbol's trail was tightened (used later when exit fills flatten)
                _ibkrService.MarkTrailTightened(position.Symbol);

                // Async Write Trail Tighten Details to DB
                WriteTrailTightenDetailToDB(order, currentPrice, timeOpen, position, latestBar, prevTrailPctg, tightenPctg.Value);
            }

            logger.Info($"Complete ShouldModifyTrailOrder for {position.Symbol}. modifyExisting: {modifyExisting}, CurrentPrice: {currentPrice}, " +
                $"EntryPrice: {entryPrice}, IsProfitable: {position.IsProfitable}, UnRealizedPnl: {position.UnrealizedPnL}, " +
                $"PositionType: {position.PositionType}, order.ReplacementOrderType: {order.ReplacementOrderType}, " +
                $"PrevTrailPctg: {prevTrailPctg}, NewTrailPctg: {tightenPctg?.ToString("F2") ?? "null"}, " +
                $"ATR: {latestBar.ATR}, RVOL: {latestBar.RVOL}, RSI: {latestBar.RSI}, EmaShort: {latestBar.EmaShort}," +
                $"EmaMid: {latestBar.EmaMid}, VWAP: {latestBar.VWAP}, UpperVwap: {latestBar.UpperVwapBand}, LowerVwap: {latestBar.LowerVwapBand}, " +
                $"Close: {latestBar.Close}, High: {latestBar.High}, Open: {latestBar.Open}, Low: {latestBar.Low}, " +
                $"Order Details: \n{order}");

            return modifyExisting;
        }

        /// <summary>
        /// // Write Trail Tighten Details to DB
        /// </summary>
        private void WriteTrailTightenDetailToDB(OrderDetail order, double currentPrice, TimeSpan timeOpen, Position position, RealTimeBar latestBar, double prevTrailPctg, double tightenPctg)
        {
            try
            {
                // Write Trail Tighten Details to DB
                var row = new TrailOrderAdjustment
                {
                    Symbol = position.Symbol,
                    TimestampUtc = latestBar.Time,
                    TimestampEst = TimeHelper.EstNow,
                    PrevTrailPctg = prevTrailPctg,
                    NewTrailPctg = tightenPctg,
                    PositionQty = (double)position.Quantity,
                    IsProfitable = position.IsProfitable,
                    UnrealizedPnL = position.UnrealizedPnL,
                    PositionType = position.PositionType,
                    EntryPrice = position.EntryPrice,
                    CurrentPrice = currentPrice,
                    TakeProfitPrice = position.TakeProfitPrice,
                    TimeOpen = timeOpen,
                    ATR = latestBar.ATR,
                    RVOL = latestBar.RVOL,
                    RSI = latestBar.RSI,
                    EmaShort = latestBar.EmaShort,
                    EmaMid = latestBar.EmaMid,
                    VWAP = latestBar.VWAP,
                    UpperVwap = latestBar.UpperVwapBand,
                    LowerVwap = latestBar.LowerVwapBand,
                    Open = latestBar.Open,
                    High = latestBar.High,
                    Low = latestBar.Low,
                    Close = latestBar.Close,
                    ReplacementOrderType = order.ReplacementOrderType ?? string.Empty,
                    Notes = "Auto-tighten via TryTightenTrailingStop()"
                };

                if (!_auditQueue.TryEnqueue(row))
                {
                    logger.Warn($"Audit queue full; dropping TrailOrderAdjustment for {position.Symbol}.");
                    // Optional best-effort fallback:
                    _ = _auditQueue.EnqueueAsync(row);
                }
            }
            catch (Exception ex)
            {
                logger.Error($"WriteTrailTightenDetailToDB Error: \n{ex}");
            }
        }

        private bool DetectL2ImbalanceAgainstExit(BestBidOffer? bestBidOffer, bool isLongExit, string symbol)
        {
            if (bestBidOffer == null)
            {
                logger.Warn($"bestBidOffer data is null for {symbol}");
                return false;
            }

            // Placeholder logic
            var bidSize = (double)bestBidOffer.BestBidSize;
            var askSize = (double)bestBidOffer.BestAskSize;

            if (isLongExit && askSize > bidSize * 1.5) return true;     // stacked asks
            if (!isLongExit && bidSize > askSize * 1.5) return true;    // stacked bids

            return false;
        }
    }
}
