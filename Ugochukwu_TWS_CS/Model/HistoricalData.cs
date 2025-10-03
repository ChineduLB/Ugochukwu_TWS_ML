using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Ugochukwu_TWS_CS.Model
{
    public class HistoricalData
    {
        public int Id { get; set; }
        public string Symbol { get; set; }
        public DateTime BarTime {get; set;}

        [Column("BarTimeUtc")]
        public DateTime? BarTimeUtc { get; set; }

        public double OpenPrice { get; set; }
        public double HighPrice { get; set; }
        public double LowPrice { get; set; }
        public double ClosePrice { get; set; }
        public double Volume { get; set; }
        public double LowerVwap { get; set; }
        public double UpperVwap { get; set; }
        public double ATR { get; set; }
        public double EmaMid { get; set; }
        public double EmaShort { get; set; }
        public double RSI { get; set; }
        public double RVOL { get; set; }
        public double BestBidSize { get; set; } = -1.0;
        public double BestAskSize { get; set; } = -1.0;

        public double BestAskPrice { get; set; } = -1.0;
        public double BestBidPrice { get; set; } = -1.0;

        public double ObiTotalBidVolume { get; set; } = -1.0;
        public double ObiTotalAskVolume { get; set; } = -1.0;
        public double ObiImbalance { get; set; } = -1.0;
        public double AverageSpread { get; set; } = -1.0;
        public string IsStale { get; set; } = "False";

        public double LastTradedPrice { get; set; } // <-- Add this

        public double? VWAP { get; set; }
        public double? VWAPBandWidth { get; set; }
        public double? VWAPBandPercent { get; set; }

        // ===== New columns from updated OBI result =====

        // Fractions (0..1), not percents
        public double MaxSpreadFrac { get; set; } = -1.0;     // cap used at decision time (fraction)
        public double AvgSpreadFrac { get; set; } = -1.0;     // average spread measured (fraction)

        public double TotalVolumeObi { get; set; } = -1.0;   // bid+ask volume used for OBI

        public double BaseObiThreshold { get; set; } = -1.0;     // base threshold before adjustments
        public double AdjustedObiThreshold { get; set; } = -1.0; // after RVOL/spread tweaks

        [MaxLength(16)]
        public string LiquidityTier { get; set; } = "Not Set";        // e.g., VeryHigh/High/Medium/Low

        [MaxLength(16)]
        public string OrderBookBias { get; set; } = "Not Set";          // BUY / SELL / NEUTRAL

        public DateTime? ObiTimestampUtc { get; set; }       // timestamp from the OBI calc

        // DB-computed persisted column (no setter so EF won’t try to write it)
        public double SpreadFraction { get; private set; }
    }
}
