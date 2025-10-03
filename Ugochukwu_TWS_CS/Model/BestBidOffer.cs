using System.Text;

namespace Ugochukwu_TWS_CS.Model
{
    public class BestBidOffer
    {
        public double BestBidPrice { get; set; }
        public decimal BestBidSize { get; set; }
        public double BestAskPrice { get; set; }
        public decimal BestAskSize { get; set; }
        public DateTime Timestamp { get; set; }

        // NEW: separate timestamps
        public DateTime LastBidUpdate { get; set; }
        public DateTime LastAskUpdate { get; set; }

        public override string ToString()
        {
            StringBuilder result = new StringBuilder();
            result.AppendLine($"BestBidPrice: {BestBidPrice}, BestBidSize: {BestBidSize}, BestAskPrice: {BestAskPrice}, " +
                $"BestAskSize: {BestAskSize}, Timestamp: {Timestamp}, " +
                $" LastBidUpdate: {LastBidUpdate},  LastAskUpdate: {LastAskUpdate}, ").AppendLine();

            return result.ToString();
        }

        public static BestBidOffer FromBboQuote(BboQuote bboQuote)
        {
            var ts = (bboQuote.LastBidUpdate > bboQuote.LastAskUpdate) ? bboQuote.LastBidUpdate : bboQuote.LastAskUpdate;
            BestBidOffer res = new BestBidOffer();
            res.BestBidPrice = bboQuote.Bid;
            res.BestBidSize = bboQuote.BidSize;
            res.BestAskPrice = bboQuote.Ask;
            res.BestAskSize = bboQuote.AskSize;
            res.LastBidUpdate = bboQuote.LastBidUpdate;
            res.LastAskUpdate = bboQuote.LastAskUpdate;
            res.Timestamp = ts;
            return res;
        }
    }
}
