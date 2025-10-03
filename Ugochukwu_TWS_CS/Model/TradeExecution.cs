
namespace Ugochukwu_TWS_CS.Model
{
    public class TradeExecution
    {
        public string Symbol { get; set; }
        public string Side { get; set; } // "BUY" or "SELL"
        public decimal Quantity { get; set; }
        public double Price { get; set; }
        public bool IsCloseOfPosition { get; set; }
        public double RealizedPnL { get; set; }
        public DateTime Timestamp { get; internal set; }

        public double EntryCommission { get; set; } = 2.0;
        public double ExitCommission { get; set; } = 2.0;
        public string ExecId { get; set; }
        public double IbkrRealizedPnL { get; internal set; }
        public string Currency { get; internal set; }

        public bool EntryCommisionSet = false;
    }
}
