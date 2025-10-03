using log4net;
using System.Collections.Concurrent;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr
{
    public enum TrendState
    {
        Neutral,
        BullishReversal,
        BearishReversal,
        BullishContinuation,
        BearishContinuation
    }

    public class EntryTrendAnalyzer
    {
        private static ILog logger = LogManager.GetLogger(typeof(TradeAlert));
        private const int ConfirmationBars = 3;
        private ConcurrentDictionary<string, TrendState> _symbolTrendState { get; set; }


        public EntryTrendAnalyzer(ConcurrentDictionary<string, TrendState> symbolTrendState)
        {
            _symbolTrendState = symbolTrendState;
        }

        public TrendState CheckBullishTrend(string symbol, TradeAlert alert)
        {
            var bars = new[] { alert.Bar0, alert.Bar1, alert.Bar2, alert.Bar3, alert.Bar4 }
                .Where(b => b != null)
                .Take(ConfirmationBars)
                .Reverse() // Convert to oldest → newest
                .ToList();

            if (bars.Count < ConfirmationBars)
                return TrendState.Neutral;

            var currentState = _symbolTrendState.GetOrAdd(symbol, TrendState.Neutral);

            if (IsBearishReversalConfirmed(bars, alert) && currentState != TrendState.BearishReversal)
            {
                _symbolTrendState[symbol] = TrendState.BullishReversal;
                LogAlert(symbol, "Bearish Trend Reversal (Confirmed)");
                return TrendState.BullishReversal;
            }
            else if (IsBullishContinuation(alert) && currentState == TrendState.BullishReversal)
            {
                _symbolTrendState[symbol] = TrendState.BullishContinuation;
                LogAlert(symbol, "Bullish Trend Continuation");
                return TrendState.BullishContinuation;
            }
            else if (currentState != TrendState.Neutral && !AlertConditionsHold(alert))
            {
                _symbolTrendState[symbol] = TrendState.Neutral;
                return TrendState.Neutral;
            }

            return TrendState.Neutral;
        }

        public TrendState CheckBearishTrend(string symbol, TradeAlert alert)
        {
            var bars = new[] { alert.Bar0, alert.Bar1, alert.Bar2, alert.Bar3, alert.Bar4 }
                .Where(b => b != null)
                .Take(ConfirmationBars)
                .Reverse() // Convert to oldest → newest
                .ToList();

            if (bars.Count < ConfirmationBars)
                return TrendState.Neutral;

            var currentState = _symbolTrendState.GetOrAdd(symbol, TrendState.Neutral);

            if (IsBullishReversalConfirmed(bars, alert) && currentState != TrendState.BullishReversal)
            {
                _symbolTrendState[symbol] = TrendState.BearishReversal;
                LogAlert(symbol, "Bullish Trend Reversal (Confirmed)");
                return TrendState.BearishReversal;
            }
            else if (IsBearishContinuation(alert) && currentState == TrendState.BearishReversal)
            {
                _symbolTrendState[symbol] = TrendState.BearishContinuation;
                LogAlert(symbol, "Bearish Trend Continuation");
                return TrendState.BearishContinuation;
            }
            else if (currentState != TrendState.Neutral && !AlertConditionsHold(alert))
            {
                _symbolTrendState[symbol] = TrendState.Neutral;
                return TrendState.Neutral;
            }

            LogAlert(symbol, "Trend SymbolState is Neutral");
            return TrendState.Neutral;
        }

        private bool IsBullishReversalConfirmed(List<RealTimeBar> bars, TradeAlert alert)
        {
            for (int i = 1; i < bars.Count; i++)
            {
                if (bars[i].Close <= bars[i - 1].Close) return false;
                if (bars[i].Low <= bars[i - 1].Low) return false;
            }

            return
                alert.RSI > 35 &&
                alert.EmaShort > alert.EmaMid &&
                alert.RVOL > 1.5 &&
                alert.Close > alert.VWAP;
        }

        private bool IsBearishReversalConfirmed(List<RealTimeBar> bars, TradeAlert alert)
        {
            for (int i = 1; i < bars.Count; i++)
            {
                if (bars[i].Close >= bars[i - 1].Close) return false;
                if (bars[i].High >= bars[i - 1].High) return false;
            }

            return
                alert.RSI < 65 &&
                alert.EmaShort < alert.EmaMid &&
                alert.RVOL > 1.5 &&
                alert.Close < alert.VWAP;
        }

        private bool IsBullishContinuation(TradeAlert alert) =>
            alert.Close > alert.EmaShort &&
            alert.EmaShort > alert.EmaMid &&
            alert.RSI > 50 &&
            alert.RVOL > 1.2 &&
            alert.Close > alert.VWAP;

        private bool IsBearishContinuation(TradeAlert alert) =>
            alert.Close < alert.EmaShort &&
            alert.EmaShort < alert.EmaMid &&
            alert.RSI < 50 &&
            alert.RVOL > 1.2 &&
            alert.Close < alert.VWAP;

        private bool AlertConditionsHold(TradeAlert alert) =>
            alert.RSI is > 35 and < 65 &&
            alert.RVOL > 1.0;

        private void LogAlert(string symbol, string message)
        {
            logger.Info($"[{TimeHelper.EstNow}] {symbol}: {message}");
            // Optional: push to DB, SignalR, webhook, etc.
        }

        public string GetMsgForTrendState(TrendState trendState)
        {
            switch (trendState)
            {
                case TrendState.Neutral:
                    return "Trend SymbolState Neutral";
                case TrendState.BullishReversal:
                    return "Bullish Trend Reversal (Confirmed)";
                case TrendState.BullishContinuation:
                    return "Bullish Trend Continuation";
                case TrendState.BearishReversal:
                    return "Bearish Trend Reversal (Confirmed)";
                case TrendState.BearishContinuation:
                    return "Bearish Trend Continuation";
                default:
                    return "Trend SymbolState Neutral";
            }
        }
    }

}
