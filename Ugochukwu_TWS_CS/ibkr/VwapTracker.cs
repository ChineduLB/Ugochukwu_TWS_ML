using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.Spreadsheet;
using log4net;
using System.Collections.Concurrent;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Ugochukwu_TWS_CS.ibkr
{
    public class VwapTracker
    {
        private readonly int _maxBars = 10;
        private readonly ConcurrentDictionary<string, Queue<RealTimeBar>> _bars = new();
        private static ILog logger = LogManager.GetLogger(typeof(VwapTracker));

        /// <summary>
        /// Add Bar from Trading View, called from controller on Alet recieved
        /// </summary>
        /// <param name="symbol"></param>
        /// <param name="bar"></param>
        public void AddTradingViewBar(TradeAlert tradeAlert)
        {
            var symbol = tradeAlert.Ticker;
            var bar = new RealTimeBar
            {
                ReqId = TimeHelper.EstNow.Ticks,
                Time = TimeHelper.EstNow,
                Open = tradeAlert.Open,
                High = tradeAlert.High,
                Low = tradeAlert.Low,
                Close = tradeAlert.Close,
                Price = tradeAlert.Price,
                Volume = tradeAlert.Volume,
                VWAP = tradeAlert.VWAP,
                LowerVwapBand = tradeAlert.LowerVWAP,
                UpperVwapBand = tradeAlert.UpperVWAP,
                EmaShort = tradeAlert.EmaShort,
                EmaMid = tradeAlert.EmaMid,
                RVOL = tradeAlert.RVOL,
                RSI = tradeAlert.RSI,
                ATR = tradeAlert.ATR,
                Symbol = tradeAlert.Symbol,
                TotalQuantity = tradeAlert.TotalQuantity,
                Action = tradeAlert.Bias,
                Bbo = tradeAlert.Bbo,
                ObiSnapshot = tradeAlert.ObiSnapshot,
                ObiSnapshotTimestamp = tradeAlert.ObiSnapshotTimestamp,

            };


            var queue = _bars.GetOrAdd(symbol, _ => new Queue<RealTimeBar>());

            lock (queue)
            {
                if (queue.Count >= _maxBars)
                    queue.Dequeue();

                queue.Enqueue(bar);
            }
        }

        public List<RealTimeBar> GetRecentBars(string symbol)
        {
            return _bars.TryGetValue(symbol, out var queue) ? queue.ToList() : new List<RealTimeBar>();
        }



       
    }
}
