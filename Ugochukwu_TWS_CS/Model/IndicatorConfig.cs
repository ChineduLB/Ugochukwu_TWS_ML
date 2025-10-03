namespace Ugochukwu_TWS_CS.Model
{
    public enum VwapBandMode { AtrMultiple, StdDev }
    public enum VwapAnchorMode { Session, Daily, Manual }

    public sealed class AnchoredVwapOptions
    {
        public VwapAnchorMode Mode { get; set; } = VwapAnchorMode.Session;
        public bool IncludeExtendedHours { get; set; } = true;

        public string RthStart { get; set; } = "09:30";
        public string RthEnd { get; set; } = "16:00";
        public string ExtStart { get; set; } = "04:00";
        public string ExtEnd { get; set; } = "20:00";
    }

    public sealed class IndicatorConfig
    {
        public int BarSizeMinutes { get; set; } = 1;

        public int EmaShortPeriod { get; set; } = 8;
        public int EmaMidPeriod { get; set; } = 20;
        public int RsiPeriod { get; set; } = 14;
        public int AtrPeriod { get; set; } = 14;

        public int RvolLookbackBars { get; set; } = 14;

        //public VwapBandMode BandMode { get; set; } = VwapBandMode.AtrMultiple;
        public VwapBandMode BandMode { get; set; } = VwapBandMode.StdDev; // Or VwapBandMode.AtrMultiple;
        public double BandK { get; set; } = 1.0;

        public AnchoredVwapOptions AnchoredVwap { get; set; } = new();
    }
}
