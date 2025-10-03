using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.VwapEval
{
    public interface ILongSignalCombiner
    {
        CombinedSignalResult Evaluate(TradeAlert a, bool enablePatterns, bool enableIndicators,
                                      LongMixWeights mixWeights,
                                      IndicatorValidationDetail? precomputedIndicators = null,
                                      VwapPatternDetailLong? precomputedPatterns = null);
    }

    public sealed class LongSignalCombiner : ILongSignalCombiner
    {
        private readonly ILongVwapPatternEvaluator _patterns;
        private readonly Func<TradeAlert, IndicatorValidationDetail> _indicators; // your ValidateIndicatorsLong

        public LongSignalCombiner(
            ILongVwapPatternEvaluator patterns,
            Func<TradeAlert, IndicatorValidationDetail> indicatorsEval)
        {
            _patterns = patterns;
            _indicators = indicatorsEval;
        }


        public CombinedSignalResult Evaluate(TradeAlert alert, bool enablePatterns, bool enableIndicators,
            LongMixWeights mixWeights, IndicatorValidationDetail? precomputedIndicators = null,
            VwapPatternDetailLong? precomputedPatterns = null)
        {
            // 1) Legs
            IndicatorValidationDetail? ind = enableIndicators ? (precomputedIndicators ?? _indicators(alert)) : null;
            VwapPatternDetailLong? pat = enablePatterns ? (precomputedPatterns ?? _patterns.Evaluate(alert, new LongPatternWeights())) : null;

            // 2) Dynamic indicator threshold
            double baseMin = Math.Clamp(mixWeights.MinIndicatorScore, 0.0, 0.70);
            var tier = TradedSymbolConfig.GetLiquidityTier(alert.Symbol);
            bool isExt = MarketClock.IsOutSideTradingHours();

            //double effectiveMin = Math.Clamp(dyn, 0.0, 0.75);
            var cfg = TradedSymbolConfig.GetSymbolProfile(alert.Symbol);
            double effectiveMin = cfg.IndicatorEvalScoreThreshold; // 0.50

            // 3) Gating for indicators (booleans AND score)
            bool indBooleanPass = enableIndicators && (ind?.OverallOk ?? false);
            bool indScorePass = enableIndicators && ((ind?.Score ?? 0.0) >= effectiveMin);
            bool indSoloPass = indBooleanPass || indScorePass;

            // 4) Patterns
            bool patSoloPass = enablePatterns && (pat?.PatternsPassed ?? false);

            // 5) Telemetry blend (unchanged math)
            double indScore = ind?.Score ?? 0.0;
            double patScore = pat?.PatternScore ?? 0.0;
            double patternsWeight = Math.Clamp(mixWeights.PatternBlend, 0, 1);
            double blendedScore = (1 - patternsWeight) * indScore + patternsWeight * patScore;

            // 6) Final decision: OR-gate
            bool passed = indSoloPass || patSoloPass;

            // 7) Attribution
            PassedEvalType passedBy =
                !passed ? PassedEvalType.None :
                (indSoloPass && !patSoloPass) ? PassedEvalType.IndEval :
                (!indSoloPass && patSoloPass) ? PassedEvalType.PatternsEval :
                (patScore >= indScore ? PassedEvalType.PatternsEval : PassedEvalType.IndEval);

            string legsPassed =
                indSoloPass && patSoloPass ? "Both (Indicators & Patterns)" :
                indSoloPass ? "Indicators" :
                patSoloPass ? "Patterns" : "None";

            return new CombinedSignalResult(alert.Symbol)
            {
                Passed = passed,
                PassedEvalType = passedBy,
                Message =
                    $"LongSignalCombiner: {alert.Symbol} (OR-gate) => Passed={passed} | passedBy={passedBy}, AlertTime:{alert.Time} | " +
                    $"Ind: overallOk={(ind?.OverallOk).GetValueOrDefault(false)}, score={(ind?.Score ?? 0):F2}, " +
                    $"minIndScore(base)={baseMin:F2} → effectiveMin={effectiveMin:F2} (tier={tier}, ext={isExt}) | " +
                    $"indBooleanPass={indBooleanPass}, indScorePass={indScorePass}, indSoloPass={indSoloPass} indScore: {indScore} | " +
                    $"Pat: patternsPassed={(pat?.PatternsPassed).GetValueOrDefault(false)}, patScore={patScore:F2}, patSoloPass={patSoloPass} | " +
                    $"blend(telemetry only)={blendedScore:F2} [w_patterns={patternsWeight:F2}] | legsPassed={legsPassed} | " +
                    $"IND[{ind?.Reason ?? "disabled"}] | PAT[{pat?.Reason ?? "disabled"}] | " + alert.GetMarketDataDetails(),
                IndicatorDetail = ind,
                IndicatorEdge = blendedScore,
                ObiDetail = null,
                BboDetail = null,
            };
        }

    }

}
