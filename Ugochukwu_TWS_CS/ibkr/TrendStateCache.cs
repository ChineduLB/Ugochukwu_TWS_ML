using System.Collections.Concurrent;

namespace Ugochukwu_TWS_CS.ibkr
{
    /// <summary>
    /// Caches Trend States for active symbols
    /// </summary>
    public class TrendStateCache
    {
        public ConcurrentDictionary<string, TrendState> SymbolTrendStates { get; } = new();
    }
}
