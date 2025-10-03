using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.BackTest
{
    public class TickPriceWriterService : BackgroundService
    {
        private readonly ITickPriceQueue _queue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly TimeSpan _batchInterval = TimeSpan.FromSeconds(10); // buffer for 10s
        private const int _maxBatchSize = 500; // optional safety cap

        public TickPriceWriterService(ITickPriceQueue queue, IServiceScopeFactory scopeFactory)
        {
            _queue = queue;
            _scopeFactory = scopeFactory;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var buffer = new List<TickPriceRecord>();
            var lastFlush = DateTime.UtcNow;

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var tick = await _queue.DequeueAsync(stoppingToken);
                    buffer.Add(tick);

                    // Drain as many ticks as available
                    while (_queue.TryDequeue(out var next) && buffer.Count < _maxBatchSize)
                        buffer.Add(next);

                    bool timeElapsed = DateTime.UtcNow - lastFlush >= _batchInterval;

                    if (buffer.Count >= _maxBatchSize || timeElapsed)
                    {
                        using var scope = _scopeFactory.CreateScope();
                        var db = scope.ServiceProvider.GetRequiredService<TradingDbContext>();
                        db.TickPriceRecords.AddRange(buffer);
                        await db.SaveChangesAsync(stoppingToken);
                        buffer.Clear();
                        lastFlush = DateTime.UtcNow;
                    }
                }
                catch (Exception ex)
                {
                    // Log error
                }

                await Task.Delay(50, stoppingToken); // short delay to prevent tight loop
            }
        }
    }

}
