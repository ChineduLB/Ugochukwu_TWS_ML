namespace Ugochukwu_TWS_CS.ML.Models
{
    public sealed class LabelingRequest
    {
        public string[]? Symbols { get; set; }
        public DateTime? StartEst { get; set; }
        public DateTime? EndEst { get; set; }
        public string? OutputCsv { get; set; }
        public int DaysBack { get; set; } = 14;
        public double MinAvgRvol { get; set; } = 1.2;
        public double TopNPerSymbol { get; set; } = 10;
    }
}
