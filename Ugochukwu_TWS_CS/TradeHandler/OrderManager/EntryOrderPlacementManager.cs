using log4net;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    public class EntryOrderPlacementManager
    {
        private static ILog logger = LogManager.GetLogger(typeof(EntryOrderPlacementManager));
        private readonly IServiceProvider _services;

        public EntryOrderPlacementManager(IServiceProvider serviceProvider)
        {
            _services = serviceProvider;
        }

        public void SubmitEntryOrder(TradeAlert tradeAlert)
        {
            using (var scope = _services.CreateScope())
            {
                string symbol = tradeAlert.Ticker;
                var _ibkrService = scope.ServiceProvider.GetRequiredService<IbkrService>();
                var activeOrders = _ibkrService.GetOpenOrdersBySymbol(symbol);
                var position = _ibkrService.GetPosition(symbol);

                if (position != null || activeOrders.Count > 0)
                {
                    throw new Exception($"[SubmitEntryOrder] Orders Or Position Exist for {symbol}" +
                        $", Position: {position?.Quantity}, Orders: {activeOrders?.Count}");
                }

                logger.Info($"Start Submit EntryOrder Order Order - for {symbol}");

                //if (tradeAlert.Bias == Model.Constants.BUY)
                //    _ibkrService.PlaceLongEntryAndTrailStopOrder(tradeAlert);
                //else if (tradeAlert.Bias == Model.Constants.SELL)
                //    _ibkrService.PlaceShortEntryAndTrailStopOrder(tradeAlert);
                //else
                //    throw new Exception($"Unknown Trade Action Type: {tradeAlert.Bias}");

                if (MarketClock.IswithingTradingHours())
                {
                    if (tradeAlert.Bias == Model.Constants.BUY)
                        _ibkrService.PlaceLongEntryAndTrailStopOrder(tradeAlert);
                    else if (tradeAlert.Bias == Model.Constants.SELL)
                        _ibkrService.PlaceShortEntryAndTrailStopOrder(tradeAlert);
                    else
                        throw new Exception($"Unknown Trade Action Type: {tradeAlert.Bias}");
                }
                else
                {
                    // Outside Trading Hours, submit Limit Orders only
                    // Place only the parent Order, UpdatePositionPnlOnPriceTick will handle stopLoss or Profit Order placement
                    if (tradeAlert.Bias == Model.Constants.BUY)
                        _ibkrService.PlaceBuyStopLimitOrder(tradeAlert);
                    else if (tradeAlert.Bias == Model.Constants.SELL)
                        _ibkrService.PlaceSellStopLimitOrder(tradeAlert);
                    else
                        throw new Exception($"Unknown Trade Action Type: {tradeAlert.Bias}");
                }

                logger.Info($"Complete Submit EntryOrder Order Order - for {symbol}");
            }
        }
    }
}
