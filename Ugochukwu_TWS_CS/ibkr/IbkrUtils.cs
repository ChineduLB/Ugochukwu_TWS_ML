using log4net;
using System.Diagnostics;
using System.Text;
using Ugochukwu_TWS_CS.Controllers;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr
{


    public class IbkrUtils
    {
        private static ILog logger = LogManager.GetLogger(typeof(IbkrUtils));

        public static Dictionary<string, string> SymbolsMap = new Dictionary<string, string>() { 
            { "EURUSD", "EUR.USD" }, 
            { "GBPUSD", "GBP.USD" },
            { "USDJPY", "USD.JPY" }
        };
        public static Dictionary<string, double> FeesMap = new Dictionary<string, double>() { 
            { "EURUSD", 2.5 }, 
            { "GBPUSD", 2.5 },
            { "USDJPY", 2.5 },
            { "MARA", 2.5 },
            { "BBBY", 2.5 }
        };

        public static double GetFee(string ticker)
        {
            // Moved this functionality to the _tradeAlert object of easy omboarding
            try
            {
                return FeesMap[ticker];
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                return 2.5;
            }
        }

        


        public TradeAlert CreatAlertFromRTHOpenOrder(OrderDetail openOrder)
        {
            TradeAlert tradeAlert = new TradeAlert();
            tradeAlert.Ticker = openOrder.Ticker;
            tradeAlert.Ticker = openOrder.Ticker;
            tradeAlert.Exchange = openOrder.Exchange; // "SMART";
            tradeAlert.SecType = openOrder.SecType; // "STK";
            tradeAlert.Currency = "USD";
            Console.WriteLine(string.Format("Start Create Replacement for RTH order with OutsideRTH Order for {0}", tradeAlert.Ticker   ));


            tradeAlert.Bias = openOrder.Action;
            tradeAlert.TotalQuantity = (double)openOrder.TotalQty;
            tradeAlert.Price = openOrder.TrailStopPrice;
            return tradeAlert;
        }

        public static void LogCurrentCallStack(string context = "")
        {
            var stackTrace = new StackTrace(fNeedFileInfo: true); // includes current method
            logger.Warn($"Call Stack Log [{context}]:");
            var sb = new StringBuilder();
            foreach (var frame in stackTrace.GetFrames())
            {
                var method = frame.GetMethod();
                var fileName = frame.GetFileName();
                var lineNumber = frame.GetFileLineNumber();

                sb.AppendLine($" - {method?.DeclaringType?.FullName}.{method?.Name} in {fileName}:{lineNumber}");
            }
            logger.Warn(sb.ToString());
        }

        public static double GetAverageAtr(TradeAlert alert)
        {
            ValidateAtrExists(alert);
            var bars = new[] { alert.Bar0, alert.Bar1, alert.Bar2, alert.Bar3, alert.Bar4, alert.Bar5, alert.Bar6, alert.Bar7, alert.Bar8, alert.Bar9 };
            return bars.Average(b => b.ATR);
        }

        public static void ValidateAtrExists(TradeAlert alert)
        {
            var bars = new[] { alert.Bar0, alert.Bar1, alert.Bar2, alert.Bar3, alert.Bar4, alert.Bar5, alert.Bar6, alert.Bar7, alert.Bar8, alert.Bar9 };

            for (int i = 0; i < bars.Length; i++)
            {
                if (bars[i] == null)
                    throw new InvalidOperationException($"RealTimeBar{i} is null for symbol: {alert.Symbol}");

                if (bars[i].ATR == 0.0)
                    throw new InvalidOperationException($"ATR is missing (0.0) in RealTimeBar{i} for symbol: {alert.Symbol}");
            }
        }

    }
}
