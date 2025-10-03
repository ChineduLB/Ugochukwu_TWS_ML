using DocumentFormat.OpenXml.Drawing.Charts;
using Microsoft.AspNetCore.WebUtilities;
using System.Text;
using Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.Model
{
    public enum PassedEvalType
    {
        L2Eval,
        IndEval,
        PatternsEval,
        PatIndBlend,
        None
    }

    public class TakeProfitSnapshot
    {
        public double TakePct1 { get; set; } = 0.0; // T1 for initial TP percentage
        public double TakePct2 { get; set; } = 0.0; // T2 Pctg for “runner”/scale-out tier
        public string Reason { get; set; } = String.Empty;
        public double TakePrice1 { get; set; } = 0.0; // T1 for initial TP Price
        public double TakePrice2 { get; set; } = 0.0; // T2 Price for “runner”/scale-out tier

        public override string ToString()
        {
            StringBuilder result = new StringBuilder();
            result.AppendLine($"TakePct1: {TakePct1}, TakePct2: {TakePct2}, TakePrice1: {TakePrice1}, TakePrice2: {TakePrice2}, Reason: {Reason}, ");
            return result.ToString();
        }
    }
    public class EvalResult
    {

        public List<string> Message { get; set; } = new();
        public bool Passed { get; set; } = false;



        public EvalResult(bool result, string initialReason)
        {
            Passed = result;
            Message = new List<string> { initialReason };

        }

        public EvalResult(bool result, List<string> reasons)
        {
            Passed = result;
            Message = reasons;
        }
    }

    public sealed class CombinedSignalResult
    {
        public CombinedSignalResult(string symbol)
        {
            Symbol = symbol;
        }
        public bool Passed { get; set; }
        public string Message { get; set; }

        // Components, for logging/DB
        public EvalResult ObiEval { get; set; }
        public OrderBookImbalanceResult? ObiDetail { get; set; }
        public EvalResult BboEval { get; set; }
        public BboValidationDetail BboDetail { get; set; }

        public static CombinedSignalResult Fail(string msg) =>
            new CombinedSignalResult("Failed-NotSet") { Passed = false, Message = msg };

        public IndicatorValidationDetail? IndicatorDetail { get; set; }
        public double? IndicatorEdge { get; set; } // 0..1 for indicators-only

        public PassedEvalType PassedEvalType { get; set; } = PassedEvalType.None;

        public string Symbol { get; set; } = "NotSet";

        public override string ToString()
        {

            StringBuilder sb = new StringBuilder();
            if (BboDetail == null || ObiDetail == null || ObiEval == null || BboEval == null)
                return "No BBO and OBI Details";

            sb.AppendLine($"CombinedSignalResult = {Passed} for {Symbol}, PassedEvalType: {PassedEvalType}");
            sb.AppendLine($"Obi Detail -- Imbalance: {ObiDetail.Imbalance}, TotalBidVolume: {ObiDetail.TotalBidVolume}, TotalAskVolume: {ObiDetail.TotalAskVolume}, " +
                $"OrderBookBias: {ObiDetail.OrderBookBias}, BaseObiThreshold: {ObiDetail.BaseObiThreshold}, AdjustedObiThreshold: {ObiDetail.AdjustedObiThreshold}, " +
                $"TotalVolume: {ObiDetail.TotalVolume}");

            sb.AppendLine($"BBO Detail -- SpreadPct: {BboDetail.SpreadPct}, MaxAllowedSpreadPct: {BboDetail.MaxAllowedSpreadPct}, UsedBookObi: {BboDetail.UsedBookObi},  " +
                $"Tick: {BboDetail.Tick}, GoodSpread: {BboDetail.GoodSpread}, LiftingAsk: {BboDetail.LiftingAsk}, HittingBid: {BboDetail.HittingBid}, " +
                $"LiquidityTier: {BboDetail.LiquidityTier}, BestBidSize: {BboDetail.BestBidSize}, BestAskSize: {BboDetail.BestAskSize},  " +
                $"Bid: {BboDetail.Bid}, Ask: {BboDetail.Ask}, BboEvalPassed: {BboDetail.EvalPassed}, SpreadPct: {BboDetail.SpreadPct}, ");

            sb.AppendLine($"Obi Passed: {ObiEval.Passed}, BBO Passed: {BboEval.Passed}");
            sb.AppendLine($"Obi Eval Message, {String.Join(", ", ObiEval.Message)}");
            sb.AppendLine($"BBO Eval Message, {String.Join(", ", BboEval.Message)}");


            sb.AppendLine($"Obi-Eval Msg: {ObiEval.Passed}, BBO Eval Passed: {BboEval.Passed}");

            sb.AppendLine($"CombinedSignalResult Message: {Message}");

            return sb.ToString();
        }
    }

    public sealed class IndicatorValidationDetail
    {
        // ✅ existing fields remain as-is (keep Score for telemetry/UIs)
        public bool RvolOk { get; set; }
        public bool RsiOk { get; set; }
        public bool AtrOk { get; set; }
        public bool VwapOk { get; set; }
        public bool CandleOk { get; set; }
        public bool EmaOk { get; set; }
        public double Score { get; set; }
        public string? Reason { get; set; }

        // ✅ metrics already there (keep)
        public double Rvol { get; set; }
        public double Rsi { get; set; }
        public double AtrPct { get; set; }
        public double VwapDistancePct { get; set; }
        public double Body { get; set; }
        public double BodyAtrRatio { get; set; }
        public double EmaShort { get; set; }
        public double EmaMid { get; set; }

        // 🔵 NEW: explicit booleans for quick readability
        public bool BboOk { get; set; }         // spread within cap (and band-side if you gate that)
        public bool RsiBullZone { get; set; }   // for longs
        public bool RsiBearZone { get; set; }   // for shorts
        public bool CandleBodyWide { get; set; } // body/ATR meets your “wide” threshold
        public bool VwapSideOk { get; set; }    // above/below side as required
        public bool VwapBandOk { get; set; }    // inside band as required
        public bool EmaAligned { get; set; }    // short>=mid or short<=mid as required

        // 🔵 NEW: one switch you can gate on in combiners/UI
        //BboOk && RvolOk && RsiOk && AtrOk && VwapOk && CandleOk && EmaOk;
        public bool OverallOk { get; set; } = false;

    }
}
