using DocumentFormat.OpenXml.Drawing.Charts;
using IBApi;
using IBApi.protobuf;
using log4net;
using System.Collections.Concurrent;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.IbkrData
{
    /// <summary>
    /// Tracks Daily PnL
    /// </summary>
    public class PnLTracker
    {
        private readonly ConcurrentDictionary<string, PnLSummary> _pnls = new();
        private readonly ConcurrentDictionary<string, List<TradeExecution>> _executionsBySymbol = new();
        private readonly ConcurrentDictionary<string, TradeExecution> _executionsByExecId = new();
        private static ILog logger = LogManager.GetLogger(typeof(PnLTracker));

        public void UpdateRealizedPnL(string symbol, double realized)
        {
            logger.Info($"Start Update RealizedPnL for: {symbol}, realized: {realized}");
            
            _pnls.AddOrUpdate(symbol, _ => new PnLSummary { Symbol = symbol, RealizedPnL = realized },
                (_, pnl) => { pnl.RealizedPnL += realized; return pnl; });

            logger.Info($"Complete Update RealizedPnL for: {symbol}, realized: {realized}");
        }

        public void UpdateUnrealizedPnL(string symbol, double unrealized)
        {
            logger.Info($"Start Update UnRealizedPnL for: {symbol}, realized: {unrealized}");

            _pnls.AddOrUpdate(symbol, _ => new PnLSummary { Symbol = symbol, UnrealizedPnL = unrealized },
                (_, pnl) => { pnl.UnrealizedPnL = unrealized; return pnl; });

            logger.Info($"Complete Update UnRealizedPnL for: {symbol}, realized: {unrealized}");
        }

        public PnLSummary GetPnL(string symbol) => _pnls.TryGetValue(symbol, out var pnl) ? pnl : null;

        public Dictionary<string, PnLSummary> GetAllPnL() => _pnls.ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

        public List<TradeExecution> GetTradeExecutions(string symbol) =>
            _executionsBySymbol.TryGetValue(symbol, out var trades) ? trades : new List<TradeExecution>();

        public void AddExecution(string symbol, TradeExecution execution)
        {
            logger.Info($"Start Add Execution for: {symbol}, IsCloseOfPosition: {execution.IsCloseOfPosition}");

            // Add to this list to speed up lookup by ExecId for CommisionReport CallBack
            _executionsByExecId[execution.ExecId] = execution;

            // add to the regular lookup by symbol
            var list = _executionsBySymbol.GetOrAdd(symbol, _ => new List<TradeExecution>());
            lock (list)
            {
                list.Add(execution);
            }
            logger.Info($"Complete Add Execution for: {symbol}, IsCloseOfPosition: {execution.IsCloseOfPosition}");
        }

        public TradeExecution? GetLastTradeExecution(string symbol)
        {
            if (_executionsBySymbol.TryGetValue(symbol, out var executions) && executions.Any())
            {
                return executions.OrderByDescending(e => e.Timestamp).FirstOrDefault();
            }

            return null;
        }

        public bool TryGetExecutionByExecId(string execId, out TradeExecution? exec)
        {
            return _executionsByExecId.TryGetValue(execId, out exec);
        }

    }

    
}
