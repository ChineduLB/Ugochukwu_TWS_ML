using log4net;
using Newtonsoft.Json;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using Ugochukwu_TWS_CS.CoinbaseConnector;

namespace Ugochukwu_TWS_CS.Model
{
    [DataContract]
    public class TradeAlert
    {
        private static ILog logger = LogManager.GetLogger(typeof(TradeAlert));

        public string CoinbaseAsset
        {
            get
            {
                // Trading view _ticker is SPELLUSD, BTCUSD, Coinbase Asset is just SPELL, BTC etc.
                if (Ticker != null && SecType == Constants.CRYPTO && Ticker.Contains("USD"))
                    return Ticker.Replace("USD", string.Empty);
                return string.Empty;
            }
        }

        private string _coinbaseTicker = string.Empty;
        public string CoinbaseTicker
        {
            get
            {
                // Trading view _ticker is SPELLUSD, BTCUSD, Coinbase Asset is just SPELL, BTC etc.
                if (SecType == Constants.CRYPTO && Ticker.Contains("USD"))
                    if (_coinbaseTicker == string.Empty)
                    {
                        _coinbaseTicker = Ticker.Replace("USD", "-USD");
                    }
                return _coinbaseTicker;
            }
        }

        [DataMember]
        public string Passphrase = string.Empty;

        [DataMember]
        public string Account = string.Empty;

        [DataMember]
        public string Timenow = string.Empty;

        [DataMember]
        public string Exchange = string.Empty;

        [DataMember]
        public string Ticker = string.Empty;

        [DataMember]
        public string Symbol = string.Empty;

        [DataMember]
        public string Time = string.Empty;

        [DataMember]
        public double Open = 0.0;

        [DataMember]
        public double High = 0.0;

        [DataMember]
        public double Low = 0.0;

        [DataMember]
        public double Close = 0.0;

        [DataMember]
        public double Volume = 0.0;

        [DataMember]
        public int Interval = 0;

        [DataMember]
        public string Bias = string.Empty;

        [DataMember]
        public double Price = 0.0;

        [DataMember]
        public double RSI = 0.0;
        
        [DataMember]
        public double RVOL = 0.0;

        [DataMember]
        public double UpperVWAP = 0.0;

        [DataMember]
        public double VWAP = 0.0;

        [DataMember]
        public double LowerVWAP = 0.0;

        public double VWAPBandPercent { get; set; }
        public double VWAPBandWidth { get; set; }

        [DataMember]
        public double TotalQuantity = 0.0;

        [DataMember]
        public double Maxcash = 0.0;



        [DataMember]
        public string SecType = string.Empty;

        [DataMember]
        public string DataType = string.Empty;

        [DataMember]
        public string ForexSymbol = string.Empty;

        [DataMember]
        public string Currency = string.Empty;

        [DataMember]
        public string Tif = string.Empty;

        [DataMember]
        public string Market = "Stocks";

        [DataMember]
        public double Fee = Constants.IbkrCommision;

        [DataMember]
        public string Description = string.Empty;

        [DataMember]
        public double ATR = 0.0;

        [DataMember]
        public double TrailPercentage = 0.0;

        [DataMember]
        public double StopPrice = 0.0;

        [DataMember]
        public double TrailAuxPrice = 0.0;

        [DataMember]
        public double EmaShort = 0.0;

        [DataMember]
        public double EmaMid = 0.0;

        [DataMember]
        public double EmaLong = 0.0;

        public RealTimeBar? Bar0 { get; set; }
        public RealTimeBar? Bar1 { get; set; }
        public RealTimeBar? Bar2 { get; set; }
        public RealTimeBar? Bar3 { get; set; }
        public RealTimeBar? Bar4 { get; set; }
        public RealTimeBar? Bar5 { get; set; }
        public RealTimeBar? Bar6 { get; set; }
        public RealTimeBar? Bar7 { get; set; }
        public RealTimeBar? Bar8 { get; set; }
        public RealTimeBar? Bar9 { get; set; }

        public double? SpreadPercent {  get; set; }

        public bool HasCatalyst => true;


        public CandleType CandleStickType
        {
            get
            {
                if (Open == Close)
                    return CandleType.None;
                else if (Open < Close)
                    return CandleType.Bullish;
                else
                    return CandleType.Bearish;
            }
        }

        public string RsiRvolCheckResult { get;  set; }
        public bool UpdatedFromIbkrRealTimeBar { get; set; } = false;
        public DateTimeOffset BarTimeEt { get; set; }

        public double LastTradedPrice { get; set; }

        /// <summary>
        /// For scalping without L2, HCLOV gives a clean candle-structure signal
        /// Long bias prefers HCLOV closer to +1 (close near high).
        /// Short bias prefers HCLOV closer to -1 (close near low)
        /// </summary>
        public double HCLOV { get; set; }
        public BboQuote? Bbo { get; set; }
        public OrderBookImbalanceResult ObiSnapshot { get; set; }
        public DateTime? ObiSnapshotTimestamp { get; set; }


        /// <summary>
        /// Set Total Quantity for order entry to minimize / _position exposure
        /// Defaulting to 200 for now
        /// </summary>
        public void SetMaxStockExposure()
        {

            if (Price <= 0.0)
            {
                logger.Warn($"Price for Asset: {Ticker} is less than 0.0");
            }
            else if (SecType == Constants.STK)
            {

                double maxStockAmount = 2000.00;
                double defaultQty = 200.00;
                var totalQuantity = Math.Round((maxStockAmount / Price), MidpointRounding.ToZero);
                TotalQuantity = Math.Max(totalQuantity, defaultQty);
                //TotalQuantity = Math.Round((maxStockAmount / Price), MidpointRounding.ToZero);
                logger.Info($"Total Stock Quanty to purchase for: {Ticker} == {TotalQuantity}");
            }
        }

        [DataMember]
        public string CorrelationId { get; set; } = Guid.NewGuid().ToString("N");

        public override string ToString()
        {
            StringBuilder result = new StringBuilder();
            result.Append("\nTicker = ").Append(Ticker).AppendLine()
            .Append("Symbol = ").Append(Symbol).AppendLine()
            .Append("TotalQuantity = ").Append(TotalQuantity).AppendLine()
            .Append("Price = ").Append(Price).AppendLine()
            .Append("Open = ").Append(Open).AppendLine()
            .Append("High = ").Append(High).AppendLine()
            .Append("Low = ").Append(Low).AppendLine()
            .Append("Close = ").Append(Close).AppendLine()
            .Append("RSI = ").Append(RSI).AppendLine()
            .Append("RVOL = ").Append(RVOL).AppendLine()
            .Append("ATR = ").Append(ATR).AppendLine()
            .Append("UpperVWAP = ").Append(UpperVWAP).AppendLine()
            .Append("VWAP = ").Append(VWAP).AppendLine()
            .Append("LowerVWAP = ").Append(LowerVWAP).AppendLine()
            .Append("Volume = ").Append(Volume).AppendLine()
            .Append("Bias = ").Append(Bias).AppendLine()
            .Append("EmaShort = ").Append(EmaShort).AppendLine()
            .Append("EmaMid = ").Append(EmaMid).AppendLine()
            .Append("Time = ").Append(Time).AppendLine()
            .Append("TimeNow = ").Append(Timenow).AppendLine()
            .AppendLine($"TotalQuantity = {TotalQuantity}")
            .Append("TrailPercentage = ").Append(TrailPercentage).AppendLine()
            .Append("TrailAuxPrice = ").Append(TrailAuxPrice).AppendLine()
            .Append("Bid = ").Append(Bbo?.Bid?? 0.0).AppendLine()
            .Append("BidSize = ").Append(Bbo?.BidSize?? 0.0m).AppendLine()
            .Append("Ask = ").Append(Bbo?.Ask ?? 0.0).AppendLine()
            .Append("AskSize = ").Append(Bbo?.AskSize ?? 0.0m).AppendLine()
            .Append("HasBid = ").Append(Bbo?.HasBid ?? false).AppendLine()
            .Append("HasAsk = ").Append(Bbo?.HasAsk ?? false).AppendLine()
            .Append("Mid = ").Append(Bbo?.Mid ?? 0.0).AppendLine()
            .Append("Spread = ").Append(Bbo?.Spread ?? 0.0).AppendLine()
            .Append("SpreadFraction = ").Append(Bbo?.SpreadFraction ?? 0.0).AppendLine()
            .Append("Imbalance = ").Append(ObiSnapshot?.Imbalance?? 0.0).AppendLine()
            .Append("TotalBidVolume = ").Append(ObiSnapshot?.TotalBidVolume ?? 0.0).AppendLine()
            .Append("TotalAskVolume = ").Append(ObiSnapshot?.TotalAskVolume ?? 0.0).AppendLine()
            .Append("OrderBookBias = ").Append(ObiSnapshot?.OrderBookBias ?? "Not Set").AppendLine()
            .Append("BaseObiThreshold = ").Append(ObiSnapshot?.BaseObiThreshold ?? 0.0).AppendLine()
            .Append("AdjustedObiThreshold = ").Append(ObiSnapshot?.AdjustedObiThreshold ?? 0.0).AppendLine()
            .Append("MaxSpreadFrac = ").Append(ObiSnapshot?.MaxSpreadFrac ?? 0.0).AppendLine()
            .Append("AvgSpreadFrac = ").Append(ObiSnapshot?.AvgSpreadFrac ?? 0.0).AppendLine()
            .Append("TotalVolume = ").Append(ObiSnapshot?.TotalVolume ?? 0.0).AppendLine()
            .Append("SecType = ").Append(SecType).AppendLine()
            .Append($"CorrelationId = {CorrelationId}")
            .Append("Description = ").Append(Description).AppendLine();

            return result.ToString();
        }

        public static TradeAlert DeserializeTradeAlert(object json)
        {
            try
            {
                logger.Info($"Start Deserializing _tradeAlert Recieved @ {TimeHelper.EstNow}");
                TradeAlert tradeAlert = JsonConvert.DeserializeObject<TradeAlert>(json.ToString());
                logger.Info($"Complete Deserializing _tradeAlert {tradeAlert.Ticker} Recieved @ {TimeHelper.EstNow}");

                return tradeAlert;
            }
            catch (Exception ex)
            {
                logger.Error($"Error Deserializing _tradeAlert for {json.ToString()}. Exception:= {ex}");
                throw;
            }
        }

        public void RoundValues(int decimalPlcs = 4)
        {
            logger.Info($"_tradeAlert Values befor Rounding: \n" +
                $"Open: {Open}, High: {High}, Low: {Low}, Close: {Close}, ATR: {ATR}, RVOL: {RVOL}, " +
                $"VWAP: {VWAP}, LowerVWAP: {LowerVWAP}, UpperVWAP: {UpperVWAP}, EmaMid: {EmaMid}, " +
                $"EmaShort: {EmaShort}, Price: {Price}" );

            Open = Math.Round(Open, decimalPlcs);
            High = Math.Round(High, decimalPlcs);
            Low = Math.Round(Low, decimalPlcs);
            Close = Math.Round(Close, decimalPlcs);
            ATR = Math.Round(ATR, decimalPlcs);
            RVOL = Math.Round(RVOL, decimalPlcs);
            VWAP = Math.Round(VWAP, decimalPlcs);
            LowerVWAP = Math.Round(LowerVWAP, decimalPlcs);
            UpperVWAP = Math.Round(UpperVWAP, decimalPlcs);
            EmaMid = Math.Round(EmaMid, decimalPlcs);
            EmaShort = Math.Round(EmaShort, decimalPlcs);
            Price = Math.Round(Price, decimalPlcs);
            RSI = Math.Round(RSI, decimalPlcs);

            logger.Info($"_tradeAlert Values After Rounding: \n" +
                $"Open: {Open}, High: {High}, Low: {Low}, Close: {Close}, ATR: {ATR}, RVOL: {RVOL}, " +
                $"VWAP: {VWAP}, LowerVWAP: {LowerVWAP}, UpperVWAP: {UpperVWAP}, EmaMid: {EmaMid}, " +
                $"EmaShort: {EmaShort}, Price: {Price}");
        }

        public string GetMarketDataDetails()
        {
            string details = $"\n | MarketData For Symbol = {Symbol}, Price = {Price}, Close = {Close}, " +
                $"High = {High}, Low = {Low}, Open = {Open}, RSI = {RSI}, " +
                $"RVOL = {RVOL}, RSI = {RSI}, ATR = {ATR}, VWAP = {VWAP}, " +
                $"UpperVWAP = {UpperVWAP}, LowerVWAP = {LowerVWAP}, Volume = {Volume}, " +
                $"EmaShort = {EmaShort}, EmaMid = {EmaMid}, Time = {Time} == | ";

            return details;
        }
    }
}
