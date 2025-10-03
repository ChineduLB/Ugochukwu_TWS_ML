using log4net;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.BackTest
{
    // Services/TrailAuditWorker.cs
    public sealed class TrailAuditWorker : BackgroundService
    {
        private readonly ITrailAuditQueue _queue;
        private readonly IServiceScopeFactory _scopeFactory;
        private static readonly ILog logger = LogManager.GetLogger(typeof(TrailAuditWorker));

        private const int MaxBatch = 10;                 // tune
        private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(1);

        public TrailAuditWorker(ITrailAuditQueue queue, IServiceScopeFactory scopeFactory)
        {
            _queue = queue;
            _scopeFactory = scopeFactory;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var reader = _queue.Reader;
            var buffer = new List<TrailOrderAdjustment>(MaxBatch);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var available = await reader.WaitToReadAsync(stoppingToken);
                    if (!available) break;

                    buffer.Clear();
                    var start = DateTime.UtcNow;

                    while (buffer.Count < MaxBatch && reader.TryRead(out var item))
                        buffer.Add(item);

                    while (buffer.Count < MaxBatch && (DateTime.UtcNow - start) < MaxDelay)
                    {
                        if (reader.TryRead(out var more)) buffer.Add(more);
                        else await Task.Delay(10, stoppingToken);
                    }

                    if (buffer.Count == 0) continue;

                    using var scope = _scopeFactory.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<TradingDbContext>();
                    db.TrailOrderAdjustments.AddRange(buffer);
                    await db.SaveChangesAsync(stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.Error("TrailAuditWorker flush failed.", ex);
                    await Task.Delay(250, stoppingToken);
                }
            }

            // Final drain on stop
            try
            {
                var leftovers = new List<TrailOrderAdjustment>();
                while (_queue.Reader.TryRead(out var item)) leftovers.Add(item);
                if (leftovers.Count > 0)
                {
                    using var scope = _scopeFactory.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<TradingDbContext>();
                    db.TrailOrderAdjustments.AddRange(leftovers);
                    await db.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                logger.Warn("Failed to flush leftover audit rows on shutdown.", ex);
            }
        }
    }


}
