
namespace Ugochukwu_TWS_CS.Model
{
    public class OrderBookImbalanceResult
    {
        public double Imbalance { get; set; }
        public double TotalBidVolume { get; set; }
        public double TotalAskVolume { get; set; }
        public DateTime Timestamp { get; set; }

        public string OrderBookBias { get; set; } = string.Empty;

        public double BaseObiThreshold { get; set; }
        public double AdjustedObiThreshold { get; set; }
        public double MaxSpreadFrac { get; set; }
        public double AvgSpreadFrac { get; set; }
        public double TotalVolume { get; set; }
        public TradedSymbolConfig.LiquidityTier LiquidityTier { get; set; }
    }
}
