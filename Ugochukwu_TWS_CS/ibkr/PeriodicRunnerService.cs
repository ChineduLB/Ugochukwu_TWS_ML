using log4net;
using System.Net;

namespace Ugochukwu_TWS_CS.ibkr
{
    /// <summary>
    /// Runs every 30 seconds to remove duplicate Orders
    /// This became necessary after upgrading to IBKR API 10.35, 
    /// Which for some reason is causing duplicate orders to be submitted
    /// because the API sometime stalls.
    /// Forces RequestOpenorders Call, which calls OpenOrderEnd, which finally calls cancel duplicate orders
    /// </summary>
    public class PeriodicRunnerService : BackgroundService
    {
        // TODO -- Remove this -- OnOpenOrderEnd doesn't work
        private static ILog logger = LogManager.GetLogger(typeof(PeriodicRunnerService));
        private Timer _timer;

        public IbkrService ibkrService { get; }

        public PeriodicRunnerService(IbkrService ibkrSvc)
        {
            ibkrService = ibkrSvc;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    logger.Info("Start Syncing all Open Orders and Positions...");

                    ibkrService.CheckConnection(null);
                    //ibkrService.ClearOpenOrdersDict();

                    logger.Info("Requesting current positions...");
                    ibkrService.RequestAllHelpdPositions();

                    // Forces RequestOpenorders Call, which calls OpenOrderEnd, which finally calls cancel duplicate orders
                    logger.Info("Requesting Open Orders...");
                    ibkrService.RequestAllOpenOrders();

                    logger.Info("Complete Syncing all Open Orders and Positions...");
                }
                catch (Exception ex)
                {
                    logger.Error($"Error in PeriodicRunner \n{ex}");
                }

                // Sync every 15 seconds
                await Task.Delay(TimeSpan.FromMinutes(30), stoppingToken);
            }
        }
        public override Task StopAsync(CancellationToken cancellationToken)
        {
            _timer?.Change(Timeout.Infinite, 0);
            return Task.CompletedTask;
        }
    }
}
