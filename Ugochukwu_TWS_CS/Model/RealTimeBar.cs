namespace Ugochukwu_TWS_CS.Model
{
    public class RealTimeBar
    {
        public DateTime Time { get; set; }
        public double Open { get; set; }
        public double High { get; set; }
        public double Low { get; set; }
        public double Close { get; set; }
        public double LastTradedPrice { get; set; }
        public double Volume { get; set; }
        public long ReqId { get; set; }
        public double VWAP { get; set; }
        public double UpperVwapBand { get; set; }
        public double LowerVwapBand { get; set; }
        public double RVOL { get; set; }
        public double RSI { get; set; }
        public double EmaShort { get; set; }
        public double EmaMid { get; set; }
        public double ATR { get; set; }
        public BboQuote? Bbo { get; set; }
        public OrderBookImbalanceResult ObiSnapshot { get; set; }
        public DateTime? ObiSnapshotTimestamp { get; set; }

        public int Count { get; set; }
        public double AddBar { get; set; }
        public double Price { get; set; }
        public string Action { get; set; }
        public string Symbol { get; set; }
        public double TotalQuantity { get; set; }


        public static TradeAlert TradeAlertFromAlertBar(RealTimeBar bar)
        {
            return new TradeAlert()
            {
                Open = bar.Open,
                Close = bar.Close,
                LastTradedPrice = bar.LastTradedPrice,
                Volume = bar.Volume,
                High = bar.High,
                Low = bar.Low,
                RSI = bar.RSI,
                RVOL = bar.RVOL,
                VWAP = bar.VWAP,
                LowerVWAP = bar.LowerVwapBand,
                UpperVWAP = bar.UpperVwapBand,
                EmaShort = bar.EmaShort,
                EmaMid = bar.EmaMid,
                ATR = bar.ATR,
                Ticker = bar.Symbol,
                Symbol = bar.Symbol,
                Bias = bar.Action,
                Time = bar.Time.ToString(),
                Price = bar.Price,
                Bbo = bar.Bbo,
                ObiSnapshot = bar.ObiSnapshot,
                ObiSnapshotTimestamp = bar.ObiSnapshotTimestamp,

                Bar0 = new RealTimeBar()
                {
                    Price = bar.Price,
                    Open = bar.Open,
                    Close = bar.Close,
                    LastTradedPrice = bar.LastTradedPrice,
                    Volume = bar.Volume,
                    High = bar.High,
                    Low = bar.Low,
                    RSI = bar.RSI,
                    RVOL = bar.RVOL,
                    VWAP = bar.VWAP,
                    LowerVwapBand = bar.LowerVwapBand,
                    UpperVwapBand = bar.UpperVwapBand,
                    EmaShort = bar.EmaShort,
                    EmaMid = bar.EmaMid,
                    ATR = bar.ATR,
                    Symbol = bar.Symbol,
                    Action = bar.Action,
                    Time = bar.Time,
                    Bbo = bar.Bbo,
                    ObiSnapshot = bar.ObiSnapshot,
                    ObiSnapshotTimestamp = bar.ObiSnapshotTimestamp,
                }

            };
        }
    }
}
