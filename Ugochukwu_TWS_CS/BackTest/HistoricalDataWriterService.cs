using log4net;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.BackTest
{
    public class HistoricalDataWriterService : BackgroundService
    {
        private static ILog logger = LogManager.GetLogger(typeof(HistoricalDataWriterService));
        private readonly IHistoricalDataQueue _queue;
        private readonly IServiceProvider _services;

        public HistoricalDataWriterService(IHistoricalDataQueue queue, IServiceProvider services)
        {
            _queue = queue;
            _services = services;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            //logger.Info("Historical Data Writer Service started.");
            HistoricalData currentData = null;

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    currentData = await _queue.DequeueAsync(stoppingToken);

                    using (var scope = _services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<TradingDbContext>();

                        db.HistoricalData.Add(currentData); // Assuming EF Core
                        await db.SaveChangesAsync(stoppingToken);

                        //logger.Info($"Complete Write Historical Data for {historyData.Symbol}");
                    }
                }
                catch (Exception ex)
                {
                    logger.Error($"Error writing historyData data. Symbol: {currentData.Symbol}, \n{ex}");
                }
            }

            //logger.Info("istorical Data Writer Service stopped.");
        }
    }
}
