namespace Ugochukwu_TWS_CS.Model
{
    /// <summary>Shape of IBKR realtimeBar callback payload.</summary>
    public sealed class IbkrRealTimeBar
    {
        // IBKR provides epoch seconds UTC at end of the 5-second bar
        public long EpochSeconds { get; init; }
        public string Symbol { get; init; } = "";
        public double Open { get; init; }
        public double High { get; init; }
        public double Low { get; init; }
        public double Close { get; init; }
        public long Volume { get; init; }
        public double Wap { get; init; }
        public int Count { get; init; }
    }
}
