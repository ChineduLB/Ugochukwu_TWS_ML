using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr;

namespace Ugochukwu_TWS_CS.ML.Services
{
    public interface IEntryL2Evaluator
    {
        bool EvaluateLong(TradeAlert alert, double lastTradedPrice, bool isExtendedHours);
        bool EvaluateShort(TradeAlert alert, double lastTradedPrice, bool isExtendedHours);
    }

    public class EntryL2EvaluatorAdapter: IEntryL2Evaluator
    {
        private readonly L2UpdateCache _l2Cache;
        private readonly EntrySignalEvaluator _evaluator;

        public EntryL2EvaluatorAdapter(EntrySignalEvaluator evaluator, L2UpdateCache l2Cache)
        {
            _evaluator = evaluator;
            _l2Cache = l2Cache;
        }

        public bool EvaluateLong(TradeAlert alert, double lastTradedPrice, bool isExtendedHours)
        {
            var result = _evaluator.EvaluateLongEntryL2(alert, lastTradedPrice, isExtendedHours);
            return result.Passed;
        }

        public bool EvaluateShort(TradeAlert alert, double lastTradedPrice, bool isExtendedHours)
        {
            var result = _evaluator.EvaluateShortEntryL2(alert, lastTradedPrice, isExtendedHours);
            return result.Passed;
        }
    }
}
