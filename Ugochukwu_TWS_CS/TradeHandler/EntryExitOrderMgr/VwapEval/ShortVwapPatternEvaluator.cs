using log4net;
using Microsoft.Extensions.Options;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.ML.Options;
using Ugochukwu_TWS_CS.Model;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.VwapEval
{
    public interface IShortVwapPatternEvaluator
    {
        VwapPatternDetailShort Evaluate(TradeAlert a, ShortPatternWeights w);
    }

    public sealed class ShortVwapPatternEvaluator : VwapUtils, IShortVwapPatternEvaluator
    {
        private static new ILog logger = LogManager.GetLogger(typeof(ShortVwapPatternEvaluator));
        private readonly PatternQualityOptions _pq;

        public ShortVwapPatternEvaluator(IOptions<PatternQualityOptions> pq)
        {
            _pq = pq.Value;
        }

        public VwapPatternDetailShort Evaluate(TradeAlert alert, ShortPatternWeights shortPtnWgt)
        {
            var flags = new PatternFlagsShort
            {
                UpperVWAPRejectionShort = IsUpperVWAPRejectionShort(alert),
                ConfirmedLowerVWAPBreakdown = IsConfirmedLowerVWAPBreakdown(alert),
                VWAPUpperBandRejection = IsVWAPUpperBandRejection(alert),
                VWAPBreakdownAfterReclaim = IsVWAPBreakdownAfterReclaim(alert),
                RetraceToVWAPFromAbove = IsRetraceToVWAPFromAbove(alert),
            };

            double s =
                shortPtnWgt.UpperVWAPRejectionShort * Bool01(flags.UpperVWAPRejectionShort) +
                shortPtnWgt.ConfirmedLowerVWAPBreakdown * Bool01(flags.ConfirmedLowerVWAPBreakdown) +
                shortPtnWgt.VWAPUpperBandRejection * Bool01(flags.VWAPUpperBandRejection) +
                shortPtnWgt.VWAPBreakdownAfterReclaim * Bool01(flags.VWAPBreakdownAfterReclaim) +
                shortPtnWgt.RetraceToVWAPFromAbove * Bool01(flags.RetraceToVWAPFromAbove);

            s = Math.Min(shortPtnWgt.NormalizeCap, s);

            string reason =
                $"ShortVwapPatternEvaluator: {alert.Symbol} | " +
                $"UpperVWAPRejectionShort:{flags.UpperVWAPRejectionShort} | " +
                $"ConfirmedLowerVWAPBreakdown:{flags.ConfirmedLowerVWAPBreakdown} | " +
                $"VWAPUpperBandRejection:{flags.VWAPUpperBandRejection} | " +
                $"VWAPBreakdownAfterReclaim:{flags.VWAPBreakdownAfterReclaim} | " +
                $"RetraceToVWAPFromAbove:{flags.RetraceToVWAPFromAbove}";

            return new VwapPatternDetailShort { Flags = flags, PatternScore = s, Reason = reason };
        }

        private bool IsUpperVWAPRejectionShort(TradeAlert a)
        {
            if (!BarsReady(a)) { logger.Info($"UpperVWAPRejectionShort: bars not ready {Sym(a)}"); return false; }
            var b0 = a.Bar0; var b1 = a.Bar1; var b2 = a.Bar2;

            bool touchUpper = RejectionAtUpper(b0) || RejectionAtUpper(b1) || b0.High >= b0.UpperVwapBand - 0.10 * b0.ATR;
            bool rvolOk = RvolHigh(GetSymbolProfile(a.Symbol), b0) || b0.RVOL >= _pq.SoftRvolFloor;

            var prox = ComputeVwapBandProximity(a.Symbol, a.Close, a.VWAP, a.UpperVWAP, a.LowerVWAP);
            bool nearUpper = prox.Band == VwapBand.Upper && prox.IsNear;

            bool emaDown = Ema9Falling(b0, b1, b2) || b0.EmaShort <= _pq.EmaSlackShort * b0.EmaMid;
            bool bearBody = b0.Close < b0.Open && Body(b0) >= _pq.MinBodyAtr * b0.ATR;
            bool nearLow = ClosedNearLow(b0, _pq.CloseNearLowFrac) || LongUpperWick(b0, 0.45, 0.30);
            bool quality = emaDown || bearBody || nearLow;

            return touchUpper && nearUpper && rvolOk && quality;
        }

        private bool IsConfirmedLowerVWAPBreakdown(TradeAlert a)
        {
            if (!BarsReady(a)) { logger.Info($"ConfirmedLowerVWAPBreakdown: bars not ready {Sym(a)}"); return false; }
            var b0 = a.Bar0; var b1 = a.Bar1; var b2 = a.Bar2;

            bool closeNearLower = b0.Close <= b0.LowerVwapBand + 0.20 * b0.ATR || b0.Close <= a.VWAP * 0.995;
            bool clearsPrevLows = b0.Close <= Math.Min(b1.Low, b2.Low) * 1.002;
            bool notTooExtended = (b0.LowerVwapBand - b0.Close) <= _pq.NotTooExtendedAtr * b0.ATR;

            bool rvolOk = RvolHigh(GetSymbolProfile(a.Symbol), b0) || b0.RVOL >= _pq.SoftRvolFloor;

            var prox = ComputeVwapBandProximity(a.Symbol, a.Close, a.VWAP, a.UpperVWAP, a.LowerVWAP);
            bool nearLower = prox.Band == VwapBand.Lower && prox.IsNear;

            bool emaDown = Ema9Falling(b0, b1, b2) || b0.EmaShort <= _pq.EmaSlackShort * b0.EmaMid;
            bool bodyOrLow = Body(b0) >= _pq.MinBodyAtr * b0.ATR || ClosedNearLow(b0, _pq.CloseNearLowFrac);

            return closeNearLower && clearsPrevLows && notTooExtended && nearLower && rvolOk && (emaDown || bodyOrLow);
        }

        private bool IsVWAPUpperBandRejection(TradeAlert a)
        {
            if (!BarsReady(a)) { logger.Info($"VWAPUpperBandRejection: bars not ready {Sym(a)}"); return false; }
            var b0 = a.Bar0; var b1 = a.Bar1; var b2 = a.Bar2;

            bool rejectNow = RejectionAtUpper(b0) || b0.High >= b0.UpperVwapBand - 0.10 * b0.ATR;
            bool rvolOk = RvolHigh(GetSymbolProfile(a.Symbol), b0) || b0.RVOL >= _pq.SoftRvolFloor;

            var prox = ComputeVwapBandProximity(a.Symbol, a.Close, a.VWAP, a.UpperVWAP, a.LowerVWAP);
            bool nearUpper = prox.Band == VwapBand.Upper && prox.IsNear;

            bool emaDown = Ema9Falling(b0, b1, b2) || b0.EmaShort <= _pq.EmaSlackShort * b0.EmaMid;
            bool bodyOrWick = LongUpperWick(b0, 0.45, 0.30) || ClosedNearLow(b0, _pq.CloseNearLowFrac) || (b0.Close < b0.Open && Body(b0) >= _pq.MinBodyAtr * b0.ATR);

            return rejectNow && nearUpper && rvolOk && (emaDown || bodyOrWick);
        }

        private bool IsVWAPBreakdownAfterReclaim(TradeAlert a)
        {
            if (!BarsReady(a)) { logger.Info($"VWAPBreakdownAfterReclaim: bars not ready {Sym(a)}"); return false; }
            var b0 = a.Bar0; var b1 = a.Bar1; var b2 = a.Bar2; var b3 = a.Bar3;
            var mid0 = MidVwap(b0);

            bool aboveAwhile = CountClosesAboveMid(b1, b2, b3) >= _pq.MinPrevAboveMid;
            bool brokeBackDown = b0.Close <= mid0 * 1.005;

            bool rvolOk = RvolHigh(GetSymbolProfile(a.Symbol), b0) || b0.RVOL >= _pq.SoftRvolFloor;

            var prox = ComputeVwapBandProximity(a.Symbol, a.Close, a.VWAP, a.UpperVWAP, a.LowerVWAP);
            bool nearMid = prox.Band == VwapBand.VWap && prox.IsNear;

            bool emaDown = Ema9Falling(b0, b1, b2) || b0.EmaShort <= _pq.EmaSlackShort * b0.EmaMid;
            bool bodyOk = Body(b0) >= _pq.MinBodyAtr * b0.ATR || ClosedNearLow(b0, _pq.CloseNearLowFrac);

            return aboveAwhile && brokeBackDown && nearMid && rvolOk && (emaDown || bodyOk);
        }

        private bool IsRetraceToVWAPFromAbove(TradeAlert a)
        {
            if (!BarsReady(a)) { logger.Info($"RetraceToVWAPFromAbove: bars not ready {Sym(a)}"); return false; }
            var b0 = a.Bar0; var b1 = a.Bar1; var b2 = a.Bar2; var b3 = a.Bar3;
            var mid0 = MidVwap(b0);

            bool aboveAwhile = CountClosesAboveMid(b1, b2, b3) >= _pq.MinPrevAboveMid;
            bool brokeBelowVW = b0.Close <= mid0 * 1.005;
            bool notFarBelow = (mid0 - b0.Close) <= Math.Max(_pq.RetraceMaxAtr * b0.ATR, _pq.RetraceMaxPriceFrac * mid0);

            bool rvolOk = RvolHigh(GetSymbolProfile(a.Symbol), b0) || b0.RVOL >= _pq.SoftRvolFloor;

            var prox = ComputeVwapBandProximity(a.Symbol, a.Close, a.VWAP, a.UpperVWAP, a.LowerVWAP);
            bool nearMid = prox.Band == VwapBand.VWap && prox.IsNear;

            bool emaDown = Ema9Falling(b0, b1, b2) || b0.EmaShort <= _pq.EmaSlackShort * b0.EmaMid;
            bool bodyOk = Body(b0) >= _pq.MinBodyAtr * b0.ATR || ClosedNearLow(b0, _pq.CloseNearLowFrac);

            return aboveAwhile && brokeBelowVW && notFarBelow && nearMid && rvolOk && (emaDown || bodyOk);
        }
    }
}
