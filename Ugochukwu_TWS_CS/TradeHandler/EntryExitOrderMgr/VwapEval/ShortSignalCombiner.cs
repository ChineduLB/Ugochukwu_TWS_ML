using DocumentFormat.OpenXml.Drawing;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.VwapEval
{
    public interface IShortSignalCombiner
    {
        CombinedSignalResult Evaluate(TradeAlert a, bool enablePatterns, bool enableIndicators,
                                      ShortMixWeights mixWeights,
                                      IndicatorValidationDetail? precomputedIndicators = null,
                                      VwapPatternDetailShort? precomputedPatterns = null);
    }

    public sealed class ShortSignalCombiner : IShortSignalCombiner
    {
        private readonly IShortVwapPatternEvaluator _patterns;
        private readonly Func<TradeAlert, IndicatorValidationDetail> _indicators;

        public ShortSignalCombiner(IShortVwapPatternEvaluator patterns,
                                   Func<TradeAlert, IndicatorValidationDetail> indicatorsEval)
        {
            _patterns = patterns;
            _indicators = indicatorsEval;
        }

        public CombinedSignalResult Evaluate(TradeAlert alert, bool enablePatterns, bool enableIndicators,
            ShortMixWeights mixWeights, IndicatorValidationDetail? precomputedIndicators = null,
            VwapPatternDetailShort? precomputedPatterns = null)
        {
            // 1) Legs
            var ind = enableIndicators ? precomputedIndicators ?? _indicators(alert) : null;
            var pat = enablePatterns ? precomputedPatterns ?? _patterns.Evaluate(alert, new ShortPatternWeights()) : null;

            // 2) Dynamic indicator threshold
            double baseMin = Math.Clamp(mixWeights.MinIndicatorScore, 0.0, 0.98);
            var tier = TradedSymbolConfig.GetLiquidityTier(alert.Symbol);
            bool isExt = MarketClock.IsOutSideTradingHours();

            var cfg = TradedSymbolConfig.GetSymbolProfile(alert.Symbol);
            double effectiveMin = cfg.IndicatorEvalScoreThreshold; // 0.50

            // 3) Gating for indicators (booleans AND score)
            bool indBooleanPass = enableIndicators && (ind?.OverallOk ?? false);
            bool indScorePass = enableIndicators && ((ind?.Score ?? 0.0) >= effectiveMin);
            bool indSoloPass = indBooleanPass && indScorePass;

            // 4) Patterns
            bool patSoloPass = enablePatterns && (pat?.PatternsPassed ?? false);

            // 5) Telemetry blend (unchanged math)
            double indScore = ind?.Score ?? 0.0;
            double patScore = pat?.PatternScore ?? 0.0;
            double patternsWeight = Math.Clamp(mixWeights.PatternBlend, 0, 1);
            double blendedScore = (1 - patternsWeight) * indScore + patternsWeight * patScore;

            // 6) Final decision: pass if EITHER leg passes (OR-gate)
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
                    $"ShortSignalCombiner: {alert.Symbol} (OR-gate) => Passed={passed} | passedBy={passedBy}, AlertTime:{alert.Time} | " +
                    $"Ind: overallOk={(ind?.OverallOk).GetValueOrDefault(false)}, score={(ind?.Score ?? 0):F2}, " +
                    $"minIndScore(base)={baseMin:F2} → effectiveMin={effectiveMin:F2} (tier={tier}, ext={isExt}) | " +
                    $"indBooleanPass={indBooleanPass}, indScorePass={indScorePass}, indSoloPass={indSoloPass} | " +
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
