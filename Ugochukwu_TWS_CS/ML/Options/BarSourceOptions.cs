using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ML.Options
{
    public sealed class BarSourceOptions
    {
        public string SqlView { get; set; } = "dbo.ML_Bars_RTH_Enriched";
        public string[] Symbols { get; set; } = TradedSymbolConfig.AllTradedSymbols.ToArray();
        public DateTime StartEst { get; set; } = new DateTime(2024, 4, 16, 9, 30, 0);
        public DateTime EndEst { get; set; } = new DateTime(2025, 9, 22, 16, 0, 0);
        public int ChunkDays { get; set; } = 14;
    }
}
