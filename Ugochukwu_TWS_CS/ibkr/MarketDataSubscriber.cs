using Azure.Core;
using DocumentFormat.OpenXml.Drawing.Charts;
using IBApi;
using log4net;
using System.Collections.Concurrent;
using System.Drawing;
using System.Globalization;
using System.Net;
using Ugochukwu_TWS_CS.BackTest;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using Ugochukwu_TWS_CS.TradeHandler.OrderManager;

namespace Ugochukwu_TWS_CS.ibkr
{
    /// <summary>
    /// Requests for Market Data and Subscriptions:= Positions, AllOpenOrders, L2 Order MarketDepth,  Account Details
    /// </summary>
    public partial class IbkrService
    {
        public ConcurrentDictionary<int, Contract> MktDeptL2ContractsToID = new();
        public ConcurrentDictionary<int, Contract> MktDataContractsToID = new();
        public ConcurrentDictionary<int, Contract> RealTimeBarsContractsToID = new();
        public ConcurrentDictionary<int, Contract> BidAskTickContractsToID = new();
        private readonly ConcurrentDictionary<string, SymbolTimers> _onTickSymbolTimers = new();
        private readonly ConcurrentDictionary<string, SymbolTimers> _ordersAndPositionTimers = new();
        public ConcurrentDictionary<string, double> LastTradePriceBySymbol = new();




        public string AccountName { get; }

        public void StartMarketDataSubscriptions()
        {
            // Subscribe to Quantity/Order/Account Updates
            ClientSocket.reqPositions();
            ClientSocket.reqAccountUpdates(true, this.AccountName);
            ClientSocket.reqAllOpenOrders();

            // Subscribe for MarketData
            SubscribeToRegularMarketData();

        }

        public Contract GetContractForSymbol(string symbol)
        {
            foreach (var pair in MktDataContractsToID)
                if (pair.Value.Symbol == symbol)
                    return pair.Value;
            throw new Exception("Unknown or Uregistered Symbol");
        }

        /// <summary>
        /// Get Symbol for given Mktdata ticker
        /// </summary>
        /// <param name="tickerId"></param>
        /// <param name="symbol"></param>
        /// <returns></returns>
        public bool TryGetSymbolFromMktDataTicker(int tickerId, out string symbol)
        {
            symbol = null;
            if (MktDataContractsToID.TryGetValue(tickerId, out var contract))
            {
                symbol = contract.Symbol;
                return true;
            }

            return false;
        }

        public bool TryGetSymbolFromBidAskTicker(int tickerId, out string symbol)
        {
            symbol = null;
            if (BidAskTickContractsToID.TryGetValue(tickerId, out var contract))
            {
                symbol = contract.Symbol;
                return true;
            }

            return false;
        }

        public bool TryGetSymbolFromRealTimeBarReqId(int tickerId, out string symbol)
        {
            symbol = null;
            if (RealTimeBarsContractsToID.TryGetValue(tickerId, out var contract))
            {
                symbol = contract.Symbol;
                return true;
            }

            return false;
        }

        public TradeAlert CreateTradeAlertOnPriceTick(string symbol, Position position, double marketPrice)
        {
            var contract = GetContractForSymbol(symbol);
            var tradeAlert = new TradeAlert()
            {
                Ticker = position.Symbol,
                Open = marketPrice,
                Low = marketPrice,
                High = marketPrice,
                Price = marketPrice,
                Close = marketPrice,
                TotalQuantity = (double)position.Quantity,
                TrailPercentage = Model.Constants.TakeProfitTrailPctg,
                StopPrice = marketPrice,
                Bias = position.IsLong ? Model.Constants.SELL : Model.Constants.BUY,
                Symbol = contract.Symbol.ToUpper(),
                SecType = contract.SecType.ToUpper(),
                Exchange = contract.Exchange.ToUpper(),
                Currency = contract.Currency.ToUpper(),
            };

            return tradeAlert;
        }

        /// <summary>
        /// Update MarketData symbol-tickerid Map and Subscribe for each symbol
        /// </summary>
        private void SubscribeToRegularMarketData()
        {
            var mktDataNextIdGen = new PersistentIntegerGen(Model.Constants.ReqMarketData);
            var realTimeBarsNextIdGen = new PersistentIntegerGen(Model.Constants.ReqRealTimeBars);
            var bidAskDataNextIdGen = new PersistentIntegerGen(Model.Constants.BidAskMktData);
            var oneTimeHistoricalDataBarsIdGen = new PersistentIntegerGen(Model.Constants.BidAskMktData);

            foreach (var symbol in TradedSymbolConfig.AllTradedSymbols)
            {
                int mktDataTickerid = mktDataNextIdGen.GetNext();
                int realTimeBarsId = realTimeBarsNextIdGen.GetNext();
                int bidAskTicksId = bidAskDataNextIdGen.GetNext();

                Contract contract = new Contract();
                contract.Symbol = symbol;
                contract.SecType = "STK";
                contract.Exchange = "SMART";
                contract.Currency = "USD";

                // subscribe for market data and update maps dict
                ClientSocket.reqMktData(mktDataTickerid, contract, "", false, false, null);
                MktDataContractsToID.AddOrUpdate(mktDataTickerid, contract, (mktDataTickerid, contract) => contract);

                // Subscribe to Realtime Bars - Using Real Time Data From TradingView
                List<TagValue> realTimeBarsOptions = new();
                ClientSocket.reqRealTimeBars(realTimeBarsId, contract, 10, "TRADES", false, realTimeBarsOptions);
                RealTimeBarsContractsToID.AddOrUpdate(realTimeBarsId, contract, (realTimeBarsId, contract) => contract);

                //// subscribe for per symbol (get Bid/Ask Ticks)
                ClientSocket.reqTickByTickData(bidAskTicksId, contract, "BidAsk", 0, false);
                BidAskTickContractsToID.AddOrUpdate(bidAskTicksId, contract, (bidAskTicksId, contract) => contract);
            }
        }

        /// <summary>
        /// lastTradePrice is the most recent actual executed trade price on the market for a given symbol.
        /// It is not the bid or ask.
        /// It is the price at which a trade was matched (between buyer and seller).
        /// Used to Validate buyer/seller aggression to help validate other entry signals
        /// </summary>
        /// <param name="symbol"></param>
        /// <param name="price"></param>
        public void UpdateLastTradePrice(string symbol, double price)
        {
            LastTradePriceBySymbol.AddOrUpdate(
                symbol,
                price,                        // If not exists, add this
                (key, oldValue) => price      // If exists, update to this
            );
        }

        public bool TryGetLastTradePrice(string symbol, out double price)
        {
            return LastTradePriceBySymbol.TryGetValue(symbol, out price);
        }

        public double GetLastTradePriceOrDefault(string symbol, double defaultValue = 0.0)
        {
            if (TryGetLastTradePrice(symbol, out var price))
            {
                return price;
            }
            else
            {
                logger.Warn($"GetLastTradePriceOrDefault failed for {symbol}, returning default: {defaultValue}");
                logger.Error($"GetLastTradePriceOrDefault failed for {symbol}, returning default: {defaultValue}");
                return defaultValue;
            }
        }

        public void CancelMarketDataSubscriptions()
        {
            foreach (var kvp in RealTimeBarsContractsToID)
            {
                ClientSocket.cancelRealTimeBars(kvp.Key);
                Console.WriteLine($"Canceled realtimebars request for: {kvp.Value.Symbol}");
                logger.Info($"Canceled realtimebars request for: {kvp.Value.Symbol}");
            }
        }

        internal bool HasOpenPosition(Position? openPosition)
        {
            return openPosition != null && openPosition.Quantity != 0;
        }

        internal bool HasOpenOrders(Dictionary<long, OrderDetail> openOrders)
        {
            return openOrders.Count > 0;
        }

        public (bool, List<OrderDetail>) HasOpenExitOrders(string symbol)
        {
            var position = GetPosition(symbol);
            var openOrders = GetOpenOrdersBySymbol(symbol);
            var returnList = new List<OrderDetail>();
            bool hasExit = false;

            if (position == null || position.Quantity == 0 || openOrders == null || openOrders.Count == 0)
                return (hasExit, returnList);

            string exitSide = position.IsLong ? "SELL" : "BUY";

            foreach (var order in openOrders.Values)
            {
                if (order == null || !string.Equals(order.Ticker, symbol, StringComparison.OrdinalIgnoreCase))
                    continue;

                // Check if it's an exit-type order on the opposite side
                if (string.Equals(order.Action, exitSide, StringComparison.OrdinalIgnoreCase) &&
                    (order.OrderType == "LMT" || order.OrderType == "TRAIL" || order.OrderType == "MKT"))
                {
                    hasExit = true;
                    returnList.Add(order); ;
                }
            }

            return (hasExit, returnList); ;
        }


        /// <summary>
        /// Create a HistoricalData object and add to Historical Data Writer Queue
        /// The Historical Data Background Service will write this to the databasew
        /// </summary>
        /// <param name="alert"></param>
        internal void WriteHistoricalData(TradeAlert alert)
        {
            try
            {
                logger.Info($"Start Enqueue Historical Data for {alert.Ticker}");
                var endEt = alert.BarTimeEt; // <-- DateTimeOffset in Eastern (you already populate this)

                string symbol = alert.Ticker;
                HistoricalData historicalData = new HistoricalData();
                historicalData.Symbol = symbol;
                historicalData.BarTime = endEt.DateTime;
                historicalData.BarTimeUtc = endEt.UtcDateTime;
                historicalData.OpenPrice = alert.Open;
                historicalData.HighPrice = alert.High;
                historicalData.LowPrice = alert.Low;
                historicalData.ClosePrice = alert.Close;
                historicalData.Volume = alert.Volume;
                historicalData.LowerVwap = alert.LowerVWAP;
                historicalData.UpperVwap = alert.UpperVWAP;
                historicalData.ATR = alert.ATR;
                historicalData.EmaShort = alert.EmaShort;
                historicalData.EmaMid = alert.EmaMid;
                historicalData.RSI = alert.RSI;
                historicalData.RVOL = alert.RVOL;
                historicalData.LastTradedPrice = GetLastTradePriceOrDefault(alert.Ticker, alert.Price);
                historicalData.VWAP = alert.VWAP;
                historicalData.VWAPBandWidth = alert.UpperVWAP - alert.LowerVWAP;
                historicalData.VWAPBandPercent = (alert.UpperVWAP + alert.LowerVWAP) / 2.0 > 0
                                                ? historicalData.VWAPBandWidth / ((alert.UpperVWAP + alert.LowerVWAP) / 2.0)
                                                : 0.0;

                if (alert.Bbo != null)
                {
                    historicalData.IsStale = "False";
                    historicalData.BestBidSize = (double)alert.Bbo.BidSize;
                    historicalData.BestAskSize = (double)alert.Bbo.AskSize;
                    historicalData.BestBidPrice = (double)alert.Bbo.Bid;
                    historicalData.BestAskPrice = (double)alert.Bbo.Ask;
                }


                bool isExtendedHours = MarketClock.IsOutSideTradingHours();
                //var obiResult = _l2DataSvc.GetObiForEvaluation(alert, isExtendedHours);
                if (alert.ObiSnapshot != null)
                {
                    historicalData.ObiImbalance = alert.ObiSnapshot.Imbalance;
                    historicalData.ObiTotalAskVolume = alert.ObiSnapshot.TotalAskVolume;
                    historicalData.ObiTotalBidVolume = alert.ObiSnapshot.TotalBidVolume;
                    historicalData.MaxSpreadFrac = alert.ObiSnapshot.MaxSpreadFrac;      // FRACTION (0..1)
                    historicalData.AvgSpreadFrac = alert.ObiSnapshot.AvgSpreadFrac;      // FRACTION (0..1)
                    historicalData.TotalVolumeObi = alert.ObiSnapshot.TotalVolume;
                    historicalData.BaseObiThreshold = alert.ObiSnapshot.BaseObiThreshold;
                    historicalData.AdjustedObiThreshold = alert.ObiSnapshot.AdjustedObiThreshold;
                    historicalData.LiquidityTier = TradedSymbolConfig.GetLiquidityTier(alert.Symbol).ToString();
                    historicalData.OrderBookBias = alert.ObiSnapshot.OrderBookBias;     // e.g., "BUY"/"SELL"/"NEUTRAL"
                    historicalData.ObiTimestampUtc = alert.ObiSnapshot.Timestamp;
                    historicalData.AverageSpread = alert.ObiSnapshot.AvgSpreadFrac;
                }


                _historicalDataQueue.EnqueueAsync(historicalData);

                logger.Info($"Complete Enqueue Historical Data for {alert.Ticker}");
            }
            catch (Exception exc)
            {
                logger.Error($"Error Wtiting Historical Data for {alert.Ticker} \n {exc}");
            }
        }


        /// <summary>
        /// Write Tick Prize Record To Db
        /// Called from tickPrice callback
        /// </summary>
        public async void WriteTickPrizeRecordToDb(int tickerId, int field, double price, string symbol)
        {
            if (MarketClock.IsBetweenEightAmAndEightPmEst())
            {
                await _tickPriceQueue.EnqueueAsync(new TickPriceRecord
                {
                    Symbol = symbol,
                    Field = field,
                    Price = price,
                    TimestampUtc = TimeHelper.UtcNow,
                    TimestampEst = TimeHelper.EstNow
                });
            }
        }


        // ============================================================================
        // ==============  Members for tracking Entries / Exits =======================
        // ============================================================================

        private readonly ConcurrentDictionary<string, int> _netPos = new(); // signed position by symbol
        private readonly ConcurrentDictionary<string, ExitAcc> _exitAcc = new();
        // optional: mark when you tightened the trail because TP logic hit
        private readonly ConcurrentDictionary<string, bool> _trailTightened = new();

        private sealed class ExitAcc
        {
            public int ExitQty;                 // total shares that closed the current position
            public decimal ExitNotional;        // sum(price * qty) for the exit portion
            public int LastExitOrderId;
            public int LastExitPermId;
            public void Reset() { ExitQty = 0; ExitNotional = 0; LastExitOrderId = 0; LastExitPermId = 0; }
        }

        private static int SignedDelta(string ibSide, int shares)
        {
            // IBKR sends "BOT" or "SLD"
            bool isBuy = ibSide.Equals("BOT", StringComparison.OrdinalIgnoreCase);
            return isBuy ? shares : -shares;
        }

        private static bool SameSide(int a, int b) => Math.Sign(a) == Math.Sign(b);

        // call this where you tighten
        // 2) Public method so scoped services can mark the symbol as "tightened"
        public void MarkTrailTightened(string symbol)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(symbol))
                    _trailTightened[symbol] = true;
            }
            catch (Exception ex)
            {
                logger.Error($"MarkTrailTightened Exception: {ex}");
            }
        }


        private void HandleExecutionForTradeResult(Contract contract, Execution execution)
        {
            string symbol = contract.Symbol;
            int fillQty = (int)execution.Shares;
            decimal px = (decimal)execution.Price;
            int delta = SignedDelta(execution.Side, fillQty);  // + for buy, - for sell

            int oldPos = _netPos.TryGetValue(symbol, out var cur) ? cur : 0;
            int newPos = oldPos + delta;

            logger.Info($"Start HandleExecutionForTradeResult for {symbol}, fillQty: {fillQty}, Price: {px}, " +
                $"delta: {delta}, oldPos: {oldPos}, newPos: {newPos}");

            _netPos[symbol] = newPos; // update snapshot

            var nowEst = TimeHelper.EstNow;         // EST
            int orderId = execution.OrderId;
            int permId = (int)execution.PermId;

            // A) Opening position (old == 0) → entry stamp
            if (oldPos == 0)
            {
                bool isLong = delta > 0;
                _ = TradeResultWriter.StampEntryFillAsync(
                        _serviceProvider, symbol, isLong, permId, orderId, nowEst, px, fillQty);

                // fresh lifecycle → reset exit accumulator
                _exitAcc.GetOrAdd(symbol, _ => new ExitAcc()).Reset();
                return;
            }

            // B) Same-side fill → scale-in entry stamp
            if (SameSide(oldPos, delta))
            {
                bool isLong = oldPos > 0;
                _ = TradeResultWriter.StampEntryFillAsync(
                        _serviceProvider, symbol, isLong, permId, orderId, nowEst, px, fillQty);
                return;
            }

            // C) Opposite-side fill → reduces/offsets current position
            int reduceQty = Math.Min(Math.Abs(oldPos), Math.Abs(delta));  // used to close existing
            int entryRemainder = Math.Abs(delta) - reduceQty;                   // leftover opens opposite side (flip)
            bool wasLong = oldPos > 0;

            // accumulate exit portion for proper weighted exit average
            if (reduceQty > 0)
            {
                var acc = _exitAcc.GetOrAdd(symbol, _ => new ExitAcc());
                acc.ExitQty += reduceQty;
                acc.ExitNotional += px * reduceQty;
                acc.LastExitOrderId = orderId;
                acc.LastExitPermId = permId;
            }

            // if we flipped beyond flat, stamp remainder as a fresh entry on the new side
            if (entryRemainder > 0)
            {
                bool newIsLong = newPos > 0; // sign of new position
                _ = TradeResultWriter.StampEntryFillAsync(
                        _serviceProvider, symbol, newIsLong, permId, orderId, nowEst, px, entryRemainder);

                // new lifecycle begins; exit acc reset
                _exitAcc.GetOrAdd(symbol, _ => new ExitAcc()).Reset();
            }

            // Detect FLATTEN: old != 0 && new == 0
            if (newPos == 0 && oldPos != 0)
            {
                var acc = _exitAcc.GetOrAdd(symbol, _ => new ExitAcc());
                if (acc.ExitQty <= 0)
                {
                    // defensive fallback: close full oldPos at this fill price
                    acc.ExitQty = Math.Abs(oldPos);
                    acc.ExitNotional = px * acc.ExitQty;
                    acc.LastExitOrderId = orderId;
                    acc.LastExitPermId = permId;
                }

                var exitAvg = acc.ExitNotional / Math.Max(1, acc.ExitQty);
                var reason = (_trailTightened.TryGetValue(symbol, out var t) && t)
                                ? "TrailStopTightened"
                                : "TrailStop";
                _trailTightened[symbol] = false; // reset flag for next lifecycle

                _ = TradeResultWriter.RecordExitAsync(
                        _serviceProvider,
                        symbol: symbol,
                        isLong: wasLong,
                        exitOrderId: acc.LastExitOrderId,
                        exitPermId: acc.LastExitPermId,
                        exitTimeEst: nowEst,
                        exitAvgPrice: exitAvg,
                        exitQty: acc.ExitQty,
                        exitReason: reason
                    // commission/fees can be passed here if you aggregate from commissionReport
                    );

                acc.Reset();

                logger.Info($"Complete HandleExecutionForTradeResult for {symbol}, fillQty: {fillQty}, Price: {px}, " +
                            $"delta: {delta}, oldPos: {oldPos}, newPos: {newPos}");
            }
        }


    }


}
