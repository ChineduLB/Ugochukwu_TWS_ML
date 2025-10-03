using log4net;
using Microsoft.Extensions.Logging;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.IndicatorsEval;
using Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.VwapEval;

namespace Ugochukwu_TWS_CS.ML.Services
{
    public interface IOfflineRuleFacade
    {
        TradeAlert BuildOfflineAlert(List<HistoricalData> window, BestBidOffer? bbo, OrderBookImbalanceResult? obi);
        (bool didFire, bool isLong) TryEvaluateRule(string ruleName, TradeAlert alert);
    }

    public sealed class OfflineRuleFacade : IOfflineRuleFacade
    {
        private readonly ILongVwapPatternEvaluator _longEval;
        private readonly IShortVwapPatternEvaluator _shortEval;
        private readonly IEntryL2Evaluator _l2;                       // <-- NEW
        private readonly ILog _log = LogManager.GetLogger(typeof(OfflineRuleFacade));

        public OfflineRuleFacade(ILongVwapPatternEvaluator longEval, IShortVwapPatternEvaluator shortEval, IEntryL2Evaluator l2)
        {
            _longEval = longEval;
            _shortEval = shortEval;
            _l2 = l2;                                                 // <-- NEW
        }

        public TradeAlert BuildOfflineAlert(List<HistoricalData> window, BestBidOffer? bbo, OrderBookImbalanceResult? obi)
        {
            if (window == null || window.Count < 5)
                throw new ArgumentException("window must contain 5 bars (oldest..newest)");

            var h4 = window[^1]; var h3 = window[^2]; var h2 = window[^3]; var h1 = window[^4]; var h0 = window[^5];

            RealTimeBar mk(HistoricalData h) => new RealTimeBar
            {
                Time = h.BarTime,
                Open = h.OpenPrice,
                High = h.HighPrice,
                Low = h.LowPrice,
                Close = h.ClosePrice,
                Volume = h.Volume,
                LastTradedPrice = h.LastTradedPrice > 0 ? h.LastTradedPrice : h.ClosePrice,
                VWAP = h.VWAP ?? h.ClosePrice,
                UpperVwapBand = h.UpperVwap,
                LowerVwapBand = h.LowerVwap,
                EmaShort = h.EmaShort,
                EmaMid = h.EmaMid,
                RSI = h.RSI,
                RVOL = h.RVOL,
                ATR = h.ATR,
                Bbo = bbo is null ? null : new BboQuote
                {
                    Bid = bbo.BestBidPrice,
                    Ask = bbo.BestAskPrice,
                    BidSize = bbo.BestBidSize,
                    AskSize = bbo.BestAskSize,
                    LastAskUpdate = bbo.Timestamp,
                    LastBidUpdate = bbo.Timestamp
                },
                ObiSnapshot = obi ?? new OrderBookImbalanceResult
                {
                    Imbalance = h.ObiImbalance,
                    TotalBidVolume = h.ObiTotalBidVolume,
                    TotalAskVolume = h.ObiTotalAskVolume,
                    OrderBookBias = h.OrderBookBias,
                    BaseObiThreshold = h.BaseObiThreshold,
                    AdjustedObiThreshold = h.AdjustedObiThreshold,
                    MaxSpreadFrac = h.MaxSpreadFrac,
                    AvgSpreadFrac = h.AvgSpreadFrac,
                    TotalVolume = h.TotalVolumeObi,
                    Timestamp = h.BarTime
                },
                ObiSnapshotTimestamp = obi?.Timestamp ?? h.ObiTimestampUtc
            };

            var bar0 = mk(h4); var bar1 = mk(h3); var bar2 = mk(h2); var bar3 = mk(h1); var bar4 = mk(h0);

            var alert = new TradeAlert
            {
                Ticker = h4.Symbol,
                Symbol = h4.Symbol,
                Open = h4.OpenPrice,
                High = h4.HighPrice,
                Low = h4.LowPrice,
                Close = h4.ClosePrice,
                Volume = h4.Volume,
                Price = h4.ClosePrice,
                VWAP = h4.VWAP ?? h4.ClosePrice,
                UpperVWAP = h4.UpperVwap,
                LowerVWAP = h4.LowerVwap,
                RSI = h4.RSI,
                RVOL = h4.RVOL,
                ATR = h4.ATR,
                EmaShort = h4.EmaShort,
                EmaMid = h4.EmaMid,
                Time = h4.BarTime.ToString(),
                BarTimeEt = new DateTimeOffset(h4.BarTime, TimeSpan.Zero),
                Bbo = bar0.Bbo,
                ObiSnapshot = bar0.ObiSnapshot,
                ObiSnapshotTimestamp = bar0.ObiSnapshotTimestamp,
                Bar0 = bar0,
                Bar1 = bar1,
                Bar2 = bar2,
                Bar3 = bar3,
                Bar4 = bar4,
                LastTradedPrice = h4.LastTradedPrice > 0 ? h4.LastTradedPrice : h4.ClosePrice   // <-- ensure set
            };

            if (alert.Bbo is null || alert.ObiSnapshot is null)
                _log.Debug($"BuildOfflineAlert: missing BBO/OBI for {alert.Symbol} {h4.BarTime}");

            return alert;
        }

        public (bool didFire, bool isLong) TryEvaluateRule(string ruleName, TradeAlert alert)
        {
            var longW = new LongPatternWeights();
            var shortW = new ShortPatternWeights();
            var L = _longEval.Evaluate(alert, longW).Flags;
            var S = _shortEval.Evaluate(alert, shortW).Flags;

            // ---------- Existing VWAP pattern rules ----------
            if (ruleName.Equals("LowerVWAPBounceLong", StringComparison.OrdinalIgnoreCase)) return (L.LowerVWAPBounceLong, true);
            if (ruleName.Equals("ConfirmedUpperVWAPBreakout", StringComparison.OrdinalIgnoreCase)) return (L.ConfirmedUpperVWAPBreakout, true);
            if (ruleName.Equals("VWAPLowerBandReclaim", StringComparison.OrdinalIgnoreCase)) return (L.VWAPLowerBandReclaim, true);
            if (ruleName.Equals("UpperVWAPContinuationBounce", StringComparison.OrdinalIgnoreCase)) return (L.UpperVWAPContinuationBounce, true);
            if (ruleName.Equals("VWAPReclaimAfterBreakdown", StringComparison.OrdinalIgnoreCase)) return (L.VWAPReclaimAfterBreakdown, true);
            if (ruleName.Equals("UpperVWAPRejectionTrapLong", StringComparison.OrdinalIgnoreCase)) return (L.UpperVWAPRejectionTrapLong, true);
            if (ruleName.Equals("RetraceToVWAPFromBelow", StringComparison.OrdinalIgnoreCase)) return (L.RetraceToVWAPFromBelow, true);
            if (ruleName.Equals("LowerVWAPBearTrapShort", StringComparison.OrdinalIgnoreCase)) return (L.LowerVWAPBearTrapShort, true);

            if (ruleName.Equals("UpperVWAPRejectionShort", StringComparison.OrdinalIgnoreCase)) return (S.UpperVWAPRejectionShort, false);
            if (ruleName.Equals("ConfirmedLowerVWAPBreakdown", StringComparison.OrdinalIgnoreCase)) return (S.ConfirmedLowerVWAPBreakdown, false);
            if (ruleName.Equals("VWAPUpperBandRejection", StringComparison.OrdinalIgnoreCase)) return (S.VWAPUpperBandRejection, false);
            if (ruleName.Equals("LowerVWAPContinuationDrop", StringComparison.OrdinalIgnoreCase)) return (S.LowerVWAPContinuationDrop, false);
            if (ruleName.Equals("VWAPBreakdownAfterReclaim", StringComparison.OrdinalIgnoreCase)) return (S.VWAPBreakdownAfterReclaim, false);
            if (ruleName.Equals("LowerVWAPRejectionTrapShort", StringComparison.OrdinalIgnoreCase)) return (S.LowerVWAPRejectionTrapShort, false);
            if (ruleName.Equals("RetraceToVWAPFromAbove", StringComparison.OrdinalIgnoreCase)) return (S.RetraceToVWAPFromAbove, false);
            if (ruleName.Equals("LowerVWAPBearTrapShort", StringComparison.OrdinalIgnoreCase)) return (S.LowerVWAPBearTrapShort, false);


            var cfg = TradedSymbolConfig.GetSymbolProfile(alert.Symbol);
            double indScoreThreshold = cfg.IndicatorEvalScoreThreshold; // 0.50

            // ---------- NEW: indicator-only rules ----------
            if (ruleName.Equals("ValidateIndicatorsLong", StringComparison.OrdinalIgnoreCase))
            {
                var result = IndicatorValuator.ValidateIndicatorsLong(alert).OverallOk ||
                    IndicatorValuator.ValidateIndicatorsLong(alert).Score > indScoreThreshold;

                return (result, true);
            }

            if (ruleName.Equals("ValidateIndicatorsShort", StringComparison.OrdinalIgnoreCase))
            {
                var result = IndicatorValuator.ValidateIndicatorsShort(alert).OverallOk ||
                    IndicatorValuator.ValidateIndicatorsShort(alert).Score > indScoreThreshold;
                return (result, false);
            }


            // ---------- NEW: L2 rules (uses last traded price + market hours) ----------
            if (ruleName.Equals("EvaluateLongEntryL2", StringComparison.OrdinalIgnoreCase))
                return (_l2.EvaluateLong(alert, alert.LastTradedPrice, MarketClock.IsOutSideTradingHours()), true);

            if (ruleName.Equals("EvaluateShortEntryL2", StringComparison.OrdinalIgnoreCase))
                return (_l2.EvaluateShort(alert, alert.LastTradedPrice, MarketClock.IsOutSideTradingHours()), false);

            _log.Warn($"Unknown ruleName: {ruleName}");
            return (false, false);
        }
    }
}
