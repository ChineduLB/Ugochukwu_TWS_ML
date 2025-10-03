using System.Collections.Concurrent;
using System.IO.Pipelines;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    using System.Collections.Concurrent;

    public enum TrendDir { None, Up, Down }

    public readonly struct TrendResult
    {
        public bool IsTrending { get; init; }
        public TrendDir Direction { get; init; }
        public double SlopePctPerMin { get; init; }  // signed
        public double R2 { get; init; } // how “straight” the move is (trend quality).
        public double TScore { get; init; } // slope significance vs noise.
        public int SampleCount { get; init; }         // number of ticks used

        // Monotonicity diagnostics
        public double UpFrac { get; init; }          // fraction of up steps in (0..1)
        public double DownFrac { get; init; }        // fraction of down steps in (0..1)
        public double MonoFrac { get; init; }        // max(UpFrac, DownFrac)
        public int BestRun { get; init; }            // longest consecutive same-direction run
        public int Steps { get; init; }              // N - 1 after removing flats

        /// <summary>
        /// strength (0..1): “how powerful is the trend?” Blend of:
        ///     >>> absolute slope (pct/min), normalized vs typical move (ATR%),
        ///     >>> statistical significance (TScore),
        ///     >>> straightness (R2).
        /// </summary>
        public double Strength { get; init; }

        /// <summary>
        /// mono (0..1): “how clean/one-sided is the move?” Blend of:
        ///     >>> MonoFrac (max(up,down)) mapped from 0.5..1 → 0..1,
        ///     >>> run quality: BestRun / Steps.
        /// </summary>
        public double Monotonicity { get; init; }
    }

    /// <summary>
    /// Keep a sliding window (e.g., 30s) of (timestamp, price) per symbol and pruned → consistent time base.
    /// Run linear regression on timestamp t vs log(price)
    /// Slope → %/sec; convert to %/min for readability.
    /// R² → how “straight” the move is (trend quality). R² / t-stat filter out random walk noise.
    /// t-stat → slope significance vs noise.
    /// ATR% & RVOL-aware thresholds scale with each symbol’s character.
    /// Monotonicity check -- measures how consistently ticks move in one direction (fraction of up/down steps and longest run).
    /// Gate with RVOL and ATR% so thresholds adapt to volatility and participation.
    /// </summary>
    public sealed class ExitTrendAnalyzer
    {
        private readonly ConcurrentDictionary<string, LinkedList<(DateTime ts, double px)>> _ticks = new();

        // ---- Tunables ----
        private readonly int _lookbackSeconds;
        private readonly int _minPoints;

        // Monotonicity thresholds
        private readonly double _minMonoFrac;        // e.g., 0.60 means ≥60% of moves same direction
        private readonly int _minMonoRun;            // e.g., at least a 3-tick run

        // Core thresholds
        private readonly double _minSlopeBpsPerMin;  // minimum |slope| in bps/min (12 bps ~= 0.12%)
        private readonly double _minR2;              // base R^2 threshold
        private readonly double _minT;               // base |t-score| threshold

        public ExitTrendAnalyzer(
            int lookbackSeconds = 30,
            int minPoints = 8,
            double minMonoFrac = 0.60,
            int minMonoRun = 3,
            double minSlopeBpsPerMin = 12.0,  // 0.12%/min
            double minR2 = 0.30,
            double minT = 2.0)
        {
            _lookbackSeconds = lookbackSeconds;
            _minPoints = Math.Max(5, minPoints);
            _minMonoFrac = minMonoFrac;
            _minMonoRun = Math.Max(2, minMonoRun);
            _minSlopeBpsPerMin = minSlopeBpsPerMin;
            _minR2 = minR2;
            _minT = minT;
        }

        public void RecordTick(string symbol, double price, DateTime? tsUtc = null)
        {
            if (price <= 0) return;
            var now = tsUtc ?? DateTime.UtcNow;

            var list = _ticks.GetOrAdd(symbol, _ => new LinkedList<(DateTime, double)>());
            lock (list)
            {
                list.AddLast((now, price));
                var cutoff = now.AddSeconds(-_lookbackSeconds);
                while (list.First is not null && list.First.Value.ts < cutoff)
                    list.RemoveFirst();
            }
        }

        // Back-compat wrapper
        public bool IsTrending(string symbol, double rvol, double atr, double lastPrice)
            => GetTrend(symbol, rvol, atr, lastPrice).IsTrending;

        public TrendResult GetTrend(string symbol, double rvol, double atr, double lastPrice)
        {
            if (!_ticks.TryGetValue(symbol, out var tickList))
                return default;

            (DateTime ts, double px)[] tickArray;
            lock (tickList) tickArray = tickList.ToArray();

            int arrLen = tickArray.Length;
            if (arrLen < _minPoints)
                return new TrendResult { IsTrending = false, Direction = TrendDir.None, SampleCount = arrLen };

            // Build X (seconds since first) and Y (log price)
            var t0 = tickArray[0].ts;
            var X = new double[arrLen];
            var Y = new double[arrLen];
            for (int i = 0; i < arrLen; i++)
            {
                X[i] = (tickArray[i].ts - t0).TotalSeconds;
                Y[i] = Math.Log(tickArray[i].px);
            }

            // OLS regression: Y = a + bX
            double sumX = 0, sumY = 0, sumXY = 0, sumXX = 0;
            for (int i = 0; i < arrLen; i++)
            {
                sumX += X[i]; sumY += Y[i];
                sumXY += X[i] * Y[i]; sumXX += X[i] * X[i];
            }
            double meanX = sumX / arrLen, meanY = sumY / arrLen;

            double sxx = 0, sxy = 0, syy = 0;
            for (int i = 0; i < arrLen; i++)
            {
                double dx = X[i] - meanX, dy = Y[i] - meanY;
                sxx += dx * dx; sxy += dx * dy; syy += dy * dy;
            }
            if (sxx <= 0)
                return new TrendResult { IsTrending = false, Direction = TrendDir.None, SampleCount = arrLen };

            double b = sxy / sxx;                  // slope (log-price per second)
            double a = meanY - b * meanX;

            // Fit quality
            double rss = 0, tss = syy;
            for (int i = 0; i < arrLen; i++)
            {
                double yHat = a + b * X[i];
                double resid = Y[i] - yHat;
                rss += resid * resid;
            }
            double r2 = (tss > 0) ? Math.Max(0.0, 1.0 - rss / tss) : 0.0;
            double se2 = (arrLen > 2) ? (rss / (arrLen - 2)) / sxx : double.PositiveInfinity;
            double tScore = double.IsFinite(se2) && se2 > 0 ? b / Math.Sqrt(se2) : 0.0;

            // Convert to %/min
            double slopePctPerMin = b * 60.0 * 100.0;

            // Monotonicity over the window
            int ups = 0, downs = 0, flats = 0, bestRun = 1, run = 1;
            int stepsDenom; // non-flat steps
            int curSign = 0; // -1,0,1

            for (int i = 1; i < arrLen; i++)
            {
                double d = tickArray[i].px - tickArray[i - 1].px;
                int s = Math.Sign(d);
                if (s > 0) ups++;
                else if (s < 0) downs++;
                else flats++;

                if (s != 0)
                {
                    if (s == curSign) { run++; bestRun = Math.Max(bestRun, run); }
                    else { curSign = s; run = 1; bestRun = Math.Max(bestRun, run); }
                }
            }
            stepsDenom = Math.Max(1, (arrLen - 1) - flats);
            double upFrac = (double)ups / stepsDenom;
            double downFrac = (double)downs / stepsDenom;
            double monoFrac = Math.Max(upFrac, downFrac);

            // Adaptive gates (unchanged from your logic)
            var prof = TradedSymbolConfig.GetSymbolProfile(symbol);
            double rvolMin = Math.Max(1.2, prof.MinRvol);
            double atrPct = (lastPrice > 0 && atr > 0) ? (atr / lastPrice) * 100.0 : 0.0;

            var sinceOpen = MarketClock.TimeSinceRegularOpenEt(DateTime.UtcNow);
            bool isOpenPhase = sinceOpen.HasValue && sinceOpen.Value.TotalMinutes < 15;

            double minSlope = Math.Max(_minSlopeBpsPerMin, 0.15 * atrPct * 100.0 / 100.0); // bps/min base or 15% ATR%
            double minR2 = isOpenPhase ? Math.Min(_minR2, 0.20) : _minR2;
            double minT = isOpenPhase ? Math.Min(_minT, 1.7) : _minT;
            double minMono = isOpenPhase ? Math.Max(0.55, _minMonoFrac) : _minMonoFrac;

            bool rvolOk = rvol >= rvolMin;
            bool slopeOk = Math.Abs(slopePctPerMin) >= (minSlope / 100.0);        // convert bps back to %
            bool qualOk = r2 >= minR2 && Math.Abs(tScore) >= minT;

            // Monotonicity must agree with slope direction
            bool monoDirOk = slopePctPerMin > 0 ? upFrac >= minMono
                                                : slopePctPerMin < 0 ? downFrac >= minMono
                                                                     : false;
            bool monoRunOk = bestRun >= _minMonoRun;
            bool monoOk = monoDirOk && monoRunOk;

            bool trending = rvolOk && slopeOk && qualOk && monoOk;

            // ---------- NEW: normalized strength & monotonicity scores ----------
            static double Clip01(double x) => x < 0 ? 0 : (x > 1 ? 1 : x);

            // Strength: blend of normalized slope, |t| significance, and linearity
            double perMinScale = Math.Max(1e-6, 0.5 * Math.Max(atrPct, 0.10)); // %/min scale, conservative
            double sSlope = Clip01(Math.Abs(slopePctPerMin) / perMinScale);
            double sT = Clip01((Math.Abs(tScore) - 1.0) / 3.0);             // t≈1 weak, 4+ strong
            double sR2 = Clip01((r2 - 0.20) / 0.60);                         // R² 0.2→0, 0.8→1
            double strength = Clip01(0.50 * sSlope + 0.30 * sT + 0.20 * sR2);

            // Monotonicity: one-sidedness + longest run quality
            double monoFracAdj = Clip01(2.0 * (monoFrac - 0.5));                 // 0.5→0, 1→1
            double runRatio = (stepsDenom > 0) ? Clip01((double)bestRun / stepsDenom) : 0.0;
            double monotonicity = Clip01(0.70 * monoFracAdj + 0.30 * runRatio);

            return new TrendResult
            {
                IsTrending = trending,
                Direction = trending
                    ? (slopePctPerMin > 0 ? TrendDir.Up : TrendDir.Down)
                    : TrendDir.None,
                SlopePctPerMin = slopePctPerMin,
                R2 = r2,
                TScore = tScore,
                SampleCount = arrLen,
                UpFrac = upFrac,
                DownFrac = downFrac,
                MonoFrac = monoFrac,
                BestRun = bestRun,
                Steps = stepsDenom,

                Strength = strength,           // 0..1
                Monotonicity = monotonicity    // 0..1
            };
        }


    }


}
