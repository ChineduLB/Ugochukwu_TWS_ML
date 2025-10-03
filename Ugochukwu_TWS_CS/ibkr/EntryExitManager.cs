using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.Math;
using DocumentFormat.OpenXml.Presentation;
using IBApi;
using System.Diagnostics.SymbolStore;
using Ugochukwu_TWS_CS.Migrations;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using Ugochukwu_TWS_CS.TradeHandler.OrderManager;

namespace Ugochukwu_TWS_CS.ibkr
{
    
    public partial class IbkrService
    {
        /// <summary>
        /// Called from tickPrice
        /// Updates LastTradedPrice and Position PNL
        /// </summary>
        /// <param name="symbol"></param>
        /// <param name="price"></param>
        public void UpdatePositionPnlOnPriceTick(string symbol, double price)
        {
            Console.WriteLine($"Start handle UpdatePositionPnlOnPriceTick for {symbol}, new price: {price}");


            // Update Last Traded Price for symbol
            UpdateLastTradePrice(symbol, price);

            var now = TimeHelper.EstNow;
            var onTicktimers = _onTickSymbolTimers.GetOrAdd(symbol, _ => new SymbolTimers());
            var exitThrottle = TimeSpan.FromMilliseconds(Model.Constants.TickThrottlerTimeSpan);

            if ((now - onTicktimers.LastExitCheck) >= exitThrottle)
            {
                // Update Position PNL on Tick Every 400 millisecond
                onTicktimers.LastExitCheck = now;
                UpdatePositionPnl(symbol, price);
            }

            
        }

        /// <summary>
        /// Called from realtimeBar tick
        /// Handles only Open Positions with Unfiled Exit Orders / or /  Open Positions without Exit Orders
        /// </summary>
        /// <param name="symbol"></param>
        /// <param name="price"></param>
        public void ManageOpenPositionsOnBarTick(string symbol, long date, double open, double high, double low, double close, decimal volume, decimal WAP, int count)
        {
            var position = GetPosition(symbol);
            if (position == null || position.Quantity == 0)
                return;

            List<RealTimeBar> recentBars = GetRecentBars(symbol);
            if (recentBars == null || recentBars.Count < 5)
                return;

            logger.Info($"Start ManageOpenPositionsOnBarTick for {symbol}");
            
            // Create Alert from HLOCV
            TradeAlert alert = _createTradeAlertFromRealTimeBar(symbol, open, high, low, close, (double)volume, date, recentBars);

            // Enqueue Position management alert
            EnqueueOpenPositionManagerTick(alert);
        }

        /// <summary>
        /// create TradeAlert with HLOCV values from realtimebar tick and latest realtime bar 
        /// VWAP, RSI, RVOL, EMA etc. are based on timeframes and supplied by Previous Alerts in RecentBars
        /// </summary>
        /// <returns>TradeAlert</returns>
        private TradeAlert _createTradeAlertFromRealTimeBar(string symbol, double open, double high, double low, double close, double volume, long date, List<RealTimeBar> recentBars)
        {
            // ===========================================================================================================
            // Create a tradealert from HLOCV
            // VWAP, RSI, RVOL etc. are based on timeframes, we get that from previous Bars
            // ===========================================================================================================

            // Convert UTC to Eastern Time (handles DST automatically)
            var (timestr, estTime) = TimeHelper.ConvertRealTimeDateToTvFormat(date);

            
            TradeAlert tradeAlert = new TradeAlert();
            tradeAlert.Open = open;
            tradeAlert.Close = close;
            tradeAlert.Price = close;
            tradeAlert.Volume = volume;
            tradeAlert.High = high;
            tradeAlert.Low = low;
            tradeAlert.Ticker = symbol;
            tradeAlert.Symbol = symbol;
            tradeAlert.Time = timestr;
            tradeAlert.Timenow = timestr;

            // Historical calc timeframe based members from last bar
            var bar0 = recentBars[^1];

            tradeAlert.RSI = bar0.RSI;
            tradeAlert.RVOL = bar0.RVOL;
            tradeAlert.VWAP = bar0.VWAP;
            tradeAlert.LowerVWAP = bar0.LowerVwapBand;
            tradeAlert.UpperVWAP = bar0.UpperVwapBand;
            tradeAlert.EmaShort = bar0.EmaShort;
            tradeAlert.EmaMid = bar0.EmaMid;
            tradeAlert.ATR = bar0.ATR;
            tradeAlert.Bbo = bar0.Bbo;
            tradeAlert.ObiSnapshot = bar0.ObiSnapshot;
            tradeAlert.ObiSnapshotTimestamp = bar0?.ObiSnapshotTimestamp;

            // update Bar0 with latest 
            tradeAlert.Bar0 = new RealTimeBar()
            {
                Price = close,
                Open = open,
                Close = close,
                Volume = volume,
                High = high,
                Low = low,
                RSI = bar0.RSI,
                RVOL = bar0.RVOL,
                VWAP = bar0.VWAP,
                Time = estTime,
                LowerVwapBand = bar0.LowerVwapBand,
                UpperVwapBand = bar0.UpperVwapBand,
                EmaShort = bar0.EmaShort,
                EmaMid = bar0.EmaMid,
                ATR = bar0.ATR,
                Symbol = bar0.Symbol,
                Action = bar0.Action,
                Bbo = bar0.Bbo,
                ObiSnapshot = bar0.ObiSnapshot,
                ObiSnapshotTimestamp = bar0?.ObiSnapshotTimestamp
            };

            // Add Other Bars if present - might not be needed for this hotpath - just for completion
            if (recentBars.Count > 1) tradeAlert.Bar1 = recentBars[^2];
            if (recentBars.Count > 2) tradeAlert.Bar2 = recentBars[^3];
            if (recentBars.Count > 3) tradeAlert.Bar3 = recentBars[^4];
            if (recentBars.Count > 4) tradeAlert.Bar4 = recentBars[^5];

            // Round Values to 2 demimal places
            tradeAlert.RoundValues();
            return tradeAlert;
        }

        /// <summary>
        /// Called from ManageOpenPositionsOnBarTick
        /// Handles only Open Positions with Unfiled Orders or Open Positions without Exit Orders
        /// </summary>
        /// <param name="alert"></param>
        public void EnqueueOpenPositionManagerTick(TradeAlert alert)
        {
            string symbol = alert.Ticker;
            double price = alert.Price;

            var position = GetPosition(symbol);
            var openOrders = GetOpenOrdersBySymbol(symbol);

            if (position == null || position.Quantity == 0)
                return;


            //ExitOrder orders handling for Open Positions
            if (openOrders.Count <= 1) // ExitOrder orders are single trail or limit
            {
                logger.Info($"Enqueued WorkItem for ExitOrder Manager for {alert.Ticker}");
                EnqueueWorkItem(symbol, WorkType.ExitOrder, alert);
            }

            logger.Info($"Complete Queue ManageOpenPositionsOnBarTick for {symbol}");
        }

        /// <summary>
        /// Queue up Alerts from Trading View
        /// Called from IBKRTradesController.
        /// Checks Unfilled Entry Orders
        /// </summary>
        /// <param name="alert"></param>
        public void EnqueueUnfilledEntryOrderCheck(TradeAlert alert)
        {
            logger.Info($"Start Manage Open Orders or Positions for {alert.Ticker}");

            string symbol = alert.Ticker;
            double price = alert.Price;

            var position = GetPosition(symbol);
            var openOrders = GetOpenOrdersBySymbol(symbol);

            if (position == null && openOrders?.Count != 0) // Unfulled Orders
            {
                // Unfulled Entry Orders Handling
                var recentBars = GetRecentBars(symbol);
                if (recentBars != null && recentBars.Count >= 5)
                {
                    logger.Info($"Start Enqueue Unhandled Entry order for: {symbol}");
                    EnqueueWorkItem(symbol, WorkType.UnfilledEntryOrder, alert);
                    logger.Info($"Complete Enqueue Unhandled Entry order for: {symbol}");
                }
            }

        }

        /// <summary>
        /// Called from IBKR Controller for Queueing up new trade entry orders
        /// </summary>
        /// <param name="symbol"></param>
        /// <param name="tradeAlert"></param>
        public void EnqueueTradeEntryCheck(string symbol, TradeAlert tradeAlert)
        {
            logger.Info($"Start handle EnqueueTradeEntryCheck for {symbol}");

            EnqueueWorkItem(symbol, WorkType.EntryOrder, tradeAlert);

            logger.Info($"Complete handle EnqueueTradeEntryCheck for  {symbol}");
        }


        public void EnqueueWorkItem(string symbol, WorkType workType, TradeAlert? tradeAlert)
        {
            _workQueueManager.Enqueue(symbol, workType, tradeAlert);
        }
    }
}
