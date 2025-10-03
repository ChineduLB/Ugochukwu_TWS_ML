//using log4net;
//using Ugochukwu_TWS_CS.ibkr;

//namespace Ugochukwu_TWS_CS.Services
//{
//    public class IbkrConnector : BackgroundService
//    {
//        private static ILog logger = LogManager.GetLogger(typeof(IbkrConnector));
//        private readonly IbkrService _ibkrService;

//        public IbkrConnector(IbkrService ibkr)
//        {
//            _ibkrService = ibkr;
//        }

//        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
//        {
//            logger.Info("Starting IBKR connection...");
//            try
//            {
//                _ibkrService.ConnectApi(); // move connect logic here (remove from ctor)
//                logger.Info(" ============= IBKR connected. ============");

//                // Optional: simple heartbeat/reconnect loop
//                while (!stoppingToken.IsCancellationRequested)
//                {
//                    _ibkrService.CheckConnection(state: null);
//                    await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
//                }
//            }
//            catch (OperationCanceledException) { /* normal on shutdown */ }
//            catch (Exception ex)
//            {
//                logger.Error($"IBKR connector crashed. \n {ex}");
//            }
//            finally
//            {
//                _ibkrService.DisconnectApi();
//            }
//        }
//    }
//}
