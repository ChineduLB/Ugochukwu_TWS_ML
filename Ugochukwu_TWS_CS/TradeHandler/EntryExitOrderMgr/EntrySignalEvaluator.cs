using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.Office2013.Drawing.ChartStyle;
using log4net;
using System.Collections.Concurrent;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.IndicatorsEval;
using Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.VwapEval;
using Ugochukwu_TWS_CS.TradeHandler.OrderManager;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr
{
    public sealed class EntrySignalEvaluator
    {
        private static readonly ILog logger = LogManager.GetLogger(typeof(EntrySignalEvaluator));

        // simple consecutive-concPass counters
        private sealed class RollingCounter { public int Count; public DateTime LastTs; }
        private readonly ConcurrentDictionary<string, RollingCounter> _longHist = new();
        private readonly ConcurrentDictionary<string, RollingCounter> _shortHist = new();

        private readonly L2UpdateCache _l2Cache;

        // LONG fields...
        private readonly ILongSignalCombiner _longCombiner;
        private readonly LongMixWeights _longMixWeights;
        private readonly ILongVwapPatternEvaluator _longPatterns;

        // SHORT fields
        private readonly IShortVwapPatternEvaluator _shortPatterns;
        private readonly IShortSignalCombiner _shortCombiner;
        private ShortMixWeights _shortMixWeights;
        private readonly StopLossManager _stopLossManager;

        // Enable / Disable Pattern eval / Indicaators Eval for symbols in IndicatorSymbols
        bool _enablePatterns = true;    // flip for A/Bool01 tests if needed
        bool _enableIndicators = true; // flip for A/Bool01 tests if needed

        // Add near top of EntrySignalEvaluator
        private static readonly TimeSpan L2OfflineHorizon = TimeSpan.FromDays(60);
        private readonly IMlScorer _mlScorer;


        public EntrySignalEvaluator(ILongVwapPatternEvaluator longPatterns, IShortVwapPatternEvaluator shortPatterns,
            L2UpdateCache l2Cache, StopLossManager stopLossManager, IMlScorer mlScorer)
        {
            _l2Cache = l2Cache;
            _stopLossManager = stopLossManager;
            _mlScorer = mlScorer;
            _longPatterns = longPatterns;
            _shortPatterns = shortPatterns;


            // Defaults; if you later want config, you can swap to IOptionsMonitor<LongMixWeights>
            _longMixWeights = new LongMixWeights { PatternBlend = 0.20, PassThreshold = 0.67 };
            _shortMixWeights = new ShortMixWeights { PatternBlend = 0.20, PassThreshold = 0.67 };

            // Build combiner here; wire our indicators method as alert delegate
            _longCombiner = new LongSignalCombiner(patterns: _longPatterns, indicatorsEval: IndicatorValuator.ValidateIndicatorsLong);
            _shortCombiner = new ShortSignalCombiner(_shortPatterns, IndicatorValuator.ValidateIndicatorsShort);
        }

        // ---- EvaluateLongEntryL2 for L2 subscribed and EvaluateLongEntryIndicatorsOnly for  indicators-only ----
        public CombinedSignalResult EvaluateLongEntry(TradeAlert alert, double last, bool isExtended)
        {
            if (TradedSymbolConfig.UsesL2(alert.Symbol))
            {
                // your existing L2 (BBO/OBI) path remains unchanged
                return EvaluateLongEntryL2(alert, last, isExtended);
            }

            return _longCombiner.Evaluate(alert, _enablePatterns, _enableIndicators, _longMixWeights);
        }

        // ---- EvaluateShortEntryL2 for L2 subscribed and EvaluateShortEntryIndicatorsOnly for  indicators-only ----
        public CombinedSignalResult EvaluateShortEntry(TradeAlert alert, double last, bool isExtended)
        {
            if (UsesL2(alert.Symbol))
            {
                return EvaluateShortEntryL2(alert, last, isExtended);
            }


            return _shortCombiner.Evaluate(alert, _enablePatterns, _enableIndicators, _shortMixWeights);
        }

        public CombinedSignalResult EvaluateLongEntryL2(TradeAlert alert, double lastTradedPrice, bool isExtHrs)
        {
            string symbol = alert.Symbol;

            // ---------- LAX MODE ----------
            // Offline labeling → we want to generate as many candidate positives as we can
            // while still enforcing basic microstructure sanity.
            var symCfg = TradedSymbolConfig.GetSymbolProfile(symbol);
            bool laxMode = symCfg.LaxModeForMl;

            // Skip all GreaterThan 60 days for Offline Eval - used for ML Training
            // We don't have data greater 60 for BBO/OBI as of 9/30/2025
            if (laxMode && IsOlderThanL2Horizon(alert))
                return CombinedSignalResult.Fail($"EvaluateLongEntryL2 L2 skipped (offline>60d) {symbol}");


            if (!laxMode && _l2Cache.IsStale(symbol, TimeSpan.FromSeconds(3)))
                return CombinedSignalResult.Fail($"EvaluateLongEntryL2 skipped (Stale L2) {symbol}");

            var cfg = TradedSymbolConfig.GetSymbolProfile(symbol);
            var tier = TradedSymbolConfig.GetLiquidityTier(symbol);

            // 1) OBI (book if present)
            var (obiEval, obiDetail) = _l2Cache.GetObiImbalanceDetails(
                posType: PositionType.Long, alert: alert, isExtendedHours: isExtHrs);

            // 2) BBO confirmation
            var (bboEval, bboDetail) = BboValidator.IsBboConfirmingLong(alert, lastTradedPrice, obiDetail, _l2Cache);

            // 3) Spread gate: RELAXED → use the cap directly (no extra 0.75x tightening)
            var bbo = BestBidOffer.FromBboQuote(alert.Bbo);
            double ask = bbo?.BestAskPrice ?? 0;
            double bid = bbo?.BestBidPrice ?? 0;
            double mid = (ask + bid) * 0.5;
            double topSpreadFrac = (ask > 0 && bid > 0 && mid > 0) ? Math.Max(0.0, (ask - bid) / mid) : double.PositiveInfinity;
            double maxAllowedSpreadFrac = SpreadPolicy.GetMaxAllowedSpreadFraction(symbol, lastTradedPrice, alert.ATR, isExtHrs);
            bool spreadOk = topSpreadFrac <= maxAllowedSpreadFrac;

            // 4) Microstructure extras (RELAXED):
            //    - Size dominance & floors are OPTIONAL in lax mode
            bool dominanceOk = !symCfg.EnableBboSizeDominance
                || bbo!.BestBidSize >= symCfg.DominanceRatio * bbo!.BestAskSize;

            bool minSizeOk = true;
            if (symCfg.EnableMinSizeFloors && symCfg.MinSizeByTier.TryGetValue(tier, out var minL1))
                minSizeOk = bbo!.BestBidSize >= minL1;

            bool liftingAsk = bboDetail?.LiftingAsk ?? (lastTradedPrice >= (ask - (double)cfg.SymbolMinTicks));
            bool microOk = spreadOk && (laxMode ? true : (dominanceOk && minSizeOk && liftingAsk));

            // 5) Adaptive OBI threshold (RELAXED):
            //    - Use computed threshold, then soften it (60%)
            double baseObiThr = _l2Cache.GetObiThreshold(symbol, lastTradedPrice, alert.ATR, alert.RVOL);
            double obiThr = laxMode ? baseObiThr * 0.60 : baseObiThr;
            bool obiBiasBuy = obiDetail?.OrderBookBias == Model.Constants.BUY;
            double obiVal = obiDetail?.Imbalance ?? 0.0;
            bool obiStrong = obiBiasBuy && (obiVal >= obiThr);

            // 6) Context (RELAXED): treat as *helpers*, not hard gates
            bool rsiOk = alert.RSI >= (cfg.RsiLongMin - (laxMode ? 5.0 : 0.0));      // allow slightly lower RSI in lax
            bool rvolOk = alert.RVOL >= Math.Max(0.8, cfg.MinRvol - (laxMode ? 0.2 : 0.0)); // allow slightly lower RVOL in lax
            bool vwapOk = alert.VWAP > 0 && alert.Close >= alert.VWAP;
            bool emaOk = alert.EmaShort >= alert.EmaMid;
            bool structureSoftOk = vwapOk || emaOk;   // either is fine in lax mode
            bool priceOk = !symCfg.EnablePriceActionAlignment || PriceAlignedLong(alert, lastTradedPrice, bbo!);

            // 7) Pass logic (RELAXED):
            //    - Primary: OBI or BBO passes, with sane spread
            //    - If one is missing/noisy, allow the other + soft context
            bool primaryOk =
                (obiStrong && microOk) ||
                (bboEval.Passed && spreadOk);

            // If primary didn't pass, allow a softer context combo in lax mode
            if (!primaryOk && laxMode)
                primaryOk = (obiBiasBuy || bboDetail?.LiftingAsk == true) && spreadOk;

            bool contextOk = (rsiOk && rvolOk && structureSoftOk && priceOk) || (laxMode && spreadOk);

            bool basePass = primaryOk && contextOk;

            // 8) Override: if BOTH OBI and BBO pass, always pass (great training examples)
            bool strongOverride = obiEval.Passed && bboEval.Passed && spreadOk;

            bool finalPass = basePass || strongOverride;

            // 9) Consecutive pass (optional)
            bool concPass = finalPass;
            if (symCfg.RequireConsecutivePasses)
                concPass = UpdateAndCheckConsecutive(_longHist, symbol, finalPass, symCfg.ConsecutivePassesRequired);

            // === ML GATE (Short) ===
            var ml = _mlScorer.Score(alert, "EvaluateLongEntryL2", isLongContext: true);
            bool allPassed = concPass && ml.Pass;
            string mlDetail = ml.Detail;

            string msg =
                $"EvaluateLongEntryL2(LAX={laxMode}): sym={symbol} -> finalPass:{finalPass}, concPass:{concPass}, " +
                $"primaryOk:{primaryOk}, contextOk:{contextOk}, strongOverride:{strongOverride} | " +
                $" ===>  ML Scorer Details: {mlDetail}  <=== | " +
                $"OBI[imb:{obiVal:F3} thr:{obiThr:F3} biasBuy:{obiBiasBuy}] obiEval:{obiEval.Passed} | " +
                $"BBO[Passed:{bboEval.Passed} LiftAsk:{liftingAsk}] spreadOk:{spreadOk} topSpread:{topSpreadFrac:P2} cap:{maxAllowedSpreadFrac:P2} | " +
                $"RSI:{alert.RSI:F1} RVOL:{alert.RVOL:F2} vwapOk:{vwapOk} emaOk:{emaOk} priceOk:{priceOk}, " +
                $"Last:{lastTradedPrice:F4} ATR:{alert.ATR:F4} RVWAP:{alert.VWAP:F4}";

            logger.Info(msg);

            var ruleResult = new CombinedSignalResult(alert.Symbol)
            {
                Passed = allPassed,
                PassedEvalType = PassedEvalType.L2Eval,
                Message = msg,
                ObiEval = obiEval,
                ObiDetail = obiDetail,
                BboEval = bboEval,
                BboDetail = bboDetail
            };

            return ruleResult;
        }

        public CombinedSignalResult EvaluateShortEntryL2(TradeAlert alert, double lastTradedPrice, bool isExtHrs)
        {
            string symbol = alert.Symbol;
            var symCfg = TradedSymbolConfig.GetSymbolProfile(symbol);

            // ---------- LAX MODE ----------
            // Offline labeling → we want to generate as many candidate positives as we can
            // while still enforcing basic microstructure sanity.
            bool laxMode = symCfg.LaxModeForMl;

            // Skip all bars GreaterThan 60 days for Offline Eval - used for ML Training
            // We don't have data greater 60 for BBO/OBI as of 9/30/2025
            if (laxMode && IsOlderThanL2Horizon(alert))
                return CombinedSignalResult.Fail($"EvaluateShortEntryL2 skipped (offline>60d) {symbol}");


            if (!laxMode && _l2Cache.IsStale(symbol, TimeSpan.FromSeconds(3)))
                return CombinedSignalResult.Fail($"EvaluateShortEntryL2 skipped (Stale L2) {symbol}");

            var cfg = TradedSymbolConfig.GetSymbolProfile(symbol);
            var tier = TradedSymbolConfig.GetLiquidityTier(symbol);

            // 1) OBI (book if present)
            var (obiEval, obiDetail) = _l2Cache.GetObiImbalanceDetails(
                posType: PositionType.Short, alert: alert, isExtendedHours: isExtHrs);

            // 2) BBO confirmation
            var (bboEval, bboDetail) = BboValidator.IsBboConfirmingShort(alert, lastTradedPrice, obiDetail, _l2Cache);

            // 3) Spread: RELAXED → use cap directly
            var bbo = BestBidOffer.FromBboQuote(alert.Bbo);
            double ask = bbo?.BestAskPrice ?? 0;
            double bid = bbo?.BestBidPrice ?? 0;
            double mid = (ask + bid) * 0.5;
            double topSpreadFrac = (ask > 0 && bid > 0 && mid > 0) ? Math.Max(0.0, (ask - bid) / mid) : double.PositiveInfinity;
            double maxAllowedSpreadFrac = SpreadPolicy.GetMaxAllowedSpreadFraction(symbol, lastTradedPrice, alert.ATR, isExtHrs);
            bool spreadOk = topSpreadFrac <= maxAllowedSpreadFrac;

            // 4) Microstructure extras (RELAXED)
            bool dominanceOk = !symCfg.EnableBboSizeDominance
                || bbo!.BestAskSize >= symCfg.DominanceRatio * bbo!.BestBidSize;

            bool minSizeOk = true;
            if (symCfg.EnableMinSizeFloors && symCfg.MinSizeByTier.TryGetValue(tier, out var minL1))
                minSizeOk = bbo!.BestAskSize >= minL1;

            bool hittingBid = bboDetail?.HittingBid ?? (lastTradedPrice <= (bid + (double)cfg.SymbolMinTicks));
            bool microOk = spreadOk && (laxMode ? true : (dominanceOk && minSizeOk && hittingBid));

            // 5) OBI threshold (RELAXED)
            double baseObiThr = _l2Cache.GetObiThreshold(symbol, lastTradedPrice, alert.ATR, alert.RVOL);
            double obiThr = laxMode ? baseObiThr * 0.60 : baseObiThr;
            bool obiBiasSell = obiDetail?.OrderBookBias == Model.Constants.SELL;
            double obiVal = obiDetail?.Imbalance ?? 0.0;
            bool obiStrong = obiBiasSell && (-obiVal) >= obiThr; // magnitude vs threshold for SELL

            // 6) Context (RELAXED): helpers, not hard gates
            bool rsiOk = alert.RSI <= (cfg.RsiShortMax + (laxMode ? 5.0 : 0.0));      // allow slightly higher RSI in lax
            bool rvolOk = alert.RVOL >= Math.Max(0.8, cfg.MinRvol - (laxMode ? 0.2 : 0.0));
            bool vwapOk = alert.VWAP > 0 && alert.Close <= alert.VWAP;
            bool emaOk = alert.EmaShort <= alert.EmaMid;
            bool structureSoftOk = vwapOk || emaOk;
            bool priceOk = !symCfg.EnablePriceActionAlignment || PriceAlignedShort(alert, lastTradedPrice, bbo!);

            // 7) Pass logic (RELAXED)
            bool primaryOk =
                (obiStrong && microOk) ||
                (bboEval.Passed && spreadOk);

            if (!primaryOk && laxMode)
                primaryOk = (obiBiasSell || bboDetail?.HittingBid == true) && spreadOk;

            bool contextOk = (rsiOk && rvolOk && structureSoftOk && priceOk) || (laxMode && spreadOk);

            bool basePass = primaryOk && contextOk;

            // 8) Override for very clean cases
            bool strongOverride = obiEval.Passed && bboEval.Passed && spreadOk;

            bool finalPass = basePass || strongOverride;

            // 9) Consecutive pass (optional)
            bool concPass = finalPass;
            if (symCfg.RequireConsecutivePasses)
                concPass = UpdateAndCheckConsecutive(_shortHist, symbol, finalPass, symCfg.ConsecutivePassesRequired);


            // === ML GATE (Short) ===
            var ml = _mlScorer.Score(alert, "EvaluateShortEntryL2", isLongContext: false);
            bool allPassed = concPass && ml.Pass;
            string mlDetail = ml.Detail;


            string msg =
                $"EvaluateShortEntryL2(LAX={laxMode}): sym={symbol} -> finalPass:{finalPass}, concPass:{concPass}, " +
                $"primaryOk:{primaryOk}, contextOk:{contextOk}, strongOverride:{strongOverride} | " +
                $" ===>  ML Scorer Details: {mlDetail}  <=== | " +
                $"OBI[imb:{obiVal:F3} thr:{obiThr:F3} biasSell:{obiBiasSell}] obiEval:{obiEval.Passed} | " +
                $"BBO[Passed:{bboEval.Passed} HitBid:{hittingBid}] spreadOk:{spreadOk} topSpread:{topSpreadFrac:P2} cap:{maxAllowedSpreadFrac:P2} | " +
                $"RSI:{alert.RSI:F1} RVOL:{alert.RVOL:F2} vwapOk:{vwapOk} emaOk:{emaOk} priceOk:{priceOk}, " +
                $"Last:{lastTradedPrice:F4} ATR:{alert.ATR:F4} RVWAP:{alert.VWAP:F4}";

            logger.Info(msg);

            var ruleResult = new CombinedSignalResult(alert.Symbol)
            {
                Passed = allPassed,
                PassedEvalType = PassedEvalType.L2Eval,
                Message = msg,
                ObiEval = obiEval,
                ObiDetail = obiDetail,
                BboEval = bboEval,
                BboDetail = bboDetail
            };

            return ruleResult;
        }



        // ---- helpers ----
        private static bool PriceAlignedLong(TradeAlert alert, double lastPrice, BestBidOffer bbo)
        {
            var br = VwapUtils.ComputeVwapBandProximity(alert.Symbol, lastPrice, alert.VWAP, alert.UpperVWAP, alert.LowerVWAP);
            bool ok = true;
            if (br.NearestLevel is double v && v > 0) ok &= lastPrice >= v;
            if (alert.EmaShort > 0) ok &= lastPrice >= alert.EmaShort;
            // you already check lifting ask in BBO validator; no need to repeat

            string msg = $"Complete PriceAlignedLong for {alert.Symbol} =  {ok}, VWapBand: {br.Band}, EmaShort: {alert.EmaShort}, " +
                $"lastPrice: {lastPrice}, NearestVwapLevel: {br.NearestLevel}, " + alert.GetMarketDataDetails();
            logger.Info(msg);

            return ok;
        }

        private static bool PriceAlignedShort(TradeAlert alert, double lastPrice, BestBidOffer bbo)
        {
            var br = VwapUtils.ComputeVwapBandProximity(alert.Symbol, lastPrice, alert.VWAP, alert.UpperVWAP, alert.LowerVWAP);
            bool ok = true;
            if (br.NearestLevel is double v && v > 0)
            {
                ok &= lastPrice <= v;
                ok &= br.Band != VwapBand.Lower; // don’t short into the floor;
            }
            if (alert.EmaShort > 0) ok &= lastPrice <= alert.EmaShort;

            logger.Info($"Complete PriceAlignedShort for {alert.Symbol} =  {ok}, VWapBand: {br.Band}, EmaShort: {alert.EmaShort}, " +
                $"lastPrice: {lastPrice}, NearestVwapLevel: {br.NearestLevel}");

            return ok;
        }

        /// <summary>
        /// Check Consecutive Pass
        /// </summary>
        private static bool UpdateAndCheckConsecutive(ConcurrentDictionary<string, RollingCounter> dict,
            string symbol, bool currentPass, int required)
        {
            var rc = dict.GetOrAdd(symbol, _ => new RollingCounter());
            rc.LastTs = TimeHelper.EstNow;
            rc.Count = currentPass ? rc.Count + 1 : 0;
            logger.Info($"Concurrent Pass Check for {symbol} == {rc.Count}");
            return rc.Count >= Math.Max(1, required);
        }

        // Helper
        private static bool IsOlderThanL2Horizon(TradeAlert a)
        {
            // BarTime is EST in your HistoricalData and alert pipeline
            DateTime barTsEst = a.Bar0?.Time ?? a.BarTimeEt.DateTime;

            // Always compare in EST, not UTC
            DateTime cutoffEst = TimeHelper.EstNow - L2OfflineHorizon;

            return barTsEst < cutoffEst;

        }
    }
}
