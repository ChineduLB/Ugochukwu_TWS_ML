using DocumentFormat.OpenXml.Drawing.Charts;
using log4net;
using Microsoft.Extensions.Options;
using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.Services
{
    public sealed class IndicatorEngine
    {
        private readonly IndicatorConfig _cfg;
        private readonly AnchoredVwapCalculator _vwap;
        private readonly L2UpdateCache _l2DataSvc;
        private static ILog logger = LogManager.GetLogger(typeof(IndicatorEngine));

        // 👇 Per-symbol indicator state bag
        private sealed class SymbolState
        {
            public Ema EmaShort;
            public Ema EmaMid;
            public WilderRsi Rsi;
            public Atr Atr;
            public RollingWindow Volumes;   // for RVOL baseline
            public RollingWindow Prices;    // for StdDev bands

            public SymbolState(IndicatorConfig cfg)
            {
                EmaShort = new Ema(cfg.EmaShortPeriod);
                EmaMid = new Ema(cfg.EmaMidPeriod);
                Rsi = new WilderRsi(cfg.RsiPeriod);
                Atr = new Atr(cfg.AtrPeriod);
                Volumes = new RollingWindow(cfg.RvolLookbackBars);
                Prices = new RollingWindow(Math.Max(10, cfg.RvolLookbackBars));
            }
        }

        /// <summary>
        /// Symbol State bag contains EMA, RSI, ATR, 
        /// </summary>
        private readonly Dictionary<string, SymbolState> _symbolStates = new(StringComparer.OrdinalIgnoreCase);

        public IndicatorEngine(IOptions<IndicatorConfig> cfg, AnchoredVwapCalculator vwap, L2UpdateCache l2DataSvc)
        {
            _cfg = cfg.Value;
            _vwap = vwap;
            _l2DataSvc = l2DataSvc;
        }

        public TradeAlert BuildAlert(AggregatedBar bar)
        {
            if (!_symbolStates.TryGetValue(bar.Symbol, out var s))
            {
                s = new SymbolState(_cfg);
                _symbolStates[bar.Symbol] = s;
            }

            // VWAP (ET anchored, per symbol handled inside calculator)
            var vwap = _vwap.OnBarClosed(bar) ?? bar.Close;

            // EMA short/mid
            var emaS = s.EmaShort.Update(bar.Close);
            var emaM = s.EmaMid.Update(bar.Close);

            // RSI
            var rsi = s.Rsi.Update(bar.Close) ?? 50.0;

            // ATR
            var atr = s.Atr.Update(bar.High, bar.Low, bar.Close) ?? s.Atr.Value ?? 0.0;

            // --- RVOL: current volume / SMA(prev N volumes), N=_l2Cfg.RvolLookbackBars ---
            double? rvol = null;
            int n = _cfg.RvolLookbackBars;

            // s.Volumes should be a fixed-capacity window of size N over *completed* bars.
            // IMPORTANT: compute RVOL *before* adding the current bar's volume.
            if (s.Volumes.Count >= n)
            {
                var baseVol = s.Volumes.SMA;        // SMA of the last N volumes (all prior to this bar)
                rvol = baseVol > 0 ? bar.Volume / baseVol : (double?)null;
            }
            else
            {
                rvol = null; // not warmed up yet (same as TV early behavior)
            }
            // slide the window after computing RVOL
            s.Volumes.Add(bar.Volume);               

            // StdDev tracker for StdDev bands
            s.Prices.Add(bar.Close);
            var std = s.Prices.StdDev;

            // Bands
            double upper, lower;
            if (_cfg.BandMode == VwapBandMode.AtrMultiple)
            {
                var band = _cfg.BandK * atr;
                upper = vwap + band; lower = vwap - band;
            }
            else
            {
                var sessionStd = _vwap.GetCurrentSessionStdDev(bar.Symbol) ?? 0.0;
                var band = _cfg.BandK * sessionStd;
                upper = vwap + band; lower = vwap - band;
            }

            // For scalping without L2, HCLOV gives a clean candle-structure signal
            // Long bias prefers HCLOV closer to +1 (close near high).
            // Short bias prefers HCLOV closer to -1 (close near low)
            double hclov = ComputeHclov(bar.High, bar.Low, bar.Close);


            TradeAlert alert = new TradeAlert
            {
                Passphrase = "Obinna@20009", 
                Account = "DU4960545",
                Exchange = "SMART",
                Description = "IBKR GEN ALERT",
                SecType = "STK",
                DataType = "STK",
                Currency = "USD",
                Tif = "GTC",
                Interval = 1,

                Ticker = bar.Symbol,
                Symbol = bar.Symbol,
                BarTimeEt = bar.EndEt,
                Timenow = bar.EndEt.DateTime.ToString(),
                Time = bar.EndEt.DateTime.ToString(),

                Open = bar.Open,
                High = bar.High,
                Low = bar.Low,
                Close = bar.Close,
                Price = bar.Close,
                Volume = bar.Volume,

                RSI = rsi,
                RVOL = rvol ?? 1.0,
                VWAP = vwap,
                UpperVWAP = upper,
                LowerVWAP = lower,
                EmaShort = emaS,
                EmaMid = emaM,
                ATR = atr,

                HCLOV = hclov,
                CorrelationId = $"{bar.Symbol}-{bar.EndEt:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}",
            };

            // Add BBO
            BestBidOffer? bbo = _l2DataSvc.GetBestBidOffer(bar.Symbol);
            if (bbo == null)
                logger.Warn($"IndicatorEngine - BBO is null for {bar.Symbol}");
            else
                logger.Warn($"IndicatorEngine - BBO is available for {bar.Symbol}, Bid: {bbo.BestBidSize}, " +
                    $"Ask: {bbo.BestAskPrice}, BidSize: {bbo.BestBidSize}, AskSize: {bbo.BestAskSize}");

            alert.Bbo = bbo != null
                        ? new BboQuote
                        {
                            Bid = bbo.BestBidPrice,
                            BidSize = bbo.BestBidSize,
                            Ask = bbo.BestAskPrice,
                            AskSize = bbo.BestAskSize,
                            LastAskUpdate = bbo.Timestamp,
                            LastBidUpdate = bbo.Timestamp,
                        }
                        : null;


            // Add Obi Imbalance
            bool isExtendedHours = MarketClock.IsOutSideTradingHours();
            OrderBookImbalanceResult obiNow = _l2DataSvc.GetObiForEvaluation(alert, isExtendedHours);
            alert.ObiSnapshot = obiNow != null ? obiNow : new OrderBookImbalanceResult();
            alert.ObiSnapshotTimestamp = obiNow?.Timestamp;

            return alert;
        }

        public static double ComputeHclov(double high, double low, double close)
        {
            double range = high - low;
            if (range <= 0) return 0.0; // flat/invalid bar
            return Math.Round(((close - low) - (high - close)) / range, 4);  // in [-1, +1]
                                                              // equivalently: return (2 * close - high - low) / range;
        }

        /// <summary>
        /// This replays historical bars in order to rebuild EMA/RSI/ATR/RVOL state before live bars arrive.
        /// We don’t need to compute RVOL during warmup; we just ensure the window contains the last N prior
        /// volumes so the very next live BuildAlert computes RVOL like TradingView.
        /// </summary>
        /// <param name="bar"></param>
        public void WarmFromBar(AggregatedBar bar)
        {
            if (!_symbolStates.TryGetValue(bar.Symbol, out var s))
            {
                s = new SymbolState(_cfg);
                _symbolStates[bar.Symbol] = s;
            }

            // Advance VWAP state (does not emit; just internal calc)
            _vwap.OnBarClosed(bar);

            // EMA/RSI/ATR
            _ = s.EmaShort.Update(bar.Close);
            _ = s.EmaMid.Update(bar.Close);
            _ = s.Rsi.Update(bar.Close);
            _ = s.Atr.Update(bar.High, bar.Low, bar.Close);

            // RVOL baseline window (we only need the window primed)
            s.Volumes.Add(bar.Volume);

            // Optional: your rolling prices window if used elsewhere
            s.Prices.Add(bar.Close);
        }


    }
}
