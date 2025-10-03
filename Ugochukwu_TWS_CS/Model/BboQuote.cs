namespace Ugochukwu_TWS_CS.Model
{
    public sealed class BboQuote
    {
        public double Bid { get; init; }
        public decimal BidSize { get; init; }
        public double Ask { get; init; }
        public decimal AskSize { get; init; }

        public DateTime LastBidUpdate { get; init; }
        public DateTime LastAskUpdate { get; init; }

        public bool HasBid => Bid > 0 && BidSize > 0;
        public bool HasAsk => Ask > 0 && AskSize > 0;

        public double Mid => (HasBid && HasAsk) ? Math.Round((Bid + Ask) / 2.0, 4) : 0.0;
        public double Spread => (HasBid && HasAsk) ? Math.Round(Ask - Bid, 4) : 0.0;
        public double SpreadFraction => (HasBid && HasAsk && Mid > 0) ? Math.Round( (Ask - Bid) / Mid, 4) : 0.0;
    }

    public interface IBboCache
    {
        void UpdateFromTickPrice(string symbol, int tickType, double price, DateTime now);
        void UpdateFromTickSize(string symbol, int tickType, decimal size, DateTime now);
        bool TryGet(string symbol, out BboQuote bbo);
        bool IsStale(string symbol, TimeSpan maxAge);
        void UpdateFromTickByTickBidAsk(string symbol, double bidPrice, double askPrice, decimal bidSize, decimal askSize, DateTime ts);
    }
}
