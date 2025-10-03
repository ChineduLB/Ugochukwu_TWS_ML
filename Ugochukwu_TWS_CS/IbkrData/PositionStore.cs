using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.Office2016.Excel;
using IBApi;
using IBApi.protobuf;
using log4net;
using Microsoft.Data.SqlClient;
using System.Collections.Concurrent;
using System.Text;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.IbkrData
{

    public class PositionStore
    {

        private static ILog logger = LogManager.GetLogger(typeof(PositionStore));
        public ConcurrentDictionary<string, Position> Positions
        {
            get { return _positions; }
        }

        private ConcurrentDictionary<string, Position> _positions = new();
        private ConcurrentDictionary<string, Position> _livePositions = new();
        private PnLTracker _pnlTracker;
        private static bool _positionsInitialized = false;
        

        public PositionStore(PnLTracker pnlTracker)
        {
            _pnlTracker = pnlTracker;
        }

        static bool AreOpposides(decimal a, decimal b)
        {
            if(a == b || b == 0) 
                return false;

            // handle partial fills --> example partial fill of long position a = 100, b = -40
            if( (a > 0 && b < 0) || (b > 0 && a < 0) )
                return true;

            // handle Full Fills
            return a == -b;
        }

        bool IsClosingExecution(string symbol, string side, decimal qty)
        {
            var existingPos = GetPosition(symbol);
            if (existingPos == null)
            {
                logger.Info($"No Existing Position for: {symbol} ");
                return false; 
            }

            bool result = false;
            bool isSell = side.Equals("SELL", StringComparison.OrdinalIgnoreCase);
            bool isBuy = side.Equals("BUY", StringComparison.OrdinalIgnoreCase);


            // Closing a long or Short position (Partially or fully)
            if (existingPos.Quantity > 0 && isSell || existingPos.Quantity < 0 && isBuy)
                result = true;
            else
                return false; // Entering a long or short position partilly or fully


            logger.Info($"Complete Check IsClosing for: {symbol}. IsClosingExecution: {result}, existingQty: {existingPos.Quantity}, " +
                $"execCallQty: {qty}, Executionside: {side}, ExistingPosType: {existingPos.PositionType},  UnrealizedPnl: {existingPos.UnrealizedPnL}");

            return result;
        }

        /// <summary>
        /// Add Position if not existing. Update EntryPrice and Quantity if existing
        /// </summary>
        public List<TradeExecution> UpdateFromExecution(string symbol, string side, decimal qty, double price, string execId)
        {
            logger.Info($"Start Update Position From Execution for: {symbol}, Side: {side}, Qth: {qty}, Price: {price}");
            var result = new List<TradeExecution>();

            double realizedPnL = 0;
            bool isClosing = IsClosingExecution(symbol, side, qty);
            bool isBuy = side.Equals("BUY", StringComparison.OrdinalIgnoreCase);
            bool isSell = side.Equals("SELL", StringComparison.OrdinalIgnoreCase);
            decimal qtySigned = isBuy ? qty : -qty;

            //var pos = GetPosition(symbol);
            if (!_positions.TryGetValue(symbol, out var pos))
            {
                pos = new Position()
                {
                    Symbol = symbol,
                    Quantity = qtySigned,
                    EntryPrice = price,
                    MarketPrice = price,
                    PositionType = qtySigned >= 0 ? "Long" : "Short"
                };

                // Update Position if not existing
                _positions.AddOrUpdate(symbol, pos, (key, existing) => pos);
                logger.Info($"Added new Positon to Store for: {symbol}, Side: {side}, Qty: {qty}, EntryPrice: {price}");
            }
            else if (isClosing)
            {
                logger.Info($"Start Closing Positon Update for: {symbol}, Side: {side}, ExecQty: {qty}, ExistingPositionQty: {pos.Quantity}, CurrentEntryPrice: {pos.EntryPrice}, NewPrice: {price}");

                // Closing - Clould be partially or fully
                var closedQty = Math.Min(Math.Abs(qty), Math.Abs(pos.Quantity));
                realizedPnL = (price - pos.EntryPrice) * (side == "SELL" ? (double)closedQty : (double)-closedQty);

                pos.Quantity += qtySigned;
                if (pos.Quantity == 0)
                    pos.EntryPrice = 0;

                _pnlTracker.UpdateRealizedPnL(symbol, realizedPnL);

                logger.Info($"Complete Closing Positon Update for: {symbol}, Side: {side}, ExecQty: {qty}, PositionQty: {pos.Quantity}, CurrentEntryPrice: {pos.EntryPrice}, NewPrice: {price}, realizedPnL: {realizedPnL}");

            }
            else if (!isClosing)
            {
                // not closing, so order is being filled in multiple executions in IBKR
                // add new execution qty to existing qty and calculate/update new avg entry price
                logger.Info($"Start Non Closing Positon Updated for: {symbol}, Side: {side}, ExecQty: {qty}, ExistingPositionQty: {pos.Quantity}, CurrentEntryPrice: {pos.EntryPrice}, NewPrice: {price}");

                double totalCost = pos.EntryPrice * Math.Abs((double)pos.Quantity) + price * Math.Abs((double)qty);
                pos.Quantity += qtySigned;
                pos.EntryPrice = totalCost / Math.Abs((double)pos.Quantity);

                logger.Info($"Complete Non Closing Positon Updated for: {symbol}, Side: {side}, UpdatedQty: {pos.Quantity}, UpdatedEntryPrice: {pos.EntryPrice},");
            }

            var trade = new TradeExecution
            {
                Symbol = symbol,
                Side = side,
                Quantity = qty,
                Price = price,
                IsCloseOfPosition = isClosing,
                RealizedPnL = realizedPnL,
                ExecId = execId,
                Timestamp = TimeHelper.EstNow
            };

            _pnlTracker.AddExecution(symbol, trade);
            if (isClosing)
            {
                logger.Info($"WriteToSql for Position From Execution for: {symbol}, Side: {side}, Qty: {qty}, Price: {price}, isClosing: {isClosing}");
                WriteToSql(trade);
            }

            result.Add(trade);

            logger.Info($"Complete Update Position From Execution for: {symbol}, Side: {side}, Qth: {qty}, Price: {price}");
            return result;
        }

        public void WriteToSql(TradeExecution trade)
        {
            logger.Info($"Start Write Closed PnL Details To Database for: {trade.Symbol}");
            //using var connection = new SqlConnection(Model.Constants.DbConnectionString);
            //connection.Open();

            //var command = new SqlCommand(@"INSERT INTO ClosedTrades
            //(Timestamp, Symbol, Side, Quantity, Price, RealizedPnL)
            //VALUES (@Timestamp, @Symbol, @Side, @Quantity, @Price, @RealizedPnL)", connection);

            //command.Parameters.AddWithValue("@Timestamp", trade.Timestamp);
            //command.Parameters.AddWithValue("@Symbol", trade.Symbol);
            //command.Parameters.AddWithValue("@Side", trade.Side);
            //command.Parameters.AddWithValue("@Quantity", trade.Quantity);
            //command.Parameters.AddWithValue("@Price", trade.Price);
            //command.Parameters.AddWithValue("@RealizedPnL", trade.RealizedPnL);
            //command.Parameters.AddWithValue("@IbkrRealizedPnL", trade.IbkrRealizedPnL);
            //command.Parameters.AddWithValue("@ExecId", trade.ExecId);
            //command.Parameters.AddWithValue("@EntryCommission", trade.EntryCommission);
            //command.Parameters.AddWithValue("@ExitCommission", trade.ExitCommission);

            //command.ExecuteNonQuery();

            logger.Info($"Complete Write Closed PnL Details To Database for: {trade.Symbol}");
        }

        /// <summary>
        /// Not Currently Using this, except for loggin. Notice descrepancies ffrom TWS
        /// </summary>
        /// <param name="account"></param>
        /// <param name="contract"></param>
        /// <param name="pos"></param>
        /// <param name="avgCost"></param>
        public void SetPositionFromBroker(string account, IBApi.Contract contract, decimal pos, double avgCost)
        {
            
            logger.Info($"Start Set Position from Broker for: {contract.Symbol}, Quantity: {pos}, EntryPrice: {avgCost}");
            if (Math.Abs(pos) < 1e-6m)
            {
                logger.Info($"Position Size for {contract.Symbol} == {pos}. Removing from Existing Positions");
                if (_positions.TryRemove(contract.Symbol, out var removedPos))
                    logger.Info($"Removed Zero Position for: {contract.Symbol}, ExistingPositionQty: {removedPos.Quantity}");
                return;
            }
            _livePositions[contract.Symbol] = new Position
            {
                Symbol = contract.Symbol,
                Quantity = pos,
                EntryPrice = avgCost,
                MarketPrice = avgCost,
                PositionType = pos >= 0 ? "Long" : "Short",
                SecType = contract.SecType,
                Exchange = contract.Exchange,
                Currency = contract.Currency,
                Account = account,
            };
        }

        public void OnPositionsEnd()
        {
            logger.Info($"Start OnPositionsEnd ");
            //LogAllOpenPositions();

            if (!_positionsInitialized)
            {
                Interlocked.Exchange(ref _positions, _livePositions);
                _livePositions = new ConcurrentDictionary<string, Position>();
                _positionsInitialized = true;
                logger.Info("All Positions after Exchange");
                //LogAllOpenPositions();
            }

            ValidateLocalPositions();
            logger.Info($"Start Log all Positions and Validate OnPositionsEnd ");

            logger.Info($"Start OnPositionsEnd ");
        }

        private void ValidateLocalPositions()
        {
            logger.Info($"Start ValidateLocalPositions");
            foreach (var kvp in _livePositions)
            {
                string symbol = kvp.Key;
                var twsPosition = kvp.Value;

                var localPosition = GetPosition(symbol);

                if (localPosition == null || Math.Abs(localPosition.Quantity - twsPosition.Quantity) > 0.0001m)
                {
                    logger.Warn($"Discrepancy for {symbol}: Local={localPosition?.Quantity}, TWS={twsPosition.Quantity}");
                }
            }
            logger.Info($"Complete Validate Local Positions");
        }

        public void ClearAll()
        {
            _positions.Clear();
        }

        public void LogAllOpenPositions()
        {
            int ctr = 0;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== Currently Held Positions ===");
            foreach (var valuePair in Positions)
                sb.Append($"{ctr++} -- \n {valuePair.Value}");
            logger.Info(sb.ToString());
        }

        public Position? GetOpenPosition(TradeAlert tradeAlert)
        {
            logger.Info($"Start GetOpenPositions for {tradeAlert.Ticker}");

            // Adjustment for Forex Alerts:  _ticker in IBKR is USD.EUR and TradingView is USDEUR
            var tradeSymbol = tradeAlert.Symbol;
            if (tradeAlert.SecType == Model.Constants.CASH && !tradeAlert.Ticker.Contains("."))
                tradeSymbol = tradeAlert.ForexSymbol;

            Position openPosition = GetPosition(tradeSymbol);
            if (openPosition == null)
            {
                logger.Info($"No Open Quantity for: {tradeSymbol}");
                return null;
            }
            else if (openPosition.Quantity == 0)
            {
                logger.Info($"No Open Quantity for: {tradeSymbol}, Count: {openPosition.Quantity}");
                return null;
            }

            logger.Info($"Complete Get _positionsMgr for {tradeAlert.Ticker}, Quantity Count == {openPosition.Quantity}");
            return openPosition;
        }

        public Position GetPosition(string symbol)
        {
            //LogAllOpenPositions();
            return _positions.TryGetValue(symbol, out var pos) ? pos : null;
        }


        public List<string> GetAllOpenPositionSymbols()
        {
            // Get all keys where Position.Quantity != 0
            List<string> nonZeroQuantityKeys = Positions
                .Where(kvp => Math.Abs(kvp.Value.Quantity) != 0)
                .Select(kvp => kvp.Key)
                .ToList();

            return nonZeroQuantityKeys;
        }
       
        public List<Position> GetAllOpenPositions()
        {
            List<Position> nonZerPositions = Positions
               .Where(kvp => Math.Abs(kvp.Value.Quantity) > 0)
               .Select(kvp => kvp.Value)
               .ToList();

            return nonZerPositions;
        }
    }

}
