namespace Ugochukwu_TWS_CS.Model
{
    public class StockTradeEntryDetail
    {
        public int Id { get; set; }

        // Identity
        public string Symbol { get; set; } = string.Empty;
        public string AlertTime { get; set; }  // keep as-is (string) since you already use it everywhere

        // ----- NEW: Entry/Exit lifecycle -----
        public bool IsLong { get; set; } = true;       // LONG vs SHORT

        // Entry (first fills)
        public int? EntryOrderId { get; set; }
        public int? EntryPermId { get; set; }
        public DateTime? EntryTimeEst { get; set; }    // EST timestamp
        public decimal? EntryAvgFillPrice { get; set; }
        public int? EntryFillQty { get; set; }

        // Exit (when flat)
        public int? ExitOrderId { get; set; }
        public int? ExitPermId { get; set; }
        public DateTime? ExitTimeEst { get; set; }     // EST timestamp
        public decimal? ExitAvgFillPrice { get; set; }
        public int? ExitFillQty { get; set; }
        public bool IsClosed { get; set; } = false;
        public string? ExitReason { get; set; }        // "TrailStop" or "TrailStopTightened" or "Manual" etc.

        // PnL/forensics
        public decimal? RealizedPnL { get; set; }      // net (after Commission/Fees)
        public decimal? Commission { get; set; }
        public decimal? Fees { get; set; }
        public int? HoldTimeSeconds { get; set; }
        public decimal? MFE_Pct { get; set; }
        public decimal? MAE_Pct { get; set; }
        public DateTime? LastUpdatedEst { get; set; }  // EST "last updated"

        // ----- Existing fields (unchanged) -----
        public double ObiImbalance { get; set; }
        public double ObiBaseThreshold { get; set; }
        public double ObiAdjThreshold { get; set; }
        public double TotalBidVolume { get; set; }
        public double TotalAskVolume { get; set; }
        public string OrderBookBias { get; set; }
        public string ObiMessage { get; set; }
        public double BestBidSize { get; set; }
        public double BestAskSize { get; set; }
        public double BestBidPrice { get; set; }
        public double BestAskPrice { get; set; }
        public double Spread { get; set; }
        public double MaxAllowedSpreadPct { get; set; }
        public string GoodSpread { get; set; }
        public string LiquidityTier { get; set; }
        public string BboMessage { get; set; }
        public double LastTradePrice { get; set; }
        public string HittingBid { get; set; }
        public string LiftingAsk { get; set; }
        public double Close { get; set; }
        public double Open { get; set; }
        public double High { get; set; }
        public double Low { get; set; }
        public double Volume { get; set; }
        public double VWAP { get; set; }
        public double LowerVWAP { get; set; }
        public double UpperVWAP { get; set; }
        public double RSI { get; set; }
        public double RVOL { get; set; }
        public double ATR { get; set; }
        public double EmaShort { get; set; }
        public double EmaMid { get; set; }
        public double Bid { get; internal set; }
        public double Ask { get; internal set; }
        public double Tick { get; internal set; }
        public double SpreadPct { get; internal set; }
    }
}
