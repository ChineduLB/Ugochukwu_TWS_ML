namespace Ugochukwu_TWS_CS.Model
{
    public class TrailOrderAdjustment
    {
        public int Id { get; set; }

        // Identity
        public string Symbol { get; set; } = string.Empty;
        public DateTime TimestampUtc { get; set; }
        public DateTime TimestampEst { get; set; }

        // Pre/Post
        public double PrevTrailPctg { get; set; }
        public double NewTrailPctg { get; set; }

        // Market/position snapshot
        public bool IsProfitable { get; set; }
        public double UnrealizedPnL { get; set; }
        public double PositionQty { get; set; }
        public string PositionType { get; set; } = string.Empty;

        public double EntryPrice { get; set; }
        public double CurrentPrice { get; set; }
        public double? TakeProfitPrice { get; set; }
        public TimeSpan TimeOpen { get; set; }

        // Indicators at decision time
        public double ATR { get; set; }
        public double RVOL { get; set; }
        public double RSI { get; set; }
        public double EmaShort { get; set; }
        public double EmaMid { get; set; }
        public double VWAP { get; set; }
        public double UpperVwap { get; set; }
        public double LowerVwap { get; set; }
        public double Open { get; set; }
        public double High { get; set; }
        public double Low { get; set; }
        public double Close { get; set; }

        public string ReplacementOrderType { get; set; } = string.Empty;
        public string? Notes { get; set; }
    }

}
