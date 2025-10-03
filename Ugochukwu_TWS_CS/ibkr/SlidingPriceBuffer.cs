using log4net;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Security.AccessControl;
using System.Text;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr
{
    public class SlidingPriceBuffer : IEnumerable<HLOCV>
    {
        private readonly Queue<HLOCV> hlocvQueue;
        private readonly int periodCount = 28;
        private static ILog logger = LogManager.GetLogger(typeof(SlidingPriceBuffer));

        public SlidingPriceBuffer()
        {
            hlocvQueue = new Queue<HLOCV>(periodCount);
        }

        public void Add(HLOCV item)
        {
            if (hlocvQueue.Count == periodCount)
                hlocvQueue.Dequeue();
            hlocvQueue.Enqueue(item);
        }


        /// <summary>
        /// Checks for increasing Volume
        /// </summary>
        /// <returns></returns>
        public bool VolumeIsIncreasing()
        {
            if(hlocvQueue.Count < periodCount)
                return false;

            bool volumeIncreasing = false;
            var prevVol = 0.0;
            foreach(var item in  hlocvQueue)
            {
                if(prevVol == 0)
                {
                    prevVol = item.Volume; 
                    continue;
                }
                else if (item.Volume > prevVol)
                    volumeIncreasing = true;

                prevVol = item.Volume;
            }

            return volumeIncreasing;
        }

        /// <summary>
        /// Checks for increasing / Decreasing Price
        /// </summary>
        /// <returns></returns>
        public bool PriceIsIncreasing()
        {
            if (hlocvQueue.Count < periodCount)
                return false;

            bool priceIncreasing = false;
            var prevPrice = 0.0;
            foreach (var item in hlocvQueue)
            {
                if (prevPrice == 0.0)
                {
                    prevPrice = item.Close;
                    continue;
                }
                else if (item.Close > prevPrice)
                    priceIncreasing = true;

                prevPrice = item.Close;
            }

            return priceIncreasing;
        }

        public IEnumerator<HLOCV> GetEnumerator()
        {
            return hlocvQueue.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        public double FindLastClose(TradeAlert tradeAlert)
        {
            return FindLastClose(tradeAlert.Bias);
        }

        /// <summary>
        /// Get Last HLOCV EntryOrder
        /// </summary>
        /// <returns></returns>
        public HLOCV GetLastHLOCV()
        {
            return hlocvQueue.Last<HLOCV>();
        }

        public int ItemsCount
        {
            get { return hlocvQueue.Count; }
        }


        


        

        public double FindLastClose(string bias)
        {
            // return the lowest price for shorts, highest price for longs
            // bullish candle close is always higher than open, reverse is true for bearish candles

            HLOCV maxHloc = new HLOCV();
            if (hlocvQueue.Count == 0)
            {
                return maxHloc.Close;
            }

            HLOCV lastHloc = hlocvQueue.Last<HLOCV>();

            if (bias == Model.Constants.BUY)
            {
                if (lastHloc.CandleStickType == CandleType.Bullish)
                    return lastHloc.Close;
                else
                    return lastHloc.Open;
            }
            else // Bias is Sell
            {
                if (lastHloc.CandleStickType == CandleType.Bullish)
                    return lastHloc.Open;
                else
                    return lastHloc.Close;
            }
        }

        public bool AllCandlesBearish()
        {
            return hlocvQueue.All(x => x.CandleStickType == CandleType.Bearish);
        }

        public bool AllCandlesBullish()
        {
            return hlocvQueue.All(x => x.CandleStickType == CandleType.Bullish);
        }

        public HLOCV FindMaxHlocClose()
        {
            HLOCV maxHloc = new HLOCV();
            if (hlocvQueue.Count == 0)
            {
                return maxHloc;
            }

            double maxHlocClose = double.MinValue;
            foreach (HLOCV hLOC in hlocvQueue)
            {
                // for Bullish Candles, close is GreaterThan Open, for Bearish Candles, reverse is the case
                double close = hLOC.CandleStickType == CandleType.Bullish ? hLOC.Close : hLOC.Open;
                if (close > maxHlocClose)
                {
                    maxHlocClose = close;
                    maxHloc = hLOC;
                }
            }
            return maxHloc;
        }

        public HLOCV FindMinHlocClose()
        {
            HLOCV minHloc = new HLOCV();
            if (hlocvQueue.Count == 0)
            {
                return minHloc;
            }

            double minHlocClose = double.MaxValue;
            foreach (HLOCV hLOC in hlocvQueue)
            {
                // for Bullish Candles, close is GreaterThan Open, for Bearish Candles, reverse is the case
                double close = hLOC.CandleStickType == CandleType.Bullish ? hLOC.Open : hLOC.Close;
                if (close < minHlocClose)
                {
                    minHlocClose = close;
                    minHloc = hLOC;
                }
            }
            return minHloc;
        }

        public string GetCandleTypesDescr()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("Candles In List Description").AppendLine();
            int ctr = 1;
            foreach (HLOCV hLOC in hlocvQueue)
            {
                sb.Append($"{ctr}: {hLOC.CandleStickType.ToString()}").AppendLine();
                ctr++;
            }
            return sb.ToString();
        }

        public List<HLOCV> LastTwoElements()
        {
            var lastTwoElements = hlocvQueue.Reverse().Take(2).ToList();
            logger.Info("Last two elements using LINQ: " + string.Join(", ", lastTwoElements));

            return lastTwoElements;
        }
        

    }

    /// <summary>
    /// Holds the High, Low, Open, Close and Volume values for any given Time Frame
    /// </summary>
    public class HLOCV
    {

        /// <summary>
        /// Holds the High, Low, Open, Close and Volume values for any given Time Frame
        /// </summary>
        public HLOCV()
        {
        }

        public double High { get; set; }
        public double Low { get; set; }
        public double Open { get; set; }
        public double Close { get; set; }
        public double Volume { get; set; }
        public CandleType CandleStickType { get; set; }

        public HLOCV(double high, double low, double open, double close, double volume)
        {
            High = high;
            Low = low;
            Open = open;
            Close = close;
            Volume = volume;

            if (Open < Close)
                CandleStickType = CandleType.Bullish;
            else if (Open > Close)
                CandleStickType = CandleType.Bearish;
            else
                CandleStickType = CandleType.None;

        }

        public override string ToString()
        {
            StringBuilder result = new StringBuilder();
            result.Append($"High: {High}, ")
                .Append($"Low: {Low}, ")
                .Append($"Open: {Open}, ")
                .Append($"Close: {Close}, ");
            return result.ToString();
        }

        public int CompareTo(HLOCV? other)
        {
            return this.Close.CompareTo(other.Close);
        }
    }
}
