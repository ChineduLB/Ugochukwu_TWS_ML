using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    public interface ISymbolWorkQueueManager
    {
        void Enqueue(string symbol, WorkType type, TradeAlert? tradeAlert);
    }
}
