using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    public enum WorkType 
    { 
        EntryOrder, 
        ExitOrder, 
        UnfilledEntryOrder 
    }

    public record SymbolWorkItem(string Symbol, WorkType Type, TradeAlert? Alert);

    
}
