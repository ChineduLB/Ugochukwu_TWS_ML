namespace Ugochukwu_TWS_CS.Model
{
    /// <summary>Single aggregated bar aligned and timestamped in ET.</summary>
    public sealed class AggregatedBar
    {
        public string Symbol { get; init; } = "";
        public DateTimeOffset StartEt { get; init; }
        public DateTimeOffset EndEt { get; init; }

        public double Open { get; init; }
        public double High { get; init; }
        public double Low { get; init; }
        public double Close { get; init; }
        public double Volume { get; init; }

        public double TypicalPrice => (High + Low + Close) / 3.0;
    }
}
