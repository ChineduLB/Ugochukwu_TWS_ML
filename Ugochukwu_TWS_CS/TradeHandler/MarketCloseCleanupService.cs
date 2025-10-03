using log4net;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;

namespace Ugochukwu_TWS_CS.TradeHandler
{
    public class MarketCloseCleanupService : BackgroundService
    {
        private readonly ILog _logger;
        //public _tradeAlert _tradeAlert { get; }
        public OrderStore _ordersMgr { get; }
        public PositionStore _positionsMgr { get; }
        public IbkrService _IbkrService { get; }

        public MarketCloseCleanupService(OrderStore openOrders, PositionStore openPositions, IbkrService ibkrService, ILog log)
        {
            _logger = log;
            _ordersMgr = openOrders;
            _positionsMgr = openPositions;
            _IbkrService = ibkrService;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {

            // Run once at startup
            if (!MarketClock.IsBetweenSevenAmAndFourPmEst())
                await ExecuteAfterHoursTasks(stoppingToken);

            // Check and Run every 5mins
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
                if(!MarketClock.IsBetweenSevenAmAndFourPmEst())
                    await ExecuteAfterHoursTasks(stoppingToken);
            }
        }

        private async Task ExecuteAfterHoursTasks(CancellationToken stoppingToken)
        {

            try
            {
                _logger.Info("Start Market Close Cleanup Service");

                // Remove all new Orders with no existing position
                CancelOrdersAfterMarketCloseIfNoPosition();

                // Convert Trail orders to Stop Limit Orders
                foreach (var kvp in _ordersMgr.GetAllOpenOrders())
                    if(kvp.Value.OrderType != Model.Constants.LimitOrderType)
                        ConvertTrailingToStopLimit(kvp.Value);

                await Task.CompletedTask; // placeholder for future async work
            }
            catch (Exception ex)
            {
                _logger.Error($"Error in AfterHoursSchedulerService.\n{ex}");
            }
        }

        public void CancelOrdersAfterMarketCloseIfNoPosition()
        {
            _logger.Info("Start Cancel Orders After Market Close If No Position");
            // remove all New Orders
            Dictionary<long, OrderDetail> removedOrders = new();
            foreach (var symbolGroup in _ordersMgr.GetAllOpenOrders().Values.GroupBy(o => o.Ticker))
            {
                string symbol = symbolGroup.Key;
                var position = _positionsMgr.GetPosition(symbol);

                if (position == null || position.Quantity == 0)
                {
                    foreach (var order in symbolGroup)
                    {
                        if (order.Status != "Filled" && order.Status != "Cancelled")
                        {
                            _IbkrService.CancelOrder(order.OrderId, order.Ticker);
                            removedOrders.Add(order.OrderId, order);
                        }
                    }
                }
            }

            _logger.Info("Complete Cancel Orders After Market Close If No Position");

            // Remove from Order Manager
            foreach (var remodedOrder in removedOrders)
            {
                _ordersMgr.RemoveTempOrder(remodedOrder.Value.OrderId);
                _ordersMgr.RemoveFiledOrCancelledOrderFromSubmittedOrders(remodedOrder.Value.PermId, remodedOrder.Value);
            }
        }

        private void ConvertTrailingToStopLimit(OrderDetail trailOrder)
        {
            _logger.Info("Start Convert Trailing To StopLimit Orders ");
            var hlocv = _IbkrService._vwapTrackerSvc.GetRecentBars(trailOrder.Ticker)[^1];

            if (hlocv == null || hlocv.Close == 0.0 || trailOrder.TrailPercentage == 0) 
                return;

            double trailingPercent = trailOrder.TrailPercentage;
            double qty = (double)trailOrder.TotalQty;
            string symbol = trailOrder.Ticker;
            string action = trailOrder.Action;
            

            // Calculate stop price based on trailing % from current price
            double stopPrice;
            if (action == Model.Constants.SELL)
            {
                stopPrice = hlocv.Close * (1 - trailingPercent / 100.0);
            }
            else // BUY
            {
                stopPrice = hlocv.Close * (1 + trailingPercent / 100.0);
            }

            double limitPrice = stopPrice; // or add slippage buffer here if needed

            if (limitPrice == trailOrder.LmtPrice && trailOrder.OrderType == Model.Constants.LimitOrderType)
                return;

            TradeAlert tradeAlert = new TradeAlert()
            {
                Symbol = symbol,
                SecType = trailOrder.SecType != null ? trailOrder.SecType : "STK",
                Exchange = trailOrder.Exchange != null ? trailOrder.Exchange : "SMART",
                Currency = trailOrder.Currency != null ? trailOrder.Currency : "USD",
                Price = limitPrice,
                TotalQuantity = Math.Abs((double)trailOrder.TotalQty),
            };

            // Remove Existing Trail Ordeer
            _IbkrService.CancelOrder(trailOrder.OrderId, symbol);

            // Submit new Limit Order
            if (action == Model.Constants.SELL)
                _IbkrService.PlaceSellLimitOrder(tradeAlert);
            else
                _IbkrService.PlaceBuyLimitOrder(tradeAlert);

            _logger.Info("Complete Convert Trailing To StopLimit Orders ");
        }



       
    }
}
