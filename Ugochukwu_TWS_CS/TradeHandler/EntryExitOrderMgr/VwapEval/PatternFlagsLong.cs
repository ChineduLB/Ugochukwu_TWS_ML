namespace Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.VwapEval
{
    public sealed class PatternFlagsLong
    {
        public bool LowerVWAPBounceLong { get; init; }
        public bool ConfirmedUpperVWAPBreakout { get; init; }
        public bool VWAPLowerBandReclaim { get; init; }
        public bool UpperVWAPContinuationBounce { get; init; }
        public bool VWAPReclaimAfterBreakdown { get; init; }
        public bool UpperVWAPRejectionTrapLong { get; init; }
        public bool RetraceToVWAPFromBelow { get; init; }
        public bool LowerVWAPBearTrapShort { get; init; } // inverse-bear trap helping long
    }

    public sealed class VwapPatternDetailLong
    {
        public PatternFlagsLong Flags { get; init; } = new();
        public double PatternScore { get; init; }       // 0..1
        public string? Reason { get; init; } = "";       // compact flags summary

        // 🔵 NEW: at least one long pattern is true
        public bool PatternsPassed =>
            Flags.LowerVWAPBounceLong
            || Flags.ConfirmedUpperVWAPBreakout
            || Flags.VWAPLowerBandReclaim
            || Flags.UpperVWAPContinuationBounce
            || Flags.VWAPReclaimAfterBreakdown
            || Flags.UpperVWAPRejectionTrapLong
            || Flags.RetraceToVWAPFromBelow
            || Flags.LowerVWAPBearTrapShort;
    }

    public sealed class LongPatternWeights
    {
        public double LowerVWAPBounceLong { get; init; } = 0.18;
        public double ConfirmedUpperVWAPBreakout { get; init; } = 0.20;
        public double VWAPLowerBandReclaim { get; init; } = 0.15;
        public double UpperVWAPContinuationBounce { get; init; } = 0.14;
        public double VWAPReclaimAfterBreakdown { get; init; } = 0.12;
        public double UpperVWAPRejectionTrapLong { get; init; } = 0.12;
        public double RetraceToVWAPFromBelow { get; init; } = 0.09;
        public double LowerVWAPBearTrapShort { get; init; } = 0.10;
        public double NormalizeCap { get; init; } = 1.0; // cap after sum
    }

    // Final mixer weights for LONG
    public sealed class LongMixWeights
    {
        // How much of the final score comes from patterns vs indicators
        // final = (1 - PatternBlend) * IndicatorScore + PatternBlend * PatternScore
        public double PatternBlend { get; init; } = 0.20; // 20% patterns, 80% indicators
        public double PassThreshold { get; init; } = 0.67; // final pass threshold
        public double MinIndicatorScore { get; set; } = 0.80;
    }


}
