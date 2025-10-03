namespace Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.VwapEval
{
    public sealed class PatternFlagsShort
    {
        public bool UpperVWAPRejectionShort { get; init; }
        public bool ConfirmedLowerVWAPBreakdown { get; init; }
        public bool VWAPUpperBandRejection { get; init; }
        public bool LowerVWAPContinuationDrop { get; init; }
        public bool VWAPBreakdownAfterReclaim { get; init; }
        public bool LowerVWAPRejectionTrapShort { get; init; }
        public bool RetraceToVWAPFromAbove { get; init; }
        public bool LowerVWAPBearTrapShort { get; init; } // bearish continuation after failed bear trap
    }

    public sealed class VwapPatternDetailShort
    {
        public PatternFlagsShort Flags { get; init; } = new();
        public double PatternScore { get; init; }   // 0..1
        public string? Reason { get; init; } = "";

        // 🔵 NEW: at least one short pattern is true
        public bool PatternsPassed =>
            Flags.UpperVWAPRejectionShort
            || Flags.ConfirmedLowerVWAPBreakdown
            || Flags.VWAPUpperBandRejection
            || Flags.LowerVWAPContinuationDrop
            || Flags.VWAPBreakdownAfterReclaim
            || Flags.LowerVWAPRejectionTrapShort
            || Flags.RetraceToVWAPFromAbove
            || Flags.LowerVWAPBearTrapShort;
    }

    public sealed class ShortPatternWeights
    {
        public double UpperVWAPRejectionShort { get; init; } = 0.20;
        public double ConfirmedLowerVWAPBreakdown { get; init; } = 0.20;
        public double VWAPUpperBandRejection { get; init; } = 0.15;
        public double LowerVWAPContinuationDrop { get; init; } = 0.14;
        public double VWAPBreakdownAfterReclaim { get; init; } = 0.12;
        public double LowerVWAPRejectionTrapShort { get; init; } = 0.10;
        public double RetraceToVWAPFromAbove { get; init; } = 0.05;
        public double LowerVWAPBearTrapShort { get; init; } = 0.04;
        public double NormalizeCap { get; init; } = 1.0;
    }

    public sealed class ShortMixWeights
    {
        public double PatternBlend { get; set; } = 0.20; // 20% patterns, 80% indicators
        public double PassThreshold { get; set; } = 0.67;
        public double MinIndicatorScore { get; set; } = 0.80; // <<< NEW
    }

}
