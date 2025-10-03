// ML/Options/PatternQualityOptions.cs
namespace Ugochukwu_TWS_CS.ML.Options
{
    public sealed class PatternQualityOptions
    {
        public double MinBodyAtr { get; set; } = 0.28;
        public double CloseNearHighFrac { get; set; } = 0.35;
        public double CloseNearLowFrac { get; set; } = 0.35;
        public double EmaSlackLong { get; set; } = 0.995;
        public double EmaSlackShort { get; set; } = 1.005;

        public double NearUpperAtrSlack { get; set; } = 0.15;
        public double NearLowerAtrSlack { get; set; } = 0.25;
        public double MidReclaimTol { get; set; } = 0.995;
        public double RetraceMaxAtr { get; set; } = 0.35;
        public double RetraceMaxPriceFrac { get; set; } = 0.0025;
        public double NotTooExtendedAtr { get; set; } = 1.3;

        public int MinPrevBelowMid { get; set; } = 1;
        public int MinPrevAboveMid { get; set; } = 1;
        public int MinPrevBelowLower { get; set; } = 1;

        public double SoftRvolFloor { get; set; } = 0.9;
    }
}

