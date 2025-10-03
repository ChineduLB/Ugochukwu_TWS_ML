using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    public interface ISymbolEvaluator
    {
        Task EvaluateEntryAsync(string symbol, TradeAlert tradeAlert);
        Task EvaluateExitAsync(string symbol, TradeAlert alert);
        Task EvaluateUnfilledEntryAsync(string symbol, TradeAlert tradeAlert);
    }
}
