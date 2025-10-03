using Ugochukwu_TWS_CS.ML.Training.Models;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ML.Services
{

    using Ugochukwu_TWS_CS.ML.Training.Models;
    using Ugochukwu_TWS_CS.Model;

    public static class MlFeatureMapper
    {
        private static readonly TimeSpan OpenEst = new(9, 30, 0);
        private static readonly TimeSpan CloseEst = new(16, 0, 0);

        public static LabelRow FromAlert(TradeAlert a, string ruleName)
        {
            // All DB/alerts are EST in your system
            var bt = a.Bar0?.Time ?? a.BarTimeEt.DateTime; // fallback to BarTimeEt if Bar0 is null
            if (bt == default) bt = DateTime.Parse(a.Time);   // last resort (string Time from alert)

            var t = bt.TimeOfDay;
            var mins = (float)Math.Clamp((t - OpenEst).TotalMinutes, 0, (CloseEst - OpenEst).TotalMinutes);

            // Live spread proxy: use BBO's SpreadFraction if available, else 0
            var bboSpreadFrac = a.Bbo?.SpreadFraction ?? 0.0;

            // OBI bias → -1/0/+1
            var obiBias = a.ObiSnapshot?.OrderBookBias switch
            {
                Constants.BUY => 1f,
                Constants.SELL => -1f,
                _ => 0f
            };

            // Last price fallback
            var ltp = (a.LastTradedPrice > 0 ? a.LastTradedPrice : a.Close);

            return new LabelRow
            {
                RuleName = ruleName,
                Symbol = a.Symbol,
                BarTime = bt,                      // EST

                VWAP = (float)a.VWAP,
                UpperVwap = (float)a.UpperVWAP,
                LowerVwap = (float)a.LowerVWAP,
                EmaShort = (float)a.EmaShort,
                EmaMid = (float)a.EmaMid,
                RSI = (float)a.RSI,
                ATR = (float)a.ATR,
                RVOL = (float)a.RVOL,

                HasBbo = a.Bbo is null ? 0f : 1f,
                RealSpreadFraction = (float)bboSpreadFrac, // runtime proxy
                SpreadFraction_Final = (float)bboSpreadFrac, // runtime proxy
                ObiBias1 = obiBias,
                ObiImbalance = (float)(a.ObiSnapshot?.Imbalance ?? 0.0),
                LastTradedPrice = (float)ltp,

                MinutesSinceOpen = mins
            };
        }
    }
}
