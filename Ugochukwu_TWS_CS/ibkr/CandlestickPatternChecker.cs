using log4net;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr
{
    public class CandlestickPatternChecker
    {
        private static ILog logger = LogManager.GetLogger(typeof(CandlestickPatternChecker));
        public bool IsBullishEngulfing(TradeAlert tradeAlert)
        {
            if( (tradeAlert.Bar1.Close < tradeAlert.Bar1.Open) 
                && (tradeAlert.Close > tradeAlert.Open) 
                && (tradeAlert.Close > tradeAlert.Bar1.Open) 
                && (tradeAlert.Open < tradeAlert.Bar1.Close))
            {
                logger.Info("IsBullishEngulfing == True");
                return true;
            }
            logger.Info("IsBullishEngulfing == False");
            return false;
        }

        public bool IsBearishEngulfing(TradeAlert tradeAlert)
        {
            if ((tradeAlert.Bar1.Close > tradeAlert.Bar1.Open)
                && (tradeAlert.Close < tradeAlert.Open)
                && (tradeAlert.Close < tradeAlert.Bar1.Open)
                && (tradeAlert.Open > tradeAlert.Bar1.Close))
            {
                logger.Info("IsBearishEngulfing == True");
                return true;
            }
            logger.Info("IsBearishEngulfing == False");
            return false;
        }

        public bool IsHammer(RealTimeBar bar)
        {
            var result = bar.Close > bar.Open
                && (bar.Close - bar.Open) / (bar.High - bar.Low + 1e-6) > Model.Constants.MinBodyRatio;

            logger.Info($"_IsHammer = {result}, bar.Close: {bar.Close}, bar.Open: {bar.Open}, bar.High: {bar.High}, " +
                $"bar.Low: {bar.Low}, MinBodyRatio: {Model.Constants.MinBodyRatio}, ");

            return result;
        }

        public bool IsInvertedHammer(RealTimeBar bar)
        {
            var result = bar.Open > bar.Close
                && (bar.Open - bar.Close) / (bar.High - bar.Low + 1e-6) > Model.Constants.MinBodyRatio;

            logger.Info($"_IsInvertedHammer = {result}, bar.Close: {bar.Close}, bar.Open: {bar.Open}, bar.High: {bar.High}, " +
               $"bar.Low: {bar.Low}, MinBodyRatio: {Model.Constants.MinBodyRatio}, ");

            return result;
        }
    }

}
