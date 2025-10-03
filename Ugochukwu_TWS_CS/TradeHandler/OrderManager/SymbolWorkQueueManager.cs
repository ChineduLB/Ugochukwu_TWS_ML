using log4net;
using System.Collections.Concurrent;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    public class SymbolWorkQueueManager : ISymbolWorkQueueManager
    {
        private static ILog logger = LogManager.GetLogger(typeof(SymbolWorkQueueManager));
        private readonly IServiceProvider _serviceProvider;

        private readonly ConcurrentDictionary<string, ConcurrentQueue<SymbolWorkItem>> _queues = new();
        private readonly ConcurrentDictionary<string, Task> _workers = new();
        private readonly object _lock = new();

        public SymbolWorkQueueManager(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public void Enqueue(string symbol, WorkType type, TradeAlert? tradeAlert)
        {
            var queue = _queues.GetOrAdd(symbol, _ => new ConcurrentQueue<SymbolWorkItem>());
            queue.Enqueue(new SymbolWorkItem(symbol, type, tradeAlert));

            lock (_lock)
            {
                if (!_workers.ContainsKey(symbol) || _workers[symbol].IsCompleted)
                {
                    _workers[symbol] = Task.Run(() => ProcessSymbolQueueAsync(symbol));
                }
            }
        }

        private async Task ProcessSymbolQueueAsync(string symbol)
        {
            if (!_queues.TryGetValue(symbol, out var queue)) 
                return;

            using var scope = _serviceProvider.CreateScope();
            var evaluator = scope.ServiceProvider.GetRequiredService<ISymbolEvaluator>();

            while (queue.TryDequeue(out var item))
            {
                try
                {
                    switch (item.Type)
                    {
                        case WorkType.EntryOrder:
                            await evaluator.EvaluateEntryAsync(item.Symbol, item.Alert);
                            break;
                        case WorkType.ExitOrder:
                            await evaluator.EvaluateExitAsync(item.Symbol, item.Alert);
                            break;
                        case WorkType.UnfilledEntryOrder:
                            await evaluator.EvaluateUnfilledEntryAsync(item.Symbol, item.Alert);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    logger.Error($"Error processing {item.Type} for {item.Symbol}. Details:\n{ex}");
                }

                await Task.Delay(5); // Optional: yield to prevent CPU hammering
            }

            _queues.TryRemove(symbol, out _);
            _workers.TryRemove(symbol, out _);
        }
    }
}
