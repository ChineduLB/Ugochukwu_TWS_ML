using log4net;
using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.VwapEval
{
    public class VwapUtils
    {
        public static ILog logger = LogManager.GetLogger(typeof(VwapUtils));
        public static bool IsCurling(PositionType positionType, TradeAlert Alert)
        {
            var result = false;
            SymbolConfig Profile = GetSymbolProfile(Alert.Symbol);

            if (positionType == PositionType.Long)
            {
                bool curlingUp = Alert.VWAP > Alert.Bar1.VWAP
                    && Alert.Bar1.VWAP > Alert.Bar2.VWAP
                    && Alert.Price > Alert.VWAP;

                if (curlingUp && Alert.RSI > Profile.MinRSI)
                    result = true;
            }
            else if (positionType == PositionType.Short)
            {
                bool curlingDown = Alert.VWAP < Alert.Bar1.VWAP
                    && Alert.Bar1.VWAP < Alert.Bar2.VWAP
                    && Alert.Price < Alert.VWAP;

                if (curlingDown && Alert.RSI < Profile.MaxRSI)
                    result = true;
            }

            return result;

        }

        public record VwapBandProximityResult(
            bool IsNear,
            VwapBand Band,
            double NearestLevel,
            double DistancePct,
            double ThresholdPct
        );


        public static VwapBandProximityResult ComputeVwapBandProximity(string symbol, double price, double vwap,
            double upperVwap, double lowerVwap, double fractionOfBand = 0.25) // default 25%
        {
            if (fractionOfBand <= 0 || price <= 0)
                return new VwapBandProximityResult(false, VwapBand.VWap, double.NaN, double.NaN, double.NaN);

            // --- 1) Pick nearest band ---
            double nearestLevel;
            VwapBand band;

            if (price >= upperVwap)
            {
                nearestLevel = upperVwap; band = VwapBand.Upper;
            }
            else if (price >= vwap && price < upperVwap)
            {
                var toV = Math.Abs(price - vwap);
                var toU = Math.Abs(upperVwap - price);
                nearestLevel = toV <= toU ? vwap : upperVwap;
                band = toV <= toU ? VwapBand.VWap : VwapBand.Upper;
            }
            else if (price >= lowerVwap && price < vwap)
            {
                var toV = Math.Abs(price - vwap);
                var toL = Math.Abs(price - lowerVwap);
                nearestLevel = toV <= toL ? vwap : lowerVwap;
                band = toV <= toL ? VwapBand.VWap : VwapBand.Lower;
            }
            else
            {
                nearestLevel = lowerVwap; band = VwapBand.Lower;
            }

            // --- 2) Band distance ($ gap between vwap and that band) ---
            double bandDistance = band switch
            {
                VwapBand.Upper => upperVwap - vwap,
                VwapBand.Lower => vwap - lowerVwap,
                VwapBand.VWap => Math.Min(upperVwap - vwap, vwap - lowerVwap),
                _ => 0
            };

            if (bandDistance <= 0)
                return new VwapBandProximityResult(false, band, nearestLevel, double.NaN, double.NaN);

            // --- 3) Distances ---
            double actualDistance = Math.Abs(price - nearestLevel);
            double allowedRange = bandDistance * fractionOfBand; // 25% of the gap

            // Express in % of price
            double distancePct = actualDistance / price * 100.0;
            double thresholdPct = allowedRange / price * 100.0;

            bool isNear = actualDistance <= allowedRange;

            logger.Info($"Complete Compute Vwap Band Proximity for {symbol}, isNear: {isNear}, band: {band}, nearestLevel: {nearestLevel}, " +
                $"distancePct: {distancePct}, thresholdPct: {thresholdPct}");

            return new VwapBandProximityResult(isNear, band, nearestLevel, distancePct, thresholdPct);
        }

        public static bool IsRSIBearZone(TradeAlert alert)
        {
            return alert.RSI > 30 && alert.RSI < 50;
        }

        public static bool IsRSIBullZone(TradeAlert alert)
        {
            return alert.RSI > 50 && alert.RSI < 70;
        }


        /// <summary>
        /// Helper Util to Confirm that alert RSI is in Bull or Bear zone and Rvol ok
        /// </summary>
        public static bool RsiRvolIsValid(TradeAlert alert, PositionType positionType)
        {
            SymbolConfig settings = GetSymbolProfile(alert.Ticker);
            bool rvolHigh = alert.RVOL >= settings.MinRvol;

            var nVwapRes = ComputeVwapBandProximity(alert.Symbol, alert.Close, alert.VWAP, alert.UpperVWAP, alert.LowerVWAP);

            bool rsi_valid = positionType == PositionType.Long
                ? IsRSIBullZone(alert)
                : IsRSIBearZone(alert);

            bool result = rvolHigh && rsi_valid && nVwapRes.IsNear;

            logger.Info($"Complete RsiRvolIsValid for {alert.Symbol}, Result: {result}, PositionType: {positionType}, RVOL: {alert.RVOL} " +
                $"RSI Valid: {rsi_valid}, RSI: {alert.RSI}, ATR: {alert.ATR}, AtrMinimum: {settings.AtrMinimum}, RvolThreshold: {settings.RvolThreshold}, " +
                $"actualBand: {nVwapRes.Band}, isNearVwapBand: {nVwapRes.IsNear}, distanceBandPct {nVwapRes.DistancePct:F2}, ThrDist={nVwapRes.ThresholdPct:F3}, " +
                $"MinRSI: {settings.MinRSI}, MaxRSI: {settings.MaxRSI}, ");

            return result;
        }

        /// <summary>
        /// Convert Bool to double == 1.0 / 0.0 <==> True/False
        /// </summary>
        public static double Bool01(bool x) => x ? 1.0 : 0.0;
        public static double Pct(double num, double den) => den > 0 ? num / den : 0.0;

        public static bool IsValidVwap(double v) => v > 0 && !double.IsNaN(v) && !double.IsInfinity(v);

        public static bool BarsReady(TradeAlert a) =>
            a != null && a.Bar0 != null && a.Bar1 != null && a.Bar2 != null && a.Bar3 != null && a.Bar4 != null;

        public static string Sym(TradeAlert a) => a?.Symbol ?? "<null>";

        public static double MidVwap(RealTimeBar b) =>
            b.VWAP > 0 ? b.VWAP : (b.UpperVwapBand + b.LowerVwapBand) / 2.0;

        public static double Body(RealTimeBar b) => Math.Abs(b.Close - b.Open);

        public static bool ClosedNearLow(RealTimeBar b, double frac = 0.25)
        {
            var range = Math.Max(1e-9, b.High - b.Low);
            return b.Close - b.Low <= frac * range;
        }

        public static bool ClosedNearHigh(RealTimeBar b, double frac = 0.25)
        {
            var range = Math.Max(1e-9, b.High - b.Low);
            return b.High - b.Close <= frac * range;
        }

        public static bool LongUpperWick(RealTimeBar b, double bodyFactor = 0.5, double atrFactor = 0.35)
        {
            var upperWick = b.High - Math.Max(b.Open, b.Close);
            return upperWick >= Math.Max(bodyFactor * Body(b), atrFactor * b.ATR);
        }

        public static bool LongLowerWick(RealTimeBar b, double bodyFactor = 0.5, double atrFactor = 0.35)
        {
            var lowerWick = Math.Min(b.Open, b.Close) - b.Low;
            return lowerWick >= Math.Max(bodyFactor * Body(b), atrFactor * b.ATR);
        }

        public static bool Ema9Falling(RealTimeBar b0, RealTimeBar b1, RealTimeBar b2) =>
            b2.EmaShort > b1.EmaShort && b1.EmaShort > b0.EmaShort;

        public static bool EmaStackedShort(RealTimeBar b0) => b0.EmaShort <= b0.EmaMid;

        public static int CountClosesAboveUpper(params RealTimeBar[] bars) =>
            bars.Count(b => b.Close > b.UpperVwapBand);

        public static int CountClosesAboveMid(params RealTimeBar[] bars) =>
            bars.Count(b => b.Close > MidVwap(b));

        public static bool RetestTouchedLower(RealTimeBar b, double pct = 0.0015)
        {
            // Tag lower band from below within ~0.15% and finish at/below it.
            return b.High >= b.LowerVwapBand * (1.0 - pct) && b.Close <= b.LowerVwapBand;
        }

        public static bool RejectionAtUpper(RealTimeBar b, double wickFracOfAtr = 0.35)
        {
            // High pokes above upper band, but close ends below it with meaningful upper wick.
            var upperWick = b.High - Math.Max(b.Open, b.Close);
            return b.High > b.UpperVwapBand && b.Close < b.UpperVwapBand && upperWick >= wickFracOfAtr * b.ATR;
        }

        public static bool RejectionAtLower(RealTimeBar b, double wickFracOfAtr = 0.35)
        {
            // Low pokes below lower band, but close ends above it with meaningful lower wick (bullish rejection).
            var lowerWick = Math.Min(b.Open, b.Close) - b.Low;
            return b.Low < b.LowerVwapBand && b.Close > b.LowerVwapBand && lowerWick >= wickFracOfAtr * b.ATR;
        }

        public static bool RvolHigh(SymbolConfig p, RealTimeBar b0) => b0.RVOL >= p.RvolThreshold;
        public static bool AtrValid(SymbolConfig p, RealTimeBar b0) => b0.ATR >= p.AtrMinimum;



        public static bool Ema9Rising(RealTimeBar b0, RealTimeBar b1, RealTimeBar b2) =>
            b2.EmaShort < b1.EmaShort && b1.EmaShort < b0.EmaShort;

        public static bool EmaStackedLong(RealTimeBar b0) => b0.EmaShort >= b0.EmaMid;

        public static int CountClosesBelowLower(params RealTimeBar[] bars) =>
            bars.Count(b => b.Close < b.LowerVwapBand);

        public static int CountClosesBelowMid(params RealTimeBar[] bars) =>
            bars.Count(b => b.Close < MidVwap(b));

        public static bool RetestTouchedUpper(RealTimeBar b, double pct = 0.0015)
        {
            // Tag within ~0.15% of upper band and close at/above it.
            return b.Low <= b.UpperVwapBand * (1.0 + pct) && b.Close >= b.UpperVwapBand;
        }

        /// <summary>
        /// BBO spread guard
        /// Compute spreadFrac = (ask - bid)/mid
        /// Compare against SpreadPolicy.GetMaxAllowedSpreadFraction(...)
        /// If spreadFrac > cap, then hard-gate the trade with a detailed Reason
        /// </summary>
        public static bool TryValidateBboSpread(TradeAlert alert, bool isLong, out bool bboOk, out double? spreadFrac, out double spreadCap,
            out double? bestBid, out double? bestAsk, out IndicatorValidationDetail? hardGateDetail)
        {
            bboOk = false;
            spreadFrac = null;
            spreadCap = 0.0;
            bestBid = null;
            bestAsk = null;
            hardGateDetail = null;

            if (alert.Bbo is { Bid: > 0, Ask: > 0 } b)
            {
                bestBid = b.Bid;
                bestAsk = b.Ask;
                var mid = (b.Ask + b.Bid) * 0.5;
                if (mid > 0)
                {
                    spreadFrac = Math.Max(0.0, (b.Ask - b.Bid) / mid);
                    bool isExt = MarketClock.IsOutSideTradingHours();
                    spreadCap = SpreadPolicy.GetMaxAllowedSpreadFraction(alert.Symbol, alert.Close, alert.ATR, isExt);

                    if (spreadFrac > spreadCap)
                    {
                        hardGateDetail = new IndicatorValidationDetail
                        {
                            BboOk = false,
                            RvolOk = false,
                            RsiOk = false,
                            AtrOk = false,
                            VwapOk = false,
                            CandleOk = false,
                            EmaOk = false,
                            Score = 0.0,
                            Reason = $"HARD-GATED by BBO spread ({(isLong ? "Long" : "Short")}). Symbol:{alert.Symbol} " +
                                     $"SpreadFrac:{spreadFrac.Value:F6} > Cap:{spreadCap:F6} | " +
                                     $"BBO Bid:{bestBid:F4} Ask:{bestAsk:F4} | " +
                                     $"RVOL:{alert.RVOL} ATR:{alert.ATR} RSI:{alert.RSI} VWAP:{alert.VWAP} " +
                                     $"HCLOV:{alert.HCLOV} Close:{alert.Close} " +
                                     (isLong
                                         ? $"UpperVWAP:{alert.UpperVWAP} LowerVWAP:{alert.LowerVWAP}"
                                         : $"LowerVWAP:{alert.LowerVWAP} UpperVWAP:{alert.UpperVWAP}")
                        };
                        return false; // early exit
                    }
                }
            }
            else
            {
                hardGateDetail = new IndicatorValidationDetail
                {
                    BboOk = false,
                    RvolOk = false,
                    RsiOk = false,
                    AtrOk = false,
                    VwapOk = false,
                    CandleOk = false,
                    EmaOk = false,
                    Score = 0.0,
                    Reason = $"HARD-GATED ({(isLong ? "Long" : "Short")}): BBO missing for {alert.Symbol}"
                };
                return false;
            }

            bboOk = true;
            return true;
        }

    }
}
