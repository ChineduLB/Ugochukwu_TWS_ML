namespace Ugochukwu_TWS_CS.ibkr.L2MktDepth
{
    using System;
    using System.Collections.Generic;
    using Ugochukwu_TWS_CS.Model;
    using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

    public static class SpreadPolicy
    {
        // --- Tunable caps per LiquidityTier (fractions; e.g., 0.003 == 0.30%) ---
        private static readonly IReadOnlyDictionary<LiquidityTier, double> TierCaps =
            new Dictionary<LiquidityTier, double>
            {
            { LiquidityTier.VeryHigh, 0.0010 }, // 0.10%  (e.g., NVDA, INTC)
            { LiquidityTier.High,     0.0030 }, // 0.30%  (e.g., MARA, RIOT)
            { LiquidityTier.Medium,   0.0040 }, // 0.40%  (e.g., CLF, RGTI, BBAI)
            { LiquidityTier.Low,      0.0060 }, // 0.60%  (e.g., QBTS, QUBT, APLD)
            };

        private const double ExtendedHoursRelaxMult = 1.25;  // +25% allowance in pre/post
        private const double AtrTightenMult = 0.50;  // use ATR% / 2 when tighter

        /// <summary>
        /// Maximum allowed spread as a FRACTION (e.g., 0.003 == 0.30%).
        /// Rule: Start from tier cap → relax a bit in extended hours → tighten to min(cap, ATR%/2) if ATR provided.
        /// </summary>
        public static double GetMaxAllowedSpreadFraction(string symbol, double lastPrice, double? atr = null, bool isExtendedHours = false)
        {
            if (lastPrice <= 0) return 0.0;

            var tier = TradedSymbolConfig.GetLiquidityTier(symbol);
            if (!TierCaps.TryGetValue(tier, out var cap))
                cap = TierCaps[LiquidityTier.Medium];

            // Extended hours: allow slightly wider
            if (isExtendedHours)
                cap *= ExtendedHoursRelaxMult;

            // ATR guardrail: tighten if volatility is low relative to price
            if (atr.HasValue && atr.Value > 0)
            {
                var atrPctHalf = (atr.Value / lastPrice) * AtrTightenMult; // ATR% / 2
                cap = Math.Min(cap, atrPctHalf);
            }

            // Clamp to sane bounds
            if (cap < 0) cap = 0;
            if (cap > 1) cap = 1;
            return cap;
        }

        /// <summary>
        /// Maximum allowed spread as a PERCENT (e.g., 0.30 == 0.30%).
        /// </summary>
        public static double GetMaxAllowedSpreadPercent(string symbol, double lastPrice, double? atr = null, bool isExtendedHours = false)
            => GetMaxAllowedSpreadFraction(symbol, lastPrice, atr, isExtendedHours) * 100.0;

        /// <summary>
        /// Accept/reject using a live spread FRACTION (e.g., from SpreadService).
        /// </summary>
        public static bool IsSpreadAcceptableFraction(string symbol, double lastPrice, double liveSpreadFraction, double? atr = null, bool isExtendedHours = false)
        {
            var cap = GetMaxAllowedSpreadFraction(symbol, lastPrice, atr, isExtendedHours);
            return liveSpreadFraction <= cap;
        }

        /// <summary>
        /// Convenience overload: accept/reject from top-of-book bid/ask.
        /// Computes (ask - bid) / mid internally.
        /// </summary>
        public static bool IsSpreadAcceptableFromTopOfBook(string symbol, double bestBid, double bestAsk, double lastPrice, double? atr = null, bool isExtendedHours = false)
        {
            if (bestBid <= 0 || bestAsk <= 0 || bestAsk <= bestBid) return false;

            var mid = (bestBid + bestAsk) * 0.5;
            if (mid <= 0) return false;

            var liveSpreadFraction = Math.Max(0.0, (bestAsk - bestBid) / mid);
            var priceForCap = lastPrice > 0 ? lastPrice : mid;
            return IsSpreadAcceptableFraction(symbol, priceForCap, liveSpreadFraction, atr, isExtendedHours);
        }
    }

}
