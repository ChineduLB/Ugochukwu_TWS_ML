using log4net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using ScalpingMlLabeler.Data;
using System.Diagnostics;
using Ugochukwu_TWS_CS.ML.Models;
using Ugochukwu_TWS_CS.ML.Options;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ML.Services
{
    public sealed class LabelingJob
    {
        private readonly ISqlBarSource _source;
        private readonly IOfflineRuleFacade _rules;
        private readonly IConfiguration _configuration;
        private readonly BarSourceOptions _barOpt;
        private readonly LabelingOptions _labelOpt;
        private readonly ILog _log = LogManager.GetLogger(typeof(LabelingJob));

        public LabelingJob(
            ISqlBarSource source,
            IOfflineRuleFacade rules,
            IOptions<BarSourceOptions> barOpt,
            IOptions<LabelingOptions> labelOpt,
            IConfiguration configuration)
        {
            _source = source;
            _rules = rules;
            _configuration = configuration;
            _barOpt = barOpt.Value;
            _labelOpt = labelOpt.Value;
        }

        private sealed class PendingEvent
        {
            public string Symbol = "";
            public DateTime EntryTime;
            public string RuleName = "";
            public bool IsLong;
            public double EntryPrice;
            public double TP;
            public double SL;
            public int Remaining;

            // snapshot columns to persist with the label
            public double? VWAP, UpperVwap, LowerVwap, EmaShort, EmaMid, RSI, ATR, RVOL;
            public bool HasBbo;
            public double? RealSpreadFraction;
            public double SpreadFraction_Final;
            public string? OrderBookBias;
            public double? ObiImbalance;
            public double? LastTradedPrice;
        }

        // ---------- Public entrypoints ----------

        // Baseline: explicit time range
        public async Task<string> RunAsync(
            string[] symbols,
            DateTime? startEst = null,
            DateTime? endEst = null,
            string? _ = null,
            CancellationToken ct = default)
        {
            EnsureRulesBound();

            var syms = symbols is { Length: > 0 } ? symbols : _barOpt.Symbols;
            var start = startEst ?? _barOpt.StartEst;
            var end = endEst ?? _barOpt.EndEst;

            // Split L2 rules into a short recent window; run others over full range.
            return await RunWithL2SplitAsync(
                syms,
                start,
                end,
                useHighRvolForL2: _configuration.GetValue("Labeling:L2UseHighRvol", false),
                l2RecentDays: _configuration.GetValue("Labeling:L2RecentDays", 60),
                l2MinAvgRvol: _configuration.GetValue<double?>("Labeling:L2MinAvgRVOL"),
                l2TopNPerSymbol: _configuration.GetValue<int?>("Labeling:L2TopNPerSymbol"),
                ct: ct);
        }

        // Weekly / High-RVOL: last N days, by threshold or Top-N per symbol
        public async Task<string> RunHighRvolAsync(
            string[] symbols,
            int daysBack,
            double? minAvgRvol,
            int? topNPerSymbol,
            CancellationToken ct = default)
        {
            EnsureRulesBound();

            var syms = symbols is { Length: > 0 } ? symbols : _barOpt.Symbols;

            _log.Info($"LabelingJob.RunHighRvolAsync: Symbols=[{string.Join(",", syms)}] DaysBack={daysBack} MinAvgRVOL={minAvgRvol} TopNPerSymbol={topNPerSymbol} Rules=[{string.Join(",", _labelOpt.Rules)}] @{DateTime.Now}");

            var bars = _source.StreamBarsHighRvolAsync(syms, daysBack, minAvgRvol, topNPerSymbol, ct);

            // Process ALL configured rules against this weekly/high-RVOL slice
            return await ProcessOrchestratedAsync(bars, _labelOpt.Rules, ct);
        }

        // ---------- Orchestrator that splits L2 from non-L2 ----------

        private async Task<string> RunWithL2SplitAsync(
            string[] syms,
            DateTime startEst,
            DateTime endEst,
            bool useHighRvolForL2,
            int l2RecentDays,
            double? l2MinAvgRvol,
            int? l2TopNPerSymbol,
            CancellationToken ct)
        {
            // Identify L2 rules by name (exact match keeps it simple and explicit)
            var l2Rules = _labelOpt.Rules.Where(r =>
                    string.Equals(r, "EvaluateLongEntryL2", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(r, "EvaluateShortEntryL2", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            var baseRules = _labelOpt.Rules.Where(r => !l2Rules.Contains(r, StringComparer.OrdinalIgnoreCase)).ToArray();

            _log.Info($"LabelingJob.RunWithL2SplitAsync: baseRules=[{string.Join(",", baseRules)}], l2Rules=[{string.Join(",", l2Rules)}], l2RecentDays={l2RecentDays}, useHighRvolForL2={useHighRvolForL2}");

            // Prepare shared sink + dedup set so we don't collide across passes
            var connStr = _configuration.GetConnectionString("TradingDb")
                ?? throw new InvalidOperationException("Missing ConnectionStrings:TradingDb");

            await using var sink = new DbLabelSink(connStr, tableName: "dbo.ML_Labels", batchSize: 10_000);
            var seen = new HashSet<(string Sym, DateTime T, string Rule)>();

            var sw = Stopwatch.StartNew();
            int processed = 0, didFire = 0, written = 0;

            // Pass 1: Non-L2 rules over full requested range
            if (baseRules.Length > 0)
            {
                _log.Info($"Pass 1 (Base rules): {startEst:o} → {endEst:o}");
                var barsBase = _source.StreamBarsAsync(syms, startEst, endEst, ct);
                (int p, int d, int w) = await ProcessCoreAsync(barsBase, baseRules, sink, seen, ct);
                processed += p; didFire += d; written += w;
            }

            // Pass 2: L2 rules over recent window (default 60 days), optionally high-RVOL filter
            if (l2Rules.Length > 0)
            {
                var l2Start = endEst.AddDays(-Math.Max(1, l2RecentDays));
                _log.Info($"Pass 2 (L2 rules): {l2Start:o} → {endEst:o} (useHighRvolForL2={useHighRvolForL2})");

                IAsyncEnumerable<BarRecord> barsL2 =
                    useHighRvolForL2
                        ? _source.StreamBarsHighRvolAsync(syms, daysBack: Math.Max(7, l2RecentDays), minAvgRvol: l2MinAvgRvol, topNPerSymbol: l2TopNPerSymbol, ct)
                        : _source.StreamBarsAsync(syms, l2Start, endEst, ct);

                (int p, int d, int w) = await ProcessCoreAsync(barsL2, l2Rules, sink, seen, ct);
                processed += p; didFire += d; written += w;
            }

            await sink.FlushAsync(ct);

            sw.Stop();
            _log.Info($"LabelingJob finished @{DateTime.Now}. Processed={processed}, DidFire={didFire}, RowsWritten={written}, TotalTime={sw.Elapsed:hh\\:mm\\:ss}");
            return "dbo.ML_Labels";
        }

        // ---------- Single-run path used by RunHighRvolAsync ----------

        private async Task<string> ProcessOrchestratedAsync(
            IAsyncEnumerable<BarRecord> bars,
            IEnumerable<string> activeRules,
            CancellationToken ct)
        {
            var connStr = _configuration.GetConnectionString("TradingDb")
                ?? throw new InvalidOperationException("Missing ConnectionStrings:TradingDb");

            await using var sink = new DbLabelSink(connStr, tableName: "dbo.ML_Labels", batchSize: 10_000);
            var seen = new HashSet<(string Sym, DateTime T, string Rule)>();

            var (processed, didFire, written) = await ProcessCoreAsync(bars, activeRules, sink, seen, ct);

            await sink.FlushAsync(ct);

            _log.Info($"LabelingJob (single-run) finished @{DateTime.Now}. Processed={processed}, DidFire={didFire}, RowsWritten={written}");
            return "dbo.ML_Labels";
        }

        // ---------- Core pipeline (shared across passes) ----------

        private async Task<(int processed, int didFire, int written)> ProcessCoreAsync(
            IAsyncEnumerable<BarRecord> bars,
            IEnumerable<string> activeRules,
            DbLabelSink sink,
            HashSet<(string Sym, DateTime T, string Rule)> seen,
            CancellationToken ct)
        {
            var rulesArray = activeRules.ToArray();
            if (rulesArray.Length == 0) return (0, 0, 0);

            var rulesForLog = string.Join(",", rulesArray);
            _log.Info($"ProcessCoreAsync: Rules=[{rulesForLog}]");

            int processed = 0, didFireCount = 0, writtenRows = 0;

            // Per-symbol sliding window (for building alerts)
            var windows = new Dictionary<string, Queue<HistoricalData>>(StringComparer.OrdinalIgnoreCase);

            // Per-symbol list of pending TP/SL resolutions
            var pending = new Dictionary<string, List<PendingEvent>>(StringComparer.OrdinalIgnoreCase);

            await foreach (var br in bars.WithCancellation(ct))
            {
                //if (processed == 0) 
                //    Debugger.Break(); // single step first row for inspection

                ct.ThrowIfCancellationRequested();
                processed++;

                if (processed <= 3) _log.Info(DumpBar(br));

                // Resolve any in-flight events for this symbol with the NEW bar
                if (pending.TryGetValue(br.Symbol, out var plist) && plist.Count > 0)
                {
                    writtenRows += await ResolvePendingOnBarAsync(seen, plist, br, sink, ct);
                }

                // Maintain a 5-bar window per symbol
                var hd = MapToHistorical(br);
                if (!windows.TryGetValue(br.Symbol, out var q))
                    windows[br.Symbol] = q = new Queue<HistoricalData>(5);

                q.Enqueue(hd);
                if (q.Count < 5) continue;
                while (q.Count > 5) q.Dequeue();

                // Hydrate BBO/OBI snapshots
                var bbo = BestBidOffer.FromBboQuote(BuildBbo(br));
                var obi = BuildObi(br);

                // Build alert (Bar4 is current)
                var alert = _rules.BuildOfflineAlert(q.ToList(), bbo, obi);
                alert.LastTradedPrice = br.LastTradedPrice > 0 ? br.LastTradedPrice : br.ClosePrice;
                alert.HCLOV = ComputeHclov(hd); // -1..+1

                // Evaluate each active rule (subset for this pass)
                foreach (var ruleName in rulesArray)
                {
                    var (didFire, isLong) = _rules.TryEvaluateRule(ruleName, alert);

                    if (!didFire)
                    {
                        await WriteUniqueAsync(
                            seen, sink,
                            symbol: br.Symbol,
                            barTime: br.BarTime,
                            ruleName: ruleName,
                            isLong: isLong,
                            didFire: false,
                            vwap: hd.VWAP, upperVwap: hd.UpperVwap, lowerVwap: hd.LowerVwap,
                            emaShort: hd.EmaShort, emaMid: hd.EmaMid, rsi: hd.RSI, atr: hd.ATR, rvol: hd.RVOL,
                            hasBbo: br.HasBbo,
                            realSpreadFrac: br.RealSpreadFraction,
                            spreadFinal: br.SpreadFraction_Final,
                            orderBookBias: br.OrderBookBias,
                            obiImb: br.ObiImbalance,
                            lastTradedPrice: (br.LastTradedPrice > 0 ? br.LastTradedPrice : br.ClosePrice),
                            label: 0,
                            ct: ct
                        );
                        writtenRows++;
                        continue;
                    }

                    didFireCount++;

                    // Fired → create a pending lookahead event (start checking from NEXT bar)
                    var cfg = ResolveRuleConfig(ruleName);
                    var entry = alert.LastTradedPrice > 0 ? alert.LastTradedPrice : br.ClosePrice;
                    var atr = hd.ATR;

                    var (tp, sl) = isLong
                        ? (entry + cfg.TpAtr * atr, entry - cfg.SlAtr * atr)
                        : (entry - cfg.TpAtr * atr, entry + cfg.SlAtr * atr);

                    var pe = new PendingEvent
                    {
                        Symbol = br.Symbol,
                        EntryTime = br.BarTime,
                        RuleName = ruleName,
                        IsLong = isLong,
                        EntryPrice = entry,
                        TP = tp,
                        SL = sl,
                        Remaining = cfg.LookaheadBars,

                        VWAP = hd.VWAP,
                        UpperVwap = hd.UpperVwap,
                        LowerVwap = hd.LowerVwap,
                        EmaShort = hd.EmaShort,
                        EmaMid = hd.EmaMid,
                        RSI = hd.RSI,
                        ATR = hd.ATR,
                        RVOL = hd.RVOL,
                        HasBbo = br.HasBbo,
                        RealSpreadFraction = br.RealSpreadFraction,
                        SpreadFraction_Final = br.SpreadFraction_Final,
                        OrderBookBias = br.OrderBookBias,
                        ObiImbalance = br.ObiImbalance,
                        LastTradedPrice = (br.LastTradedPrice > 0 ? br.LastTradedPrice : br.ClosePrice)
                    };

                    if (!pending.TryGetValue(br.Symbol, out var list))
                        pending[br.Symbol] = list = new List<PendingEvent>(32);

                    list.Add(pe);
                }
            }

            // Any unresolved pending events → label=0
            foreach (var kv in pending)
            {
                foreach (var pe in kv.Value)
                {
                    await WriteUniqueAsync(
                        seen, sink,
                        symbol: pe.Symbol,
                        barTime: pe.EntryTime,
                        ruleName: pe.RuleName,
                        isLong: pe.IsLong,
                        didFire: true,
                        vwap: pe.VWAP, upperVwap: pe.UpperVwap, lowerVwap: pe.LowerVwap,
                        emaShort: pe.EmaShort, emaMid: pe.EmaMid, rsi: pe.RSI, atr: pe.ATR, rvol: pe.RVOL,
                        hasBbo: pe.HasBbo,
                        realSpreadFrac: pe.RealSpreadFraction,
                        spreadFinal: pe.SpreadFraction_Final,
                        orderBookBias: pe.OrderBookBias,
                        obiImb: pe.ObiImbalance,
                        lastTradedPrice: pe.LastTradedPrice,
                        label: 0,
                        ct: ct
                    );
                    writtenRows++;
                }
            }

            return (processed, didFireCount, writtenRows);
        }

        // ---------- Helpers ----------

        private void EnsureRulesBound()
        {
            if (_labelOpt.Rules == null || _labelOpt.Rules.Length == 0)
                _labelOpt.Rules = _configuration.GetSection("Labeling:Rules").Get<string[]>() ?? Array.Empty<string>();
        }

        private static bool TryMarkSeen(HashSet<(string, DateTime, string)> seen, string s, DateTime t, string r)
            => seen.Add((s, t, r));

        private static async Task WriteUniqueAsync(
            HashSet<(string, DateTime, string)> seen,
            DbLabelSink sink,
            string symbol, DateTime barTime, string ruleName,
            bool isLong, bool didFire,
            double? vwap, double? upperVwap, double? lowerVwap, double? emaShort, double? emaMid, double? rsi, double? atr, double? rvol,
            bool hasBbo, double? realSpreadFrac, double spreadFinal, string? orderBookBias, double? obiImb,
            double? lastTradedPrice, short label,
            CancellationToken ct)
        {
            if (!TryMarkSeen(seen, symbol, barTime, ruleName)) return;
            await sink.WriteRowAsync(symbol, barTime, ruleName, isLong, didFire,
                vwap, upperVwap, lowerVwap, emaShort, emaMid, rsi, atr, rvol,
                hasBbo, realSpreadFrac, spreadFinal, orderBookBias, obiImb,
                lastTradedPrice, label, ct);
        }

        private static async Task<int> ResolvePendingOnBarAsync(
            HashSet<(string, DateTime, string)> seen,
            List<PendingEvent> plist,
            BarRecord br,
            DbLabelSink sink,
            CancellationToken ct)
        {
            if (plist.Count == 0) return 0;

            int wrote = 0;

            for (int i = plist.Count - 1; i >= 0; i--)
            {
                var pe = plist[i];

                if (br.BarTime <= pe.EntryTime) continue;

                bool slHit, tpHit;
                if (pe.IsLong)
                {
                    slHit = br.LowPrice <= pe.SL;
                    tpHit = br.HighPrice >= pe.TP;
                }
                else
                {
                    slHit = br.HighPrice >= pe.SL;
                    tpHit = br.LowPrice <= pe.TP;
                }

                short? label = null;
                if (slHit && tpHit) label = -1; // tie → SL first
                else if (slHit) label = -1;
                else if (tpHit) label = +1;

                if (label.HasValue)
                {
                    await WriteUniqueAsync(
                        seen, sink,
                        symbol: pe.Symbol,
                        barTime: pe.EntryTime,
                        ruleName: pe.RuleName,
                        isLong: pe.IsLong,
                        didFire: true,
                        vwap: pe.VWAP, upperVwap: pe.UpperVwap, lowerVwap: pe.LowerVwap,
                        emaShort: pe.EmaShort, emaMid: pe.EmaMid, rsi: pe.RSI, atr: pe.ATR, rvol: pe.RVOL,
                        hasBbo: pe.HasBbo,
                        realSpreadFrac: pe.RealSpreadFraction,
                        spreadFinal: pe.SpreadFraction_Final,
                        orderBookBias: pe.OrderBookBias,
                        obiImb: pe.ObiImbalance,
                        lastTradedPrice: pe.LastTradedPrice,
                        label: label.Value,
                        ct: ct
                    );
                    wrote++;
                    plist.RemoveAt(i);
                    continue;
                }

                // not resolved yet—decrement and possibly expire to 0
                pe.Remaining--;
                if (pe.Remaining <= 0)
                {
                    await WriteUniqueAsync(
                        seen, sink,
                        symbol: pe.Symbol,
                        barTime: pe.EntryTime,
                        ruleName: pe.RuleName,
                        isLong: pe.IsLong,
                        didFire: true,
                        vwap: pe.VWAP, upperVwap: pe.UpperVwap, lowerVwap: pe.LowerVwap,
                        emaShort: pe.EmaShort, emaMid: pe.EmaMid, rsi: pe.RSI, atr: pe.ATR, rvol: pe.RVOL,
                        hasBbo: pe.HasBbo,
                        realSpreadFrac: pe.RealSpreadFraction,
                        spreadFinal: pe.SpreadFraction_Final,
                        orderBookBias: pe.OrderBookBias,
                        obiImb: pe.ObiImbalance,
                        lastTradedPrice: pe.LastTradedPrice,
                        label: 0,
                        ct: ct
                    );
                    wrote++;
                    plist.RemoveAt(i);
                }
            }

            return wrote;
        }

        private LabelRuleConfig ResolveRuleConfig(string ruleName)
        {
            var look = _labelOpt.LookaheadBars;
            var tp = _labelOpt.TpAtr;
            var sl = _labelOpt.SlAtr;

            if (_labelOpt.RuleOverrides != null &&
                _labelOpt.RuleOverrides.TryGetValue(ruleName, out var ovr))
            {
                if (ovr.LookaheadBars.HasValue) look = ovr.LookaheadBars.Value;
                if (ovr.TpAtr.HasValue) tp = ovr.TpAtr.Value;
                if (ovr.SlAtr.HasValue) sl = ovr.SlAtr.Value;
            }

            return new LabelRuleConfig(look, tp, sl);
        }

        private static double ComputeHclov(HistoricalData h)
        {
            var range = h.HighPrice - h.LowPrice;
            if (range <= 0) return 0;
            var clv = (h.ClosePrice - h.LowPrice - (h.HighPrice - h.ClosePrice)) / range; // -1..+1
            return Math.Clamp(clv, -1, 1);
        }

        private static HistoricalData MapToHistorical(BarRecord br) => new HistoricalData
        {
            Symbol = br.Symbol,
            BarTime = br.BarTime,
            OpenPrice = br.OpenPrice,
            HighPrice = br.HighPrice,
            LowPrice = br.LowPrice,
            ClosePrice = br.ClosePrice,
            LastTradedPrice = br.LastTradedPrice > 0 ? br.LastTradedPrice : br.ClosePrice,
            Volume = br.Volume,
            VWAP = br.VWAP,
            UpperVwap = br.UpperVwap,
            LowerVwap = br.LowerVwap,
            EmaShort = br.EmaShort,
            EmaMid = br.EmaMid,
            RSI = br.RSI,
            ATR = br.ATR,
            RVOL = br.RVOL,

            ObiImbalance = br.ObiImbalance,
            ObiTotalBidVolume = br.ObiTotalBidVolume,
            ObiTotalAskVolume = br.ObiTotalAskVolume,
            ObiTimestampUtc = br.ObiTimestampUtc,
            OrderBookBias = br.OrderBookBias,
            BaseObiThreshold = br.BaseObiThreshold,
            AdjustedObiThreshold = br.AdjustedObiThreshold,
            MaxSpreadFrac = br.MaxSpreadFrac,
            AvgSpreadFrac = br.AvgSpreadFrac,
            TotalVolumeObi = br.TotalVolumeObi
        };

        private static BboQuote BuildBbo(BarRecord br) => new BboQuote
        {
            Bid = br.BestBidPrice,
            Ask = br.BestAskPrice,
            BidSize = (decimal)br.BestBidSize,
            AskSize = (decimal)br.BestAskSize,
            LastBidUpdate = br.ObiTimestampUtc ?? br.BarTime,
            LastAskUpdate = br.ObiTimestampUtc ?? br.BarTime
        };

        private static OrderBookImbalanceResult BuildObi(BarRecord br) => new OrderBookImbalanceResult
        {
            Imbalance = br.ObiImbalance,
            TotalBidVolume = br.ObiTotalBidVolume,
            TotalAskVolume = br.ObiTotalAskVolume,
            Timestamp = br.ObiTimestampUtc ?? br.BarTime,
            OrderBookBias = br.OrderBookBias ?? "Not Set",
            BaseObiThreshold = br.BaseObiThreshold,
            AdjustedObiThreshold = br.AdjustedObiThreshold,
            MaxSpreadFrac = br.MaxSpreadFrac,
            AvgSpreadFrac = br.AvgSpreadFrac,
            TotalVolume = br.TotalVolumeObi
        };

        private static string DumpBar(BarRecord b) =>
            $"BAR {b.Symbol} {b.BarTime:yyyy-MM-dd HH:mm:ss} | O:{b.OpenPrice} H:{b.HighPrice} L:{b.LowPrice} C:{b.ClosePrice} " +
            $"VWAP:{b.VWAP} U:{b.UpperVwap} L:{b.LowerVwap} EmaS:{b.EmaShort} EmaM:{b.EmaMid} RSI:{b.RSI} ATR:{b.ATR} RVOL:{b.RVOL} " +
            $"HasBbo:{b.HasBbo} Bid:{b.BestBidPrice}x{b.BestBidSize} Ask:{b.BestAskPrice}x{b.BestAskSize} " +
            $"SpreadF:{b.SpreadFraction_Final} ObiImb:{b.ObiImbalance} Bias:{b.OrderBookBias} LTP:{b.LastTradedPrice}";

        private readonly record struct LabelRuleConfig(int LookaheadBars, double TpAtr, double SlAtr);
    }
}
