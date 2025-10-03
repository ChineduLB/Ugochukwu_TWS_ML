namespace Ugochukwu_TWS_CS.Model
{
    public class MarketDepthSnapshot
    {
        public string Symbol { get; set; } = string.Empty;

        // Sorted by descending price (best bid first)
        public List<DepthLevel> Bids { get; set; } = new();

        // Sorted by ascending price (best ask first)
        public List<DepthLevel> Asks { get; set; } = new();

        public DateTime Timestamp { get; set; } = TimeHelper.EstNow;
    }
}
