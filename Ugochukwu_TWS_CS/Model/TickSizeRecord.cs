namespace Ugochukwu_TWS_CS.Model
{
    public class TickSizeRecord
    {
        public int Id { get; set; }

        public string Symbol { get; set; } = null!;

        public int Field { get; set; } // TickType enum: e.g., BidSize, AskSize, LastSize

        public double Size { get; set; }

        public DateTime TimestampUtc { get; set; }

        public DateTime TimestampEst { get; set; }
    }

}
