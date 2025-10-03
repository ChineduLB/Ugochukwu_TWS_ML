namespace Ugochukwu_TWS_CS.BackTest
{
    public class MergedTickRecord
    {
        public int Id { get; set; }
        public string Symbol { get; set; }
        public DateTime TimestampUtc { get; set; }
        public DateTime? TimestampEst { get; set; }
        public double Price { get; set; }
        public double Size { get; set; }
        public string FieldStr { get; set; } // e.g., "BidPrice", "AskPrice", etc.
        public int Field { get; set; }
    }

}
