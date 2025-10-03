using log4net;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr
{
    public class UgoChukwuStartupHandler
    {
        private static ILog logger = LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);
        //private System.Threading.Timer? timer;
        private IbkrUtils ibkrUtils;
        public PeriodicTimer UgoTimer { get; set; }

        public UgoChukwuStartupHandler()
        {
            ibkrUtils = new IbkrUtils();
        }

        public async void OnStart()
        {
            UgoTimer = new PeriodicTimer(TimeSpan.FromMinutes(15));

            while (await UgoTimer.WaitForNextTickAsync())
            {
                UpdateProftolio();
            }
        }

        public void UpdateProftolio()
        {
            // ================ Deprecated -- Handling this from StockTradesManager ================== //

            logger.Info($"Start Check and Update Orders On Market Change Called at {TimeHelper.EstNow} - NOT USED CURRENTLY");
            //if(_ibkrUtils.IsOutSideTradingHours())
            //    PortfolioState.UpdateOrdersOnMarketChange();
            //PortfolioState.CloseUnfilledOrders();
            logger.Info($"Complete Check and Update Orders On Market Change {TimeHelper.EstNow}  - NOT USED CURRENTLY");
        }
    }
}
