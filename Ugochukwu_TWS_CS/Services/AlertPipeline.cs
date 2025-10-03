using log4net;
using log4net.Core;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.Services
{
    /// <summary>
    /// Replace Handle() contents with your existing routing:
    /// - Submit orders to IBKR API
    /// - Persist alerts to SQL
    /// - Publish to a queue, etc.
    /// </summary>
    public sealed class AlertPipeline
    {
        private readonly ILog logger = LogManager.GetLogger(typeof(AlertPipeline));

        private IbkrService _ibkrService;
        public AlertPipeline(IbkrService ibkrService)
        {
            _ibkrService = ibkrService;
        }

        public void Handle(TradeAlert tradeAlert)
        {
            // Example logging. Replace with your real handler:
            logger.Info($"IBKR _tradeAlert Raw: {tradeAlert.ToString()}");

            if (tradeAlert.Ticker == "IBKR_START")
            {
                string signal = $"Kick Started IBKR Service with Dummy _tradeAlert";
                logger.Info(signal);
                return;
            }

            // Round Values to 2 demimal places
            tradeAlert.RoundValues();


            //Update Realtime Bars - Price, Vol, VWAP etc
            if (Model.TradedSymbolConfig.AllTradedSymbols.Contains(tradeAlert.Ticker))
            {
                _ibkrService.AddTradingViewBar(tradeAlert);
            }


            tradeAlert.SetMaxStockExposure();
            _ibkrService.UpdateRunningAssets(tradeAlert);

            logger.Info($"Start Processing Recieved IBKR _tradeAlert {tradeAlert.ToString()} @ {TimeHelper.EstNow}");

            // Only queue up new orders and handles unfilled entry orders
            // Profit and stop loss if handled vie RealtimeBarTiick callback from IBKR which happens every 5seconds by default
            // this is called every minute after an alert has been created
            if (MarketClock.IsBetweenFourAmAndEightPmEst())
            {
                if (Model.TradedSymbolConfig.ML_TradedSymbols.Contains(tradeAlert.Ticker))
                {
                    if (_ibkrService.RealTimeBarsExistFor(tradeAlert))
                    {
                        try
                        {
                            // Check Unfilled Entry Orders 
                            _ibkrService.EnqueueUnfilledEntryOrderCheck(tradeAlert);

                            if (MarketClock.IsBetweenFourAmAndEightPmEst())
                                //logger.Info($"=============== Trading Currently Suspended ==================");
                                _ibkrService.EnqueueTradeEntryCheck(tradeAlert.Ticker, tradeAlert); // Check Entry Possibilities
                            else
                                logger.Warn($"Outside Normal Trading Hours for: {tradeAlert.Ticker}");
                        }
                        catch (Exception exc)
                        {
                            logger.Error(exc);
                        }
                    }
                }

                //Asynchronously Write Historical Data to database via HistoricalDataWriterService
                if (Model.TradedSymbolConfig.AllTradedSymbols.Contains(tradeAlert.Ticker))
                {
                    _ibkrService.WriteHistoricalData(tradeAlert);
                }

            }
        }
    }
}
