using log4net;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    public class IbkrWorkItemHandler : ISymbolEvaluator
    {
        private static ILog logger = LogManager.GetLogger(typeof(IbkrWorkItemHandler));
        private readonly IServiceProvider _serviceProvider;
        private readonly EntrySignalManager _entrySignalManager;            // singleton
        private readonly ExitOrderManager _exitOrderManager;              // scoped
        private readonly UnfilledEntryOrderHandler _unfilledEntryHandler; // scoped
        public IbkrWorkItemHandler(EntrySignalManager entrySignalManager, ExitOrderManager exitOrderManager,
            UnfilledEntryOrderHandler unfilledEntryHandler)
        {
            _entrySignalManager = entrySignalManager;
            _exitOrderManager = exitOrderManager;
            _unfilledEntryHandler = unfilledEntryHandler;
        }


        /// <summary>
        /// EntryOrder Handler
        /// </summary>
        /// <param name="symbol"></param>
        /// <returns></returns>
        public Task EvaluateEntryAsync(string symbol, TradeAlert tradeAlert)
        {
            logger.Info($"[EntrySignal] Evaluating entry for {symbol} at {DateTime.UtcNow}");
            _entrySignalManager.OnEntry(symbol, tradeAlert);
            return Task.CompletedTask;
        }

        /// <summary>
        /// ExitOrder Handler
        /// </summary>
        /// <param name="symbol"></param>
        /// <returns></returns>
        public Task EvaluateExitAsync(string symbol, TradeAlert alert)
        {
            Console.WriteLine($"[ExitOrder] Evaluating exit for {symbol} at {DateTime.UtcNow}");
            _exitOrderManager.OnTick(symbol, alert);
            return Task.CompletedTask;
        }

        public Task EvaluateUnfilledEntryAsync(string symbol, TradeAlert tradeAlert)
        {
            logger.Info($"[UnfilledEntryOrder] Evaluating Unfilled EntryOrder Orders for {symbol} at {DateTime.UtcNow}");
            _unfilledEntryHandler.HandleUnfilledEntryOrders(symbol, tradeAlert);
            return Task.CompletedTask;
        }
    }
}
