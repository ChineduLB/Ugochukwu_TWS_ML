using log4net;
using Microsoft.Extensions.Options;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.ML.Options;
using Ugochukwu_TWS_CS.Model;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.VwapEval
{
    public interface ILongVwapPatternEvaluator
    {
        VwapPatternDetailLong Evaluate(TradeAlert a, LongPatternWeights w);
    }

    public sealed class LongVwapPatternEvaluator : VwapUtils, ILongVwapPatternEvaluator
    {
        private static new ILog logger = LogManager.GetLogger(typeof(LongVwapPatternEvaluator));
        private readonly PatternQualityOptions _pq;

        public LongVwapPatternEvaluator(IOptions<PatternQualityOptions> pq)
        {
            _pq = pq.Value;
        }

        public VwapPatternDetailLong Evaluate(TradeAlert alert, LongPatternWeights longPtnWeights)
        {
            var flags = new PatternFlagsLong
            {
                LowerVWAPBounceLong = IsLowerVWAPBounceLong(alert),
                ConfirmedUpperVWAPBreakout = IsConfirmedUpperVWAPBreakout(alert),
                VWAPReclaimAfterBreakdown = IsVWAPReclaimAfterBreakdown(alert),
                RetraceToVWAPFromBelow = IsRetraceToVWAPFromBelow(alert)
            };

            double s =
                longPtnWeights.LowerVWAPBounceLong * Bool01(flags.LowerVWAPBounceLong) +
                longPtnWeights.ConfirmedUpperVWAPBreakout * Bool01(flags.ConfirmedUpperVWAPBreakout) +
                longPtnWeights.VWAPReclaimAfterBreakdown * Bool01(flags.VWAPReclaimAfterBreakdown) +
                longPtnWeights.RetraceToVWAPFromBelow * Bool01(flags.RetraceToVWAPFromBelow);

            s = Math.Min(longPtnWeights.NormalizeCap, s);
            string reason =
                $"LongVwapPatternEvaluator: {alert.Symbol} | " +
                $"LowerVWAPBounceLong:{flags.LowerVWAPBounceLong} | " +
                $"ConfirmedUpperVWAPBreakout:{flags.ConfirmedUpperVWAPBreakout} | " +
                $"VWAPReclaimAfterBreakdown:{flags.VWAPReclaimAfterBreakdown} | " +
                $"RetraceToVWAPFromBelow:{flags.RetraceToVWAPFromBelow}";

            return new VwapPatternDetailLong { Flags = flags, PatternScore = s, Reason = reason };
        }

        private bool IsLowerVWAPBounceLong(TradeAlert a)
        {
            if (!BarsReady(a)) { logger.Info($"LowerVWAPBounceLong: bars not ready {Sym(a)}"); return false; }
            var b0 = a.Bar0; var b1 = a.Bar1; var b2 = a.Bar2; var b3 = a.Bar3; var b4 = a.Bar4;

            bool reclaimed = b0.Close >= b0.LowerVwapBand - _pq.NearLowerAtrSlack * b0.ATR;
            int prevBelow = CountClosesBelowLower(b1, b2, b3, b4);
            bool hadTouches = prevBelow >= _pq.MinPrevBelowLower;

            bool rvolOk = RvolHigh(GetSymbolProfile(a.Symbol), b0) || b0.RVOL >= _pq.SoftRvolFloor;

            var prox = ComputeVwapBandProximity(a.Symbol, a.Close, a.VWAP, a.UpperVWAP, a.LowerVWAP);
            bool nearLower = prox.Band == VwapBand.Lower && prox.IsNear;

            bool bullBody = b0.Close > b0.Open && Body(b0) >= _pq.MinBodyAtr * b0.ATR;
            bool nearHigh = ClosedNearHigh(b0, _pq.CloseNearHighFrac);
            bool emaUp = Ema9Rising(b0, b1, b2) || b0.EmaShort >= _pq.EmaSlackLong * b0.EmaMid;
            bool quality = emaUp || bullBody || nearHigh || LongLowerWick(b0, 0.48, 0.32);

            return hadTouches && reclaimed && nearLower && rvolOk && quality;
        }

        private bool IsConfirmedUpperVWAPBreakout(TradeAlert a)
        {
            if (!BarsReady(a)) { logger.Info($"ConfirmedUpperVWAPBreakout: bars not ready {Sym(a)}"); return false; }
            var b0 = a.Bar0; var b1 = a.Bar1; var b2 = a.Bar2;

            bool closeNearUpper = b0.Close >= b0.UpperVwapBand - _pq.NearUpperAtrSlack * b0.ATR;
            bool clearsPrevHighs = b0.Close >= Math.Max(b1.High, b2.High) * 0.998;
            bool notTooExtended = (b0.Close - b0.UpperVwapBand) <= _pq.NotTooExtendedAtr * b0.ATR;

            bool rvolOk = RvolHigh(GetSymbolProfile(a.Symbol), b0) || b0.RVOL >= 1.0;

            var prox = ComputeVwapBandProximity(a.Symbol, a.Close, a.VWAP, a.UpperVWAP, a.LowerVWAP);
            bool nearUpper = prox.Band == VwapBand.Upper && prox.IsNear;

            bool emaUp = Ema9Rising(b0, b1, b2) || b0.EmaShort >= _pq.EmaSlackLong * b0.EmaMid;
            bool strongBodyOrHigh = Body(b0) >= _pq.MinBodyAtr * b0.ATR || ClosedNearHigh(b0, _pq.CloseNearHighFrac);
            bool quality = emaUp || strongBodyOrHigh;

            return closeNearUpper && clearsPrevHighs && notTooExtended && nearUpper && rvolOk && quality;
        }

        private bool IsVWAPReclaimAfterBreakdown(TradeAlert a)
        {
            if (!BarsReady(a)) { logger.Info($"VWAPReclaimAfterBreakdown: bars not ready {Sym(a)}"); return false; }
            var b0 = a.Bar0; var b1 = a.Bar1; var b2 = a.Bar2; var b3 = a.Bar3;
            var mid0 = MidVwap(b0);

            bool belowAwhile = CountClosesBelowMid(b1, b2, b3) >= _pq.MinPrevBelowMid;
            bool reclaimedMid = b0.Close >= mid0 * _pq.MidReclaimTol;

            var prox = ComputeVwapBandProximity(a.Symbol, a.Close, a.VWAP, a.UpperVWAP, a.LowerVWAP);
            bool nearMid = prox.Band == VwapBand.VWap && prox.IsNear;

            bool rvolOk = RvolHigh(GetSymbolProfile(a.Symbol), b0) || b0.RVOL >= _pq.SoftRvolFloor;

            bool emaUp = Ema9Rising(b0, b1, b2) || b0.EmaShort >= _pq.EmaSlackLong * b0.EmaMid;
            bool bodyOk = Body(b0) >= _pq.MinBodyAtr * b0.ATR;
            bool quality = emaUp || bodyOk;

            return belowAwhile && reclaimedMid && nearMid && rvolOk && quality;
        }

        private bool IsRetraceToVWAPFromBelow(TradeAlert a)
        {
            if (!BarsReady(a)) { logger.Info($"RetraceToVWAPFromBelow: bars not ready {Sym(a)}"); return false; }
            var b0 = a.Bar0; var b1 = a.Bar1; var b2 = a.Bar2; var b3 = a.Bar3;
            var mid0 = MidVwap(b0);

            bool belowAwhile = CountClosesBelowMid(b1, b2, b3) >= _pq.MinPrevBelowMid;
            bool reclaimedMid = b0.Close >= mid0 * _pq.MidReclaimTol;
            bool shallowRet = (b0.Close - mid0) <= Math.Max(_pq.RetraceMaxAtr * b0.ATR, _pq.RetraceMaxPriceFrac * mid0);

            var prox = ComputeVwapBandProximity(a.Symbol, a.Close, a.VWAP, a.UpperVWAP, a.LowerVWAP);
            bool nearMid = prox.Band == VwapBand.VWap && prox.IsNear;

            bool rvolOk = RvolHigh(GetSymbolProfile(a.Symbol), b0) || b0.RVOL >= _pq.SoftRvolFloor;

            bool emaUp = Ema9Rising(b0, b1, b2) || b0.EmaShort >= _pq.EmaSlackLong * b0.EmaMid;
            bool bodyOk = Body(b0) >= _pq.MinBodyAtr * b0.ATR || ClosedNearHigh(b0, _pq.CloseNearHighFrac);
            bool quality = emaUp || bodyOk;

            return belowAwhile && reclaimedMid && shallowRet && nearMid && rvolOk && quality;
        }
    }
}
