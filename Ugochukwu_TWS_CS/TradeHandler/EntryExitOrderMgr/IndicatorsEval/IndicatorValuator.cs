using DocumentFormat.OpenXml.Vml;
using log4net;
using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.VwapEval;

namespace Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.IndicatorsEval
{
    /// <summary>
    /// Compute BBO spread fraction (ask–bid)/mid.
    /// Gate by your existing SpreadPolicy max (uses symbol, ATR, Close, and MarketClock.IsOutSideTradingHours()).
    /// Add a BBO score component to the overall score.
    /// Tighten the VWAP side/band check by also requiring ask/bid vs VWAP bands (ask≤UpperVWAP for longs; 
    /// bid≥LowerVWAP for shorts) when bands exist.
    /// Keep total weights at 1.00 by introducing wBBO = 0.10 and trimming VWAP (0.25→0.20) and Candle (0.15→0.10).
    /// </summary>
    public class IndicatorValuator
    {
        private static readonly ILog logger = LogManager.GetLogger(typeof(IndicatorValuator));
        /// <summary>
        /// Evaluate Long Entry using Indicators -  RSI, RVOL, EMA, VWAP, ATR, Candle Body etc.
        /// </summary>
        public static IndicatorValidationDetail ValidateIndicatorsLong(TradeAlert alert)
        {
            var cfg = TradedSymbolConfig.GetSymbolProfile(alert.Symbol);

            double atrPct = Pct(alert.ATR, alert.Close);
            double vwap = alert.VWAP;
            double vwapDist = vwap > 0 ? Math.Abs(alert.Close - vwap) / vwap : double.PositiveInfinity;
            double body = Math.Max(0.0, alert.Close - alert.Open);
            double bodyAtr = alert.ATR > 0 ? body / alert.ATR : 0.0;
            double clv01 = Clv01(alert.HCLOV);
            bool emaAlign = !cfg.RequireEmaAlignment || alert.EmaShort >= alert.EmaMid;

            bool isExt = MarketClock.IsOutSideTradingHours();

            double vwapDistancePct = double.IsInfinity(vwapDist) ? 9.99 : Math.Round(vwapDist, 4);

            double? bboSpreadFrac = null; double bboCap = 0.0;
            double? bestBid = null, bestAsk = null;

            bool bboOk = false; // BBO spread
            if (!VwapUtils.TryValidateBboSpread(alert, true, out bboOk, out bboSpreadFrac, out bboCap,
                          out bestBid, out bestAsk, out var bboHardGate))
                return bboHardGate!;


            // ---------- Boolean evaluations ----------
            // RVOL
            bool rvolOk = alert.RVOL >= cfg.MinRvol;

            // RSI long zone
            bool rsiBullZone = alert.RSI >= cfg.RsiLongMin && alert.RSI <= cfg.RsiLongMax;
            bool rsiOk = rsiBullZone;

            // ATR window
            bool atrOk = atrPct >= cfg.AtrPctMin && atrPct <= cfg.AtrPctMax;

            // VWAP side & band for longs
            bool hasBands = alert.UpperVWAP > 0;
            bool vwapSideOk = vwap > 0 && alert.Close >= vwap;
            bool vwapBandOk = !hasBands || alert.Close <= alert.UpperVWAP;
            bool askWithinBand = !hasBands || !bestAsk.HasValue || bestAsk.Value <= alert.UpperVWAP;
            bool vwapOk = vwapSideOk && vwapBandOk && askWithinBand;


            // Candle “wide body”
            bool candleBodyWide = bodyAtr >= cfg.MinBodyToAtr;
            // Optional: include CLV weight softly — but CandleOk remains boolean:
            bool candleOk = candleBodyWide;

            // EMA alignment
            bool emaAligned = emaAlign;
            bool emaOk = emaAligned;


            // ---------- Keep a telemetry score (unchanged weights) ----------
            double rvolScore = Clip01((alert.RVOL - cfg.MinRvol) / 0.8);
            double rsiMid = 0.5 * (cfg.RsiLongMin + cfg.RsiLongMax);
            double rsiHalfW = Math.Max(1e-6, cfg.RsiLongMax - rsiMid);
            double rsiScore = 1.0 - Clip01(Math.Abs(alert.RSI - rsiMid) / rsiHalfW);

            double atrCore = atrOk ? 1.0 : 0.0;
            double atrSoft = atrPct < cfg.AtrPctMin
                ? Clip01(1.0 - (cfg.AtrPctMin - atrPct) / (0.5 * cfg.AtrPctMin + 1e-9))
                : Clip01(1.0 - (atrPct - cfg.AtrPctMax) / (0.25 * cfg.AtrPctMax + 1e-9));
            double atrScore = Math.Max(atrCore, 0.5 * atrSoft);

            double distScore = vwap > 0 ? Clip01(1.0 - vwapDist / cfg.MaxVwapDistancePct) : 0.0;
            double vwapScore = vwapOk ? distScore : 0.0;

            double bodyScore = Clip01(bodyAtr / cfg.MinBodyToAtr);
            double clvScore = alert.Close >= alert.Open ? clv01 : 0.0;
            double candleScore = 0.7 * bodyScore + 0.3 * clvScore;

            double emaScore = emaOk ? 1.0 : 0.0;

            double bboScore = 1.0;
            if (bboSpreadFrac.HasValue) bboScore = Clip01(1.0 - (bboSpreadFrac.Value / Math.Max(1e-9, bboCap)));

            const double wRVOL = 0.20, wRSI = 0.15, wATR = 0.15, wVWAP = 0.25, wCandle = 0.10, wEMA = 0.05, wBBO = 0.10;
            double score = wRVOL * rvolScore + wRSI * rsiScore + wATR * atrScore
                         + wVWAP * vwapScore + wCandle * candleScore + wEMA * emaScore + wBBO * bboScore;
            double finalScore = Math.Round(score, 3);


            // IndicatorValidationDetail has OverallOk Attribute
            bool overallOk = bboOk && rvolOk && rsiOk && atrOk && vwapOk && candleOk && emaOk;

            string msg = $"ValidateIndicatorsLong {alert.Symbol} | BOOLS: OverallOk: {overallOk} BBO:{bboOk} RVOL:{rvolOk} RSI:{rsiOk}(bull:{rsiBullZone}) ATR:{atrOk} " +
                    $"VWAP:{vwapOk}(side:{vwapSideOk},band:{vwapBandOk}) Candle:{candleOk}(wide:{candleBodyWide}), BodyAtrRatio: {bodyAtr}, EMA:{emaOk}(aligned:{emaAligned}) | " +
                    $"FinalScore:{finalScore} rvolScore:{rvolScore:F2} rsiScore:{rsiScore:F2} atrScore:{atrScore:F2} vwapScore:{vwapScore:F2} " +
                    $"candleScore:{candleScore:F2} emaScore:{emaScore:F2} bboScore:{bboScore:F2} | " +
                    $"RVOL:{alert.RVOL} ATR:{alert.ATR} RSI:{alert.RSI} VWAP:{alert.VWAP} EmaS:{alert.EmaShort} EmaM:{alert.EmaMid} " +
                    $"HCLOV:{alert.HCLOV} Close:{alert.Close} UpperVWAP:{alert.UpperVWAP} LowerVWAP:{alert.LowerVWAP} " +
                    (bboSpreadFrac.HasValue ? $"| BBO Bid:{bestBid:F4} Ask:{bestAsk:F4} SpreadFrac:{bboSpreadFrac.Value:F6} Cap:{bboCap:F6}" : "| BBO:N/A, ");

            logger.Info(msg);

            return new IndicatorValidationDetail
            {
                // primary booleans
                BboOk = bboOk,
                RvolOk = rvolOk,
                RsiOk = rsiOk,
                AtrOk = atrOk,
                VwapOk = vwapOk,
                CandleOk = candleOk,
                EmaOk = emaOk,
                OverallOk = overallOk,

                // NEW descriptive flags
                RsiBullZone = rsiBullZone,
                RsiBearZone = false,
                CandleBodyWide = candleBodyWide,
                VwapSideOk = vwapSideOk,
                VwapBandOk = vwapBandOk,
                EmaAligned = emaAligned,

                // metrics
                Rvol = alert.RVOL,
                Rsi = alert.RSI,
                AtrPct = atrPct,
                VwapDistancePct = vwapDistancePct,
                Body = body,
                BodyAtrRatio = bodyAtr,
                EmaShort = alert.EmaShort,
                EmaMid = alert.EmaMid,

                // telemetry
                Score = finalScore,
                Reason = msg
            };
        }




        /// <summary>
        /// Evaluate Short Entry using Indicators -  RSI, RVOL, EMA, VWAP, ATR, Candle Body etc.
        /// </summary>
        /// <summary>
        /// Evaluate Short Entry using Indicators -  RSI, RVOL, EMA, VWAP, ATR, Candle Body etc.
        /// </summary>
        public static IndicatorValidationDetail ValidateIndicatorsShort(TradeAlert alert)
        {
            var cfg = TradedSymbolConfig.GetSymbolProfile(alert.Symbol);

            double atrPct = Pct(alert.ATR, alert.Close);
            double vwap = alert.VWAP;
            double vwapDist = vwap > 0 ? Math.Abs(alert.Close - vwap) / vwap : double.PositiveInfinity;
            double body = Math.Max(0.0, alert.Open - alert.Close); // red body
            double bodyAtr = alert.ATR > 0 ? body / alert.ATR : 0.0;
            double clv01 = Clv01(alert.HCLOV);
            bool emaAlign = !cfg.RequireEmaAlignment || alert.EmaShort <= alert.EmaMid;
            double vwapDistancePct = double.IsInfinity(vwapDist) ? 9.99 : Math.Round(vwapDist, 4);

            bool isExt = MarketClock.IsOutSideTradingHours();
            double? bboSpreadFrac = null; double bboCap = 0.0;
            double? bestBid = null, bestAsk = null;

            // Validate BBO Spread
            bool bboOk = false;
            if (!VwapUtils.TryValidateBboSpread(alert, false, out bboOk, out bboSpreadFrac, out bboCap,
                           out bestBid, out bestAsk, out var bboHardGate))
                return bboHardGate!;



            // ---------- Boolean evaluations ----------
            bool rvolOk = alert.RVOL >= cfg.MinRvol;

            // RSI short zone
            bool rsiBearZone = alert.RSI >= cfg.RsiShortMin && alert.RSI <= cfg.RsiShortMax;
            bool rsiOk = rsiBearZone;

            bool atrOk = atrPct >= cfg.AtrPctMin && atrPct <= cfg.AtrPctMax;

            // VWAP side/band for shorts
            bool vwapSideOk = vwap > 0 && alert.Close <= vwap;
            bool vwapBandOk = alert.LowerVWAP > 0 && alert.Close >= alert.LowerVWAP;
            bool bidWithinBand = !bestBid.HasValue || alert.LowerVWAP <= 0 || bestBid.Value >= alert.LowerVWAP;
            bool vwapOk = vwapSideOk && vwapBandOk && bidWithinBand;

            bool candleBodyWide = bodyAtr >= cfg.MinBodyToAtr;
            bool candleOk = candleBodyWide;

            bool emaAligned = emaAlign;
            bool emaOk = emaAligned;

            // ---------- Keep telemetry score (unchanged) ----------
            double rvolScore = Clip01((alert.RVOL - cfg.MinRvol) / 0.8);
            double rsiMid = 0.5 * (cfg.RsiShortMin + cfg.RsiShortMax);
            double rsiHalfW = Math.Max(1e-6, cfg.RsiShortMax - rsiMid);
            double rsiScore = 1.0 - Clip01(Math.Abs(alert.RSI - rsiMid) / rsiHalfW);

            double atrCore = atrOk ? 1.0 : 0.0;
            double atrSoft = atrPct < cfg.AtrPctMin
                ? Clip01(1.0 - (cfg.AtrPctMin - atrPct) / (0.5 * cfg.AtrPctMin + 1e-9))
                : Clip01(1.0 - (atrPct - cfg.AtrPctMax) / (0.25 * cfg.AtrPctMax + 1e-9));
            double atrScore = Math.Max(atrCore, 0.5 * atrSoft);

            double distScore = vwap > 0 ? Clip01(1.0 - vwapDist / cfg.MaxVwapDistancePct) : 0.0;
            double vwapScore = vwapOk ? distScore : 0.0;

            double bodyScore = Clip01(bodyAtr / cfg.MinBodyToAtr);
            double clvScore = alert.Close <= alert.Open ? 1.0 - clv01 : 0.0;
            double candleScore = 0.7 * bodyScore + 0.3 * clvScore;

            double emaScore = emaOk ? 1.0 : 0.0;

            double bboScore = 1.0;
            if (bboSpreadFrac.HasValue) bboScore = Clip01(1.0 - (bboSpreadFrac.Value / Math.Max(1e-9, bboCap)));

            const double wRVOL = 0.20, wRSI = 0.15, wATR = 0.15, wVWAP = 0.25, wCandle = 0.10, wEMA = 0.05, wBBO = 0.10;
            double score = wRVOL * rvolScore + wRSI * rsiScore + wATR * atrScore
                         + wVWAP * vwapScore + wCandle * candleScore + wEMA * emaScore + wBBO * bboScore;
            double finalScore = Math.Round(score, 3);


            // IndicatorValidationDetail has OverallOk Attribute
            bool overallOk = bboOk && rvolOk && rsiOk && atrOk && vwapOk && candleOk && emaOk;

            string msg = $"ValidateIndicatorsShort {alert.Symbol} | BOOLS: OverallOk: {overallOk}, BBO:{bboOk} RVOL:{rvolOk} RSI:{rsiOk}(bear:{rsiBearZone}) ATR:{atrOk} " +
                    $"VWAP:{vwapOk}(side:{vwapSideOk},band:{vwapBandOk}) Candle:{candleOk}(wide:{candleBodyWide}), BodyAtrRatio: {bodyAtr}, EMA:{emaOk}(aligned:{emaAligned}) | " +
                    $"FinalScore:{finalScore} rvolScore:{rvolScore:F2} rsiScore:{rsiScore:F2} atrScore:{atrScore:F2} vwapScore:{vwapScore:F2} " +
                    $"candleScore:{candleScore:F2} emaScore:{emaScore:F2} bboScore:{bboScore:F2} | " +
                    $"RVOL:{alert.RVOL} ATR:{alert.ATR} RSI:{alert.RSI} VWAP:{alert.VWAP} EmaS:{alert.EmaShort} EmaM:{alert.EmaMid} " +
                    $"HCLOV:{alert.HCLOV} Close:{alert.Close} LowerVWAP:{alert.LowerVWAP} UpperVWAP:{alert.UpperVWAP} " +
                    (bboSpreadFrac.HasValue ? $"| BBO Bid:{bestBid:F4} Ask:{bestAsk:F4} SpreadFrac:{bboSpreadFrac.Value:F6} Cap:{bboCap:F6}" : "| BBO:N/A, ");

            logger.Info(msg);

            return new IndicatorValidationDetail
            {
                BboOk = bboOk,
                RvolOk = rvolOk,
                RsiOk = rsiOk,
                AtrOk = atrOk,
                VwapOk = vwapOk,
                CandleOk = candleOk,
                EmaOk = emaOk,
                OverallOk = overallOk,

                RsiBullZone = false,
                RsiBearZone = rsiBearZone,
                CandleBodyWide = candleBodyWide,
                VwapSideOk = vwapSideOk,
                VwapBandOk = vwapBandOk,
                EmaAligned = emaAligned,

                Rvol = alert.RVOL,
                Rsi = alert.RSI,
                AtrPct = atrPct,
                VwapDistancePct = vwapDistancePct,
                Body = body,
                BodyAtrRatio = bodyAtr,
                EmaShort = alert.EmaShort,
                EmaMid = alert.EmaMid,

                Score = finalScore,
                Reason = msg

            };
        }





        private static double Pct(double num, double den) => den > 0 ? num / den : 0;
        private static double Clip01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
        // CLV/HCLOV expected in [-1, +1]. If your field is 0..1 just re-map accordingly.
        private static double Clv01(double hclov) => Clip01(0.5 * (hclov + 1.0)); // -1..+1 -> 0..1




    }
}
