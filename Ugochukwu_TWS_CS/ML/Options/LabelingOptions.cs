namespace Ugochukwu_TWS_CS.ML.Options
{
    public sealed class LabelingOptions
    {
        public List<string> Symbols { get; set; } = new();
        public string[] Rules { get; set; } = Array.Empty<string>();

        public int LookaheadBars { get; set; } = 15;   // default
        public double TpAtr { get; set; } = 1.2;       // default TP distance in ATR
        public double SlAtr { get; set; } = 0.6;       // default SL distance in ATR

        public bool RthOnly { get; set; } = true;
        public string OutputCsv { get; set; } = "ml_artifacts/labels.csv";
        public int MinBarsPerSymbol { get; set; } = 200;

        // NEW: per-rule override map (case-insensitive keys recommended in binder)
        public Dictionary<string, RuleOverrideOptions> RuleOverrides { get; set; }
            = new(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class RuleOverrideOptions
    {
        public int? LookaheadBars { get; set; }
        public double? TpAtr { get; set; }
        public double? SlAtr { get; set; }
    }
}
