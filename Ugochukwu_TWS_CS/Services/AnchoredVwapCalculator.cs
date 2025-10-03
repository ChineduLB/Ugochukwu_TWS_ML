using Microsoft.Extensions.Options;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.Services
{
    /// <summary>
    /// TradingView-matching anchored VWAP in ET: Session/Daily/Manual with Extended Hours toggle.
    /// </summary>
    public sealed class AnchoredVwapCalculator
    {
        private readonly EtClock _clock;
        private readonly IndicatorConfig _cfg;

        private readonly Dictionary<string, State> _states = new();
        private readonly Dictionary<string, DateTimeOffset> _manualAnchors = new();

        // inside AnchoredVwapCalculator
        private sealed class State
        {
            public double CumPV, CumVol;                 // Σ (typical * vol), Σ vol  -> VWAP
            public DateTimeOffset? AnchorEt;
            public DateTimeOffset? LastBarEndEt;

            // For volume-weighted dispersion around typical price (hlc3)
            public double SumW;    // Σ v
            public double SumWX;   // Σ v*x
            public double SumWX2;  // Σ v*x^2

            public bool HasAnchor => AnchorEt.HasValue;

            public void Reset(DateTimeOffset anchorEt)
            {
                AnchorEt = anchorEt;
                CumPV = CumVol = 0;
                SumW = SumWX = SumWX2 = 0;
                LastBarEndEt = null;
            }

            public double? Value => CumVol > 0 ? CumPV / CumVol : (double?)null;

            public double? SessionStdDev
            {
                get
                {
                    if (SumW <= 0) return null;
                    var mean = SumWX / SumW;
                    var variance = (SumWX2 / SumW) - mean * mean;
                    if (variance < 0) variance = 0;
                    return Math.Sqrt(variance);
                }
            }
        }

        private static void Accumulate(State st, AggregatedBar bar)
        {
            // Always use the computed property to avoid drift with any external recomputation
            var v = Math.Max(0, bar.Volume);
            var x = bar.TypicalPrice; // (High + Low + Close) / 3.0

            st.CumPV += x * v;
            st.CumVol += v;

            // If you adopted volume-weighted bands (recommended):
            st.SumW += v;
            st.SumWX += v * x;
            st.SumWX2 += v * x * x;
        }


        public AnchoredVwapCalculator(EtClock clock, IOptions<IndicatorConfig> cfg)
        {
            _clock = clock;
            _cfg = cfg.Value;
        }

        public void SetManualAnchor(string symbol, DateTimeOffset anchorEt) => _manualAnchors[symbol] = anchorEt;

        public double? OnBarClosed(AggregatedBar bar)
        {
            if (!_states.TryGetValue(bar.Symbol, out var st))
                _states[bar.Symbol] = st = new State();

            if (NeedsReset(bar, st))
                st.Reset(GetAnchorInstantEt(bar));

            Accumulate(st, bar);
            st.LastBarEndEt = bar.EndEt;
            return st.Value ?? bar.Close;
        }

        public double? GetCurrentSessionStdDev(string symbol) => 
            _states.TryGetValue(symbol, out var st) ? st.SessionStdDev : null;


        private bool NeedsReset(AggregatedBar bar, State st)
        {
            if (_manualAnchors.TryGetValue(bar.Symbol, out var rsman) 
                && (!st.HasAnchor || st.AnchorEt!.Value < rsman))
                return true;

            var mode = _cfg.AnchoredVwap.Mode;

            if (mode == VwapAnchorMode.Manual)
            {
                if (_manualAnchors.TryGetValue(bar.Symbol, out var man))
                {
                    if (!st.HasAnchor || st.AnchorEt!.Value < man)
                        return true;
                }
                return !st.HasAnchor;
            }

            var last = st.LastBarEndEt ?? bar.EndEt - TimeSpan.FromDays(1);
            var lastDate = last.Date;
            var nowDate = bar.EndEt.Date;

            if (mode == VwapAnchorMode.Daily)
                return !st.HasAnchor || lastDate != nowDate;

            // Session
            if (!st.HasAnchor) return true;
            if (lastDate != nowDate) return true;

            var sessionStart = _cfg.AnchoredVwap.IncludeExtendedHours
                ? EtClock.ParseHm(_cfg.AnchoredVwap.ExtStart)
                : EtClock.ParseHm(_cfg.AnchoredVwap.RthStart);

            var todaySessionStart = _clock.CreateEtDateTime(bar.EndEt.Date, sessionStart);
            var prevBefore = last < todaySessionStart;
            var nowAfterOrEqual = bar.EndEt >= todaySessionStart;

            return prevBefore && nowAfterOrEqual;
        }

        private DateTimeOffset GetAnchorInstantEt(AggregatedBar bar)
        {
            var opts = _cfg.AnchoredVwap;

            if (opts.Mode == VwapAnchorMode.Manual &&
                _manualAnchors.TryGetValue(bar.Symbol, out var man))
                return man;

            if (opts.Mode == VwapAnchorMode.Daily)
            {
                var midnight = _clock.CreateEtDateTime(bar.EndEt.Date, TimeSpan.Zero);
                return midnight;
            }

            // Session
            var start = opts.IncludeExtendedHours ? EtClock.ParseHm(opts.ExtStart)
                                                  : EtClock.ParseHm(opts.RthStart);
            return _clock.CreateEtDateTime(bar.EndEt.Date, start);
        }


        /// <summary>
        /// one-shot “prime from history” helper
        /// This lets you rebuild VWAP from today’s session start → 
        /// now so you match TV immediately (no waiting for new bars).
        /// </summary>
        /// <param name="symbol"></param>
        /// <param name="barsAsc"></param>
        public void PrimeFromHistory(string symbol, IEnumerable<AggregatedBar> barsAsc)
        {
            if (!_states.TryGetValue(symbol, out var st))
                _states[symbol] = st = new State();

            using var e = barsAsc.GetEnumerator();
            if (!e.MoveNext()) return;

            st.Reset(GetAnchorInstantEt(e.Current));

            do
            {
                var b = e.Current;
                if (NeedsReset(b, st))
                    st.Reset(GetAnchorInstantEt(b));

                Accumulate(st, b);         // ← uses b.TypicalPrice
                st.LastBarEndEt = b.EndEt;
            }
            while (e.MoveNext());
        }


    }
}
