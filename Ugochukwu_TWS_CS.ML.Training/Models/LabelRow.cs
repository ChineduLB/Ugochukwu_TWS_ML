namespace Ugochukwu_TWS_CS.ML.Training.Models
{
    public sealed class LabelRow
    {
        // Categorical
        public string RuleName { get; set; } = "";
        public string Symbol { get; set; } = "";

        // Time (EST)
        public DateTime BarTime { get; set; }
        public float MinutesSinceOpen { get; set; }

        // Numerics
        public float VWAP { get; set; }
        public float UpperVwap { get; set; }
        public float LowerVwap { get; set; }
        public float EmaShort { get; set; }
        public float EmaMid { get; set; }
        public float RSI { get; set; }
        public float ATR { get; set; }
        public float RVOL { get; set; }
        public float HasBbo { get; set; }              // 0/1
        public float RealSpreadFraction { get; set; }
        public float SpreadFraction_Final { get; set; }
        public float ObiBias1 { get; set; }            // -1/0/+1
        public float ObiImbalance { get; set; }
        public float LastTradedPrice { get; set; }

        // Label3: 0,1,2 == {-1,0,+1}
        public uint Label3 { get; set; }

        // Optional split column
        public string? Split { get; set; }
    }

    public sealed class Prediction
    {
        public float[] Score { get; set; } = Array.Empty<float>(); // [pShort,pFlat,pLong] == [0,1,2]
        public uint PredictedLabel { get; set; }                   // 0,1,2
    }
}
