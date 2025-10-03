namespace Ugochukwu_TWS_CS.ML.Models
{
    public sealed class BarRecord
    {
        public string Symbol { get; set; } = "";
        public DateTime BarTime { get; set; }

        public double OpenPrice { get; set; }
        public double HighPrice { get; set; }
        public double LowPrice { get; set; }
        public double ClosePrice { get; set; }
        public double Volume { get; set; }

        public double VWAP { get; set; }
        public double UpperVwap { get; set; }
        public double LowerVwap { get; set; }
        public double EmaShort { get; set; }
        public double EmaMid { get; set; }
        public double RSI { get; set; }
        public double ATR { get; set; }
        public double RVOL { get; set; }
        public string LiquidityTier { get; set; } = "Not Set";
        public double LastTradedPrice { get; set; }

        // BBO raw
        public double BestBidPrice { get; set; }
        public double BestAskPrice { get; set; }
        public double BestBidSize { get; set; }
        public double BestAskSize { get; set; }

        // OBI raw
        public double ObiImbalance { get; set; }
        public double ObiTotalBidVolume { get; set; }
        public double ObiTotalAskVolume { get; set; }
        public DateTime? ObiTimestampUtc { get; set; }
        public string OrderBookBias { get; set; } = "Not Set";
        public double BaseObiThreshold { get; set; }
        public double AdjustedObiThreshold { get; set; }
        public double MaxSpreadFrac { get; set; }
        public double AvgSpreadFrac { get; set; }
        public double TotalVolumeObi { get; set; }

        // Spread fields
        public bool HasBbo { get; set; }
        public double? RealSpreadFraction { get; set; }
        public double SynthSpreadHLFrac { get; set; }
        public double SpreadFraction_Final { get; set; }
    }
}
