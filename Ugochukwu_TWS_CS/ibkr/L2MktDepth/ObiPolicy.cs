using System;
using System.Collections.Generic;
using Ugochukwu_TWS_CS.Model;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.ibkr.L2MktDepth
{


    public static class ObiPolicy
    {
        // ---- 1) Tier baselines + clamps (tune here) ----
        // Base is your current value; Min/Max clamp the final adjusted threshold.
        private static readonly IReadOnlyDictionary<LiquidityTier, (decimal Base, decimal Min, decimal Max)> TierConfig =
            new Dictionary<LiquidityTier, (decimal, decimal, decimal)>
            {
            { LiquidityTier.VeryHigh, (0.20m, 0.12m, 0.30m) }, // mega-caps: need stronger imbalance
            { LiquidityTier.High,     (0.18m, 0.10m, 0.26m) },
            { LiquidityTier.Medium,   (0.15m, 0.08m, 0.22m) },
            { LiquidityTier.Low,      (0.12m, 0.06m, 0.20m) },
            };

        /// <summary>
        /// Compute an adaptive OBI threshold (decimal in 0..1) based on:
        /// - Liquidity tier base
        /// - Spread quality (avgSpreadFrac vs policy cap)
        /// - RVOL (relative volume)
        /// - ATR% (atr/lastPrice)
        /// - Session (extended hours & opening minutes)
        /// </summary>
        public static decimal ComputeThreshold(
            string symbol,
            double lastPrice,
            // market state inputs (fractions, not percents)
            double? avgSpreadFrac,                   // e.g., 0.0025 = 0.25% average spread across depth (optional)
            double? topSpreadFrac,                   // e.g., 0.0012 = 0.12% current L1 spread (optional)
            Func<string, (List<DepthLevel> bids, List<DepthLevel> asks)?> snapshotProvider, // optional; not used here but handy if you extend
            double? rvol = null,
            double? atr = null,                      // absolute ATR
            bool isExtendedHours = false,
            TimeSpan? timeSinceOpen = null)          // e.g., 00:07:00 means 7 minutes after regular open
        {
            var tier = TradedSymbolConfig.GetLiquidityTier(symbol);
            var (baseTh, minTh, maxTh) = TierConfig.TryGetValue(tier, out var cfg)
                ? cfg
                : (0.15m, 0.08m, 0.22m); // sane default

            if (lastPrice <= 0) return baseTh; // nothing better to do

            // ---- 2) Spread policy cap (fraction) ----
            var capFrac = SpreadPolicy.GetMaxAllowedSpreadFraction(symbol, lastPrice, atr, isExtendedHours);
            if (capFrac <= 0) capFrac = 1e-9; // avoid /0

            // Prefer top-of-book if provided, else use average
            var spreadForAdj = topSpreadFrac ?? avgSpreadFrac;

            // ---- 3) Multipliers (small, bounded) ----
            var mSpread = CalcSpreadMultiplier(spreadForAdj, capFrac);
            var mRvol = CalcRvolMultiplier(rvol);
            var mAtr = CalcAtrMultiplier(atr, lastPrice);
            var mSess = CalcSessionMultiplier(isExtendedHours, timeSinceOpen);

            // Total multiplier
            var m = mSpread * mRvol * mAtr * mSess;

            // Final with clamps
            var adjusted = Clamp(baseTh * m, minTh, maxTh);
            return adjusted;
        }

        // --- Spread: ratio of spread to policy cap ---
        // If spreads are tight (<=30% of cap) → ease threshold by ~10%.
        // If spreads near/exceed cap (>=100%) → tighten by up to ~20%.
        private static decimal CalcSpreadMultiplier(double? spreadFrac, double capFrac)
        {
            if (spreadFrac is not double s || s <= 0) return 1.00m;

            var ratio = Math.Min(1.5, Math.Max(0.0, s / capFrac)); // 0..1.5
            if (ratio <= 0.30) return 0.90m;    // tight book → slightly easier
            if (ratio >= 1.00) return 1.20m;    // wide book → stricter
            return 1.00m;                        // neutral in between
        }

        // --- RVOL: more participation → allow smaller threshold ---
        private static decimal CalcRvolMultiplier(double? rvol)
        {
            if (rvol is not double r || r <= 0) return 1.00m;
            if (r >= 3.0) return 0.80m; // very active tape
            if (r >= 2.0) return 0.90m;
            if (r >= 1.0) return 1.00m;
            if (r >= 0.70) return 1.05m;
            return 1.12m; // dead tape
        }

        // --- ATR%: very high vol → require a bit more imbalance; very low vol → a bit less ---
        private static decimal CalcAtrMultiplier(double? atr, double lastPrice)
        {
            if (atr is not double a || a <= 0 || lastPrice <= 0) return 1.00m;
            var atrPct = a / lastPrice; // fraction

            if (atrPct >= 0.050) return 1.10m; // ≥5% ATR → stricter
            if (atrPct <= 0.020) return 0.92m; // ≤2% ATR → easier
            return 1.00m;
        }

        // --- Session: extended/pre/post wider & noisier; opening minutes noisier ---
        private static decimal CalcSessionMultiplier(bool isExtendedHours, TimeSpan? sinceOpen)
        {
            if (isExtendedHours) return 1.25m;

            if (sinceOpen is TimeSpan t)
            {
                if (t.TotalMinutes < 5) return 1.15m; // first 5 min
                if (t.TotalMinutes < 30) return 1.05m; // first 30 min
            }
            return 1.00m;
        }

        private static decimal Clamp(decimal v, decimal lo, decimal hi)
            => v < lo ? lo : (v > hi ? hi : v);
    }

}
