using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    public sealed class TakeProfitService
    {
        // Microstructure guards
        private const double SpreadMultiple = 5.0;   // TP >= 5 × top-of-book spread
        private const int MinTicksForTP = 3;     // minimum ticks worth taking

        public (double T1Pct, double T2Pct, string Reason) ComputeTakeProfitTargets(
            string symbol,
            PositionType positionType,
            double lastPrice,
            TradeAlert alert,
            TrendResult? trend = null,              // NEW: trend (Strength/Monotonicity/Direction)
            double? topOfBookSpreadFrac = null,     // e.g. 0.002 = 0.2%
            double? obiImbalance = null,            // fraction in [-1,+1]
            double? obiBaseThreshold = null,        // e.g., 0.15 (15%)
            bool isExtendedHours = false,
            SymbolConfig? profileOverride = null,           // <-- add
            Func<DateTime>? estNowOverride = null)          // <-- add)
        {
            var prof = profileOverride ?? TradedSymbolConfig.GetSymbolProfile(symbol);
            bool isLong = positionType == PositionType.Long;

            // --- 1) Baseline from ATR ---
            // ATR% of price (percent)
            double atrPct = (alert.ATR > 0 && lastPrice > 0) ? (alert.ATR / lastPrice) * 100.0 : 0.0;

            // Prefer BaseAtrTP (× ATR%) else fallback to AtrTPMult
            double baseMultiple = prof.BaseAtrTP > 0 ? prof.BaseAtrTP : Math.Max(1.0, prof.AtrTPMult);
            double tpBasePct = baseMultiple * atrPct;       // percent

            // Hard floor for scalps
            tpBasePct = Math.Max(tpBasePct, prof.StaticMinTPPct); // e.g., 0.35%

            // --- 2) Contextual multipliers ---
            // RVOL: up to +35% boost when above profile threshold
            double mRVOL = 1.0;
            if (alert.RVOL > 0)
            {
                double rvNorm = Math.Clamp((alert.RVOL - prof.MinRvol) / 1.0, 0, 1);
                mRVOL = 1.0 + 0.35 * rvNorm;
            }

            // Trend: use TrendResult directly (0..1)
            double str = trend?.Strength ?? 0.0; // 0..1
            double mono = trend?.Monotonicity ?? 0.0; // 0..1
            bool dirAligned = trend.HasValue && (
                                (isLong && trend.Value.Direction == TrendDir.Up) ||
                                (!isLong && trend.Value.Direction == TrendDir.Down));

            // Reward aligned, penalize misaligned; clamp to sane range
            double mTrend = 1.0 + (dirAligned
                                    ? (0.20 * str + 0.10 * mono)            // up to +30%
                                    : -(0.15 * (1 - str) + 0.10 * (1 - mono))); // down to -25%
            mTrend = Math.Clamp(mTrend, 0.75, 1.35);

            // If opposite strong+clean trend, be extra conservative
            if (trend.HasValue && !dirAligned && trend.Value.IsTrending && trend.Value.Monotonicity >= 0.60)
                mTrend *= 0.90;

            // Time-of-day (RTH only): open wider, midday tighter, late wider
            double mTod = 1.0;
            var nowEt = (estNowOverride ?? (() => TimeHelper.EstNow))();     // <-- use overrideable clock for testing
            var sinceOpen = MarketClock.TimeSinceRegularOpenEt(nowEt);
            if (sinceOpen.HasValue && !isExtendedHours)
            {
                var min = sinceOpen.Value.TotalMinutes;
                if (min < 5) mTod = 1.20;
                else if (min < 30) mTod = 1.10;
                else if (min < 180) mTod = 0.90;
                else if (min < 360) mTod = 1.00;
                else mTod = 1.10;
            }

            // L2 / OBI momentum
            double mObi = 1.0;
            if (obiImbalance is double obi && obiBaseThreshold is double th && th > 0)
            {
                double strength = Math.Abs(obi) / th;
                if (strength >= 1.5) mObi = 1.20;   // strong push → let run
                else if (strength < 1.0) mObi = 0.95; // barely passed → be modest
            }

            // Extended hours: tighter TP
            double mExt = isExtendedHours ? 0.70 : 1.0;

            // --- 3) Microstructure floors (spread/ticks) ---
            double minBySpreadPct = 0.0;
            if (topOfBookSpreadFrac is double sFrac && sFrac > 0)
                minBySpreadPct = sFrac * 100.0 * SpreadMultiple;

            double tick = prof.SymbolMinTicks; // dollars
            double minByTicksPct = (lastPrice > 0)
                ? (MinTicksForTP * tick / lastPrice) * 100.0
                : 0.0;

            // --- 4) Compose adjusted TP ---
            double tpAdjPct = tpBasePct * mRVOL * mTrend * mTod * mObi * mExt;

            // Respect microstructure floors
            tpAdjPct = Math.Max(tpAdjPct, Math.Max(minBySpreadPct, minByTicksPct));

            // --- 5) Conservative cap at nearby VWAP band (T1 only) ---
            double bandCapPct = double.PositiveInfinity;
            if (isLong && alert.UpperVWAP > 0)
            {
                double bandDistPct = ((alert.UpperVWAP - lastPrice) / lastPrice) * 100.0;
                if (bandDistPct > 0) bandCapPct = 0.90 * bandDistPct; // leave a bit of room
            }
            else if (!isLong && alert.LowerVWAP > 0)
            {
                double bandDistPct = ((lastPrice - alert.LowerVWAP) / lastPrice) * 100.0;
                if (bandDistPct > 0) bandCapPct = 0.90 * bandDistPct;
            }

            // Aggressive (T2) vs Conservative (T1)
            double T2Pct = tpAdjPct;                           // free-run within clamps
            double T1Pct = Math.Min(tpAdjPct, bandCapPct);     // respect band if close

            // --- 6) Final clamps per symbol profile ---
            double hardMin = prof.StaticMinTPPct;          // %
            double hardMax = prof.MaxRecTakeProfitPctg;    // %

            T1Pct = Math.Clamp(T1Pct, hardMin, hardMax);
            T2Pct = Math.Clamp(T2Pct, hardMin, hardMax);
            T2Pct = Math.Max(T2Pct, T1Pct + 0.10);         // keep tiers separated by ≥0.10%

            // --- 7) Reason string ---
            string reason =
                $"TakeProfitTargets% {symbol} ({(isLong ? "LONG" : "SHORT")}): tpBasePct={tpBasePct:F2}% | " +
                $"mul: RVOL={mRVOL:F2}, Trend={mTrend:F2}[str={str:F2}, Monotonicity={mono:F2}, aligned={dirAligned}], " +
                $"TimeOfDay={mTod:F2}, OBI={mObi:F2}, Ext={mExt:F2} | " +
                $"guards: spread≥{minBySpreadPct:F2}%, ticks≥{minByTicksPct:F2}% | " +
                $"bandCap={(double.IsInfinity(bandCapPct) ? "n/a" : bandCapPct.ToString("F2") + "%")} | " +
                $"T1Pct={T1Pct:F2}% T2Pct={T2Pct:F2}% (limits {hardMin:F2}%..{hardMax:F2}%), " +
                $"ATR%={atrPct:F2}";

            return (T1Pct, T2Pct, reason);
        }
    }
}
