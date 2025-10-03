using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr
{
    public sealed class L2_EntrySignalConfig
    {
        // BBO size dominance (who’s leaning harder at L1)
        public bool EnableBboSizeDominance { get; init; } = true;
        public decimal DominanceRatio { get; init; } = 1.20m; // 1.2x

        // Min L1 size floors by liquidity tier
        public bool EnableMinSizeFloors { get; init; } = true;
        public Dictionary<LiquidityTier, decimal> MinSizeByTier { get; init; } =
            new()
            {
            { LiquidityTier.VeryHigh,  500m  },
            { LiquidityTier.High,      300m  },
            { LiquidityTier.Medium,    150m  },
            { LiquidityTier.Low,        50m  },
            };

        // Require signal to persist across consecutive evaluations
        public bool RequireConsecutivePasses { get; init; } = true;
        public int ConsecutivePassesRequired { get; init; } = 2; // e.g., need 2 consecutive passes

        // Price-action alignment
        public bool EnablePriceActionAlignment { get; init; } = true;
        public bool UseVwap { get; init; } = true;
        public bool UseEmaShort { get; init; } = true;

        public bool LaxModeForMl { get; init; } = false;
    }

}
