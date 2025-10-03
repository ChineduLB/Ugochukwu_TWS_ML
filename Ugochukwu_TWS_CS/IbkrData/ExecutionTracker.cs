using DocumentFormat.OpenXml.Drawing.Charts;
using IBApi;
using log4net;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.IbkrData
{
    public class ExecutionTracker
    {
        private readonly PositionStore _positionStore;
        private readonly PnLTracker _pnlTracker;
        private static ILog logger = LogManager.GetLogger(typeof(ExecutionTracker));

        public ExecutionTracker(PositionStore positionStore, PnLTracker pnlTracker)
        {
            _positionStore = positionStore;
            _pnlTracker = pnlTracker;
        }


        /// <summary>
        /// Updates Daily Realized Pnl for each symbol and Unrealized Pnl for Open Positions 
        /// Called from execDetails call back in EWrapper
        /// </summary>
        public void ProcessExecution(Contract contract, Execution execution)
        {
            logger.Info($"Start Process Execution for: {contract.Symbol}, Qth: {execution.Shares}, Price: {execution.Price}, Side: {execution.Side}");

            string symbol = contract.Symbol;
            string execId = execution.ExecId;
            string side = String.Empty;
            if(execution.Side == "SLD")
                side = Model.Constants.SELL;
            else if (execution.Side == "BOT")
                side = Model.Constants.BUY;

            decimal qty = execution.Shares;
            double price = execution.Price;

            List<TradeExecution> trades = _positionStore.UpdateFromExecution(symbol, side, qty, price, execId);

            foreach (var trade in trades)
            {
                if (trade.IsCloseOfPosition && trade.RealizedPnL != 0)
                {
                    _pnlTracker.UpdateRealizedPnL(symbol, trade.RealizedPnL);
                }
            }

            logger.Info($"Complete Process Execution for: {symbol}, Qth: {qty}, Price: {execution.Price}, Side: {side}");
        }

       
    }
}
