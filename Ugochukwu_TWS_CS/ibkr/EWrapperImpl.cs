using Azure.Core.GeoJson;
using DocumentFormat.OpenXml.Spreadsheet;
using IBApi;
using log4net;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Text;
using Ugochukwu_TWS_CS.BackTest;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using Ugochukwu_TWS_CS.TradeHandler;
using Ugochukwu_TWS_CS.TradeHandler.OrderManager;

namespace Ugochukwu_TWS_CS.ibkr
{
    public partial class IbkrService
    {
        public virtual void error(Exception e)
        {
            Console.WriteLine("Exception thrown: " + e);
            logger.Error("Exception thrown: " + e);
            throw e;
        }

        public virtual void error(string str)
        {
            Console.WriteLine("Error: " + str + "\n");
            logger.Error("Error: " + str);
        }

        //! [error]
        public virtual void error(int id, int errorCode, string errorMsg)
        {
            Console.WriteLine("Error. Id: " + id + ", Code: " + errorCode + ", Msg: " + errorMsg + "\n");
            logger.Error("Error. Id: " + id + ", Code: " + errorCode + ", Msg: " + errorMsg + "\n");

            if (errorCode == 1100 || errorCode == 101)
            {
                _isConnected = false;
                logger.Error($"IbkrApi._isConnected: {_isConnected}");
            }
            else if (errorCode == 1101 || errorCode == 1102)
            {
                _isConnected = true;
                logger.Error($"IbkrApi._isConnected: {_isConnected}");
            }
        }
        //! [error]

        public virtual void connectionClosed()
        {
            logger.Error("Connection closed.\n");
            _isConnected = false;
            _ = Task.Run(async () =>
            {
                await HandleReconnectAsync();
            });
        }

        private async Task HandleReconnectAsync()
        {
            int retryDelaySeconds = 5;
            int maxRetries = 10;
            int attempts = 0;

            while (!ClientSocket.IsConnected() && attempts < maxRetries)
            {
                attempts++;
                Console.WriteLine($"Reconnect attempt #{attempts}...");

                try
                {
                    ConnectApi(); // your method to establish connection
                    await Task.Delay(TimeSpan.FromSeconds(retryDelaySeconds));
                }
                catch (Exception ex)
                {
                    logger.Error($"Reconnect failed: {ex.Message}");
                }
            }

            if (ClientSocket.IsConnected())
            {
                logger.Info("Reconnected to TWS....");
                _isConnected = true;
            }
            else
            {
                logger.Info("Failed to reconnect after multiple attempts.");
                _isConnected = false;
            }
        }

        public virtual void currentTime(long time)
        {
            Console.WriteLine("Current Time: " + time + "\n");
        }

        //! [tickbytickbidask] 
        public void tickByTickBidAsk(int reqId, long time, double bidPrice, double askPrice, decimal bidSize, decimal askSize, TickAttribBidAsk tickAttribBidAsk)
        {
            Console.WriteLine("Tick-By-Tick. Request Id: {0}, TickType: BidAsk, Time: {1}, BidPrice: {2}, AskPrice: {3}, BidSize: {4}, AskSize: {5}, BidPastLow: {6}, AskPastHigh: {7}",
                reqId, Util.UnixSecondsToString(time, "yyyyMMdd-HH:mm:ss zzz"), bidPrice, askPrice, bidSize, askSize, tickAttribBidAsk.BidPastLow, tickAttribBidAsk.AskPastHigh);

            string symbol;
            if (!TryGetSymbolFromBidAskTicker(reqId, out symbol))
            {
                Console.WriteLine($"tickByTickBidAsk update failed, Unknown TickerId: {reqId}"); ;
                return;
            }

            //logger.Info($"Tick-By-Tick. for {symbol}, TickType: BidAsk, Time: {Util.UnixSecondsToString(time, "yyyyMMdd-HH:mm:ss zzz")}, " +
            //    $"BidPrice: {bidPrice}, AskPrice: {askPrice}, BidSize: {bidSize}, AskSize: {askSize}, BidPastLow: {tickAttribBidAsk.BidPastLow}, AskPastHigh: {tickAttribBidAsk.AskPastHigh}");

            var ts = DateTimeOffset.FromUnixTimeSeconds(time).UtcDateTime;
            _bboCache.UpdateFromTickByTickBidAsk(symbol, bidPrice, askPrice, bidSize, askSize, ts);
        }
        //! [tickbytickbidask]


        //! [ticksize]
        public virtual void tickSize(int tickerId, int field, decimal size)
        {
            Console.WriteLine("Tick Size for: _ticker Id:" + tickerId + ", Field: " + field + ", Size: " + size);

            string symbol;
            if (!TryGetSymbolFromMktDataTicker(tickerId, out symbol))
            {
                Console.WriteLine($"tickSize update failed, Unknown TickerId: {tickerId}"); ;
                return;
            }

            Console.WriteLine("Tick Size for: Symbol Id:" + symbol + ", Field: " + field + ", Size: " + size);


            var now = TimeHelper.EstNow;
            _bboCache.UpdateFromTickSize(symbol, field, size, now);

            // Write Record to DB
            //WriteTickSizeRecordToDb(tickerId, field, (double)size, symbol);
        }


        //! [tickprice]
        private DateTime _lastExitEvalTime = DateTime.MinValue;
        public virtual void tickPrice(int tickerId, int field, double price, TickAttrib attribs)
        {

            if (field != TickType.LAST || price <= 0)
                return;

            string symbol;
            if (!TryGetSymbolFromMktDataTicker(tickerId, out symbol))
            {
                Console.WriteLine($"TickPrice update failed, Unknown TickerId: {tickerId}"); ;
                return;
            }

            Console.WriteLine("Tick Price. Symbol: " + symbol + ", _ticker Id:" + tickerId + ", Field: " + field + ", Price: "
                + price + ", CanAutoExecute: " + attribs.CanAutoExecute + ", PastLimit: " + attribs.PastLimit + ", PreOpen: " + attribs.PreOpen);


            // Call the tickprice handler
            Console.WriteLine($"[tickPrice] Start Call UpdatePositionPnlOnPriceTick for Ticker: {symbol}");


            // update BBO Cache
            var now = TimeHelper.EstNow;
            _bboCache.UpdateFromTickPrice(symbol, field, price, now);


            // Update LastTraded Price
            UpdateLastTradePrice(symbol, price);

            // Only handle Tick for traded symbol
            if (TradedSymbolConfig.AllTradedSymbols.Contains(symbol))
            {
                UpdatePositionPnlOnPriceTick(symbol, price);
            }

            // Writes Tick record to db for Backtesting
            WriteTickPrizeRecordToDb(tickerId, field, price, symbol);

            Console.WriteLine($"[tickPrice] Complete Call UpdatePositionPnlOnPriceTick for Ticker: {symbol}");

        }



        //! [realtimebar]
        public virtual void realtimeBar(int reqId, long date, double open, double high, double low, double close, decimal volume, decimal WAP, int count)
        {
            if (close <= 0.0 || volume <= 0.0m)
            {
                Console.WriteLine("Price is Zero");
                return;
            }

            string symbol;
            if (!TryGetSymbolFromRealTimeBarReqId(reqId, out symbol))
            {
                logger.Error($"realtimeBar update failed, Unknown TickerId: {reqId}"); ;
                return;
            }

            var (timestr, estTime) = TimeHelper.ConvertRealTimeDateToTvFormat(date);
            Console.WriteLine("RealTimeBars. " + symbol + " - date: " + timestr + ", Open: " + open + ", High: " + high + ", Low: " + low + ", Close: " + close + ", Volume: " + volume + ", Count: " + count + ", WAP: " + WAP);

            // Only handle realtimeBars for traded symbol
            // Handles only Open Positions with Unfiled Orders or Open Positions without Exit Orders
            if (TradedSymbolConfig.AllTradedSymbols.Contains(symbol))
            {
                ManageOpenPositionsOnBarTick(symbol, date, open, high, low, close, volume, WAP, count);
            }

            ///
            /// - Create IBKR Alerts and enqueue - accumulates alerts until we have 1min worth, calculates and stores VWAP, EMA, RVOL, RSI etc.. per symbol
            /// Handles Unfilled Entry Orders and New Entry Orders only
            /// 
            var orch = _serviceProvider.GetRequiredService<MinuteAlertOrchestrator>();
            orch.OnIbkrRealTimeBar(new IbkrRealTimeBar
            {
                EpochSeconds = date,
                Symbol = symbol,
                Open = open,
                High = high,
                Low = low,
                Close = close,
                Volume = (long)volume,
                Wap = (double)WAP,
                Count = count
            });
        }
        //! [realtimebar]


        //! [nextvalidid]
        public virtual void nextValidId(int orderId)
        {
            logger.Info("Next Valid Id: " + orderId);

            // using this as IBKR sometimes gives same nextValidId across App restarts
            _orderIdProvider.SetNextOrderId(orderId);
            _isConnected = true;
        }
        //! [nextvalidid]

        //! [updateportfolio]
        public void updatePortfolio(Contract contract, decimal position, double marketPrice, double marketValue, double averageCost, double unrealizedPNL, double realizedPNL, string accountName)
        {
            Console.WriteLine("UpdatePortfolio. " + contract.Symbol + ", " + contract.SecType + " @ " + contract.Exchange
                + ": Quantity: " + position + ", MarketPrice: " + marketPrice + ", MarketValue: " + marketValue + ", AverageCost: " + averageCost
                + ", UnrealizedPNL: " + unrealizedPNL + ", RealizedPNL: " + realizedPNL + ", AccountName: " + accountName + "Currency: " + contract.Currency
                + ", LocalSymbol" + contract.LocalSymbol + ", TradingClass: " + contract.TradingClass);
            Console.WriteLine("Portfolio Updated @ ==> " + TimeHelper.EstNow.ToString());
        }

        //! [updateportfolio]

        public void PlaceIbkrOrder(int orderId, Contract contract, Order order, bool isExit = false, bool isChildOrder = false)
        {
            logger.Info($"Start PlaceIbkrOrder Order for: {contract.Symbol}, Action: {order.Action}, Quantity: {order.TotalQuantity}, isExit: {isExit}");

            placeOrder(orderId, contract, order);
            UpdateOrdersTracker(order, contract, isExit);
            //LogCurrentCallStack("PlaceIbkrOrder");
            logger.Info($"Complete PlaceIbkrOrder Order for: {contract.Symbol}, Action: {order.Action}, Quantity: {order.TotalQuantity}, isExit: {isExit}, IsLong:");
        }

        public virtual void placeOrder(int orderId, Contract contract, Order order)
        {
            logger.Info("placeOrder. ID: " + orderId + ", " + contract.Symbol +
                              ", " + contract.SecType + " @ " + contract.Exchange +
                              ": " + order.Action + ", " + order.OrderType + " " +
                              order.TotalQuantity + "\n");
            ClientSocket.placeOrder(orderId, contract, order);
        }


        public virtual void openOrder(int orderId, Contract contract, Order order, OrderState orderState)
        {
            logger.Info("OpenOrder. PermID: " + order.PermId + ", ClientId: " + order.ClientId + ", OrderId: " + orderId + ", Account: " + order.Account +
                ", Symbol: " + contract.Symbol + ", SecType: " + contract.SecType + " , Exchange: " + contract.Exchange + ", Action: " + order.Action + ", OrderType: " + order.OrderType +
                ", TotalQty: " + order.TotalQuantity + ", CashQty: " + order.CashQty + ", LmtPrice: " + order.LmtPrice + ", AuxPrice: " + order.AuxPrice + ", Status: " + orderState.Status);


            var orderDetail = new OrderDetail(order.PermId, order.ClientId, orderId, order.Account, contract.Symbol, contract.SecType, contract.Exchange,
                order.Action, order.OrderType, order.TotalQuantity, order.CashQty, order.LmtPrice, order.AuxPrice, orderState.Status, order.TrailStopPrice,
                order.TrailingPercent, contract.Currency, order.ActiveStartTime, order.ActiveStopTime, order.GoodTillDate);

            // Remove from Temp Orders, Add to submitted Orders
            OrderManager.OnOpenOrder(order.PermId, orderDetail);

            logger.Info($"Complete OpenOrder. Symbol: {contract.Symbol}, Status: {orderState.Status}, PermID: {order.PermId}, OrderId: {orderId}, Action: {order.Account}, OrderType: {order.OrderType} ");
        }

        //! [orderstatus]
        public virtual void orderStatus(int orderId, string status, decimal filled, decimal remaining, double avgFillPrice, long permId,
            int parentId, double lastFillPrice, int clientId, string whyHeld, double mktCapPrice)
        {
            logger.Info("OrderStatus. Id: " + orderId + ", Status: " + status + ", Filled: " + filled + ", Remaining: " + remaining
                + ", AvgFillPrice: " + avgFillPrice + ", PermId: " + permId + ", ParentId: " + parentId + ", LastFillPrice: " + lastFillPrice + ", ClientId: " + clientId + ", WhyHeld: " + whyHeld + ", MktCapPrice: " + mktCapPrice);


            var orderDetail = new OrderDetail()
            {
                OrderId = orderId,
                Status = status,
                Filled = filled,
                Remaining = remaining,
                AvgFillPrice = avgFillPrice,
                PermId = permId,
                ParentId = parentId,
                LastFillPrice = lastFillPrice,
                ClientId = clientId,
                WhyHeld = whyHeld,
                MktCapPrice = mktCapPrice
            };

            // Remove from tempOrders, Adds to _submittedOrders
            var updatedDetail = OrderManager.UpdateOrderStatus(permId, orderDetail);

        }
        //! [orderstatus]

        public void RequestOpenOrders()
        {
            ClientSocket.reqOpenOrders();
        }

        public virtual void openOrderEnd()
        {
            // Handle OpenOrder End
            Console.WriteLine("openOrderEnd");
        }

        //! [execdetails]
        public virtual void execDetails(int reqId, Contract contract, Execution execution)
        {
            logger.Info($"ExecDetails. reqId: {reqId}, Symbol: {contract.Symbol}, SecType: {contract.SecType}, Currency:{contract.Currency}, " +
                $" ExecId: {execution.ExecId}, OrderId: {execution.OrderId}, Shares: {execution.Shares}, LastLiquidity: {execution.LastLiquidity}");

            // Update Orders Store
            long permId = execution.PermId;
            OrderManager.UpdateOrdersOnExceDetailCallBack(reqId, contract, execution);

            // Update Daily PNL Tracker and PositionsManager
            ExecTracker.ProcessExecution(contract, execution);

            // New: trade result lifecycle (entry/flatten/flip)
            try
            {
                logger.Info($"Start execDetails.HandleExecutionForTradeResult for {contract.Symbol}, " +
                    $"OrderId: {execution.OrderId}, Shares: {execution.Shares}, LastLiquidity: {execution.LastLiquidity}");

                HandleExecutionForTradeResult(contract, execution);

                logger.Info($"Complete execDetails.HandleExecutionForTradeResult for {contract.Symbol}, " +
                    $"OrderId: {execution.OrderId}, Shares: {execution.Shares}, LastLiquidity: {execution.LastLiquidity}");
            }
            catch (Exception ex)
            {
                logger.Error($"HandleExecutionForTradeResult failed for {contract.Symbol}: {ex}");
            }
        }
        //! [execdetails]



        //! [execdetailsend]
        public virtual void execDetailsEnd(int reqId)
        {
            Console.WriteLine("ExecDetailsEnd. " + reqId + "\n");
        }
        //! [execdetailsend]

        public virtual void cancelOrder(int orderId, OrderCancel orderCancel)
        {
            logger.Info("Start cancelOrder. ID: " + orderId + "\n");
            ClientSocket.cancelOrder(orderId, orderCancel);
            logger.Info("Complete cancelOrder. ID: " + orderId + "\n");
        }

        //! [contractdetails]
        public virtual void contractDetails(int reqId, ContractDetails contractDetails)
        {
            logger.Info("ContractDetails begin. ReqId: " + reqId);
            printContractMsg(contractDetails.Contract);
            printContractDetailsMsg(contractDetails);
            logger.Info("ContractDetails end. ReqId: " + reqId);
        }
        //! [contractdetails]


        public void printContractDetailsSecIdList(List<TagValue> secIdList)
        {
            if (secIdList != null && secIdList.Count > 0)
            {
                Console.Write("\tSecIdList: {");
                foreach (TagValue tagValue in secIdList)
                {
                    Console.Write(tagValue.Tag + "=" + tagValue.Value + ";");
                }
                Console.WriteLine("}");
            }
        }


        //! [updatemktdepth]
        public virtual void updateMktDepth(int tickerId, int position, int operation, int side, double price, decimal size)
        {
            if (!_l2TickerIdToSymbol.TryGetValue(tickerId, out var symbol))
                return;

            Console.WriteLine($"Received updateMktDepth for: {symbol}, position: {position}, operation: {operation}, Side: {side}, Price: {price}, Size: {size} ");

            _l2DataSvc.Update(symbol, position, operation, side, price, size, null);

            //var snapshot = _l2DataSvc.GetSnapshot(symbol);
            //if (snapshot != null)
            //{
            //    _l2DataSvc.AddSnapshot(symbol, snapshot);
            //}
        }
        //! [updatemktdepth]

        //! [updatemktdepthl2]
        public virtual void updateMktDepthL2(int tickerId, int position, string marketMaker, int operation, int side, double price, decimal size, bool isSmartDepth)
        {
            if (!_l2TickerIdToSymbol.TryGetValue(tickerId, out var symbol))
            {
                var msg = $"Missing Symbol updateMktDepthL2 lookup for: {tickerId}, Missing in _l2TickerIdToSymbol, " +
                    $"Side: {side}, Price: {price}, Size: {size}, marketMaker: {marketMaker}, isSmartDepth: {isSmartDepth} ";
                logger.Error(msg);
                logger.Warn(msg);
                logger.Info(msg);
                return;
            }

            Console.WriteLine($"Received updateMktDepthL2 for: {symbol}, position: {position}, Side: {side}, Price: {price}, " +
                $"Size: {size}, operation: {operation}, marketMaker: {marketMaker}, isSmartDepth: {isSmartDepth} ");

            _l2DataSvc.Update(symbol, position, operation, side, price, size, marketMaker);

        }
        //! [updatemktdepthl2]



        //! [_position]
        public virtual void position(string account, Contract contract, decimal pos, double avgCost)
        {
            logger.Info("PositionUpdate: Account: " + account + " - Symbol: " + contract.Symbol + ", SecType: "
                + contract.SecType + ", Currency: " + contract.Currency + ", Quantity: " + pos + ", Avg cost: " + avgCost);

            PositionsManager.SetPositionFromBroker(account, contract, pos, avgCost);
        }
        //! [_position]

        //! [positionend]
        public virtual void positionEnd()
        {
            PositionsManager.OnPositionsEnd();

        }
        //! [positionend]





        //! [mktDepthExchanges]
        public void mktDepthExchanges(DepthMktDataDescription[] depthMktDataDescriptions)
        {
            Console.WriteLine("Market Depth Exchanges:");

            foreach (var depthMktDataDescription in depthMktDataDescriptions)
            {
                Console.WriteLine("Depth Market Data Description: Exchange: {0}, Security Type: {1}, Listing Exch: {2}, Service Data Type: {3}, Agg Group: {4}",
                    depthMktDataDescription.Exchange, depthMktDataDescription.SecType,
                    depthMktDataDescription.ListingExch, depthMktDataDescription.ServiceDataType,
                    depthMktDataDescription.AggGroup != Int32.MaxValue ? depthMktDataDescription.AggGroup.ToString() : ""
                    );
            }
        }
        //! [mktDepthExchanges]



        //! [pnl]
        public void pnl(int reqId, double dailyPnL, double unrealizedPnL, double realizedPnL)
        {
            Console.WriteLine("PnL. Request Id: {0}, Daily PnL: {1}, Unrealized PnL: {2}, Realized PnL: {3}", reqId, dailyPnL, unrealizedPnL, realizedPnL);
        }
        //! [pnl]

        //! [pnlsingle]
        public void pnlSingle(int reqId, decimal pos, double dailyPnL, double unrealizedPnL, double realizedPnL, double value)
        {
            Console.WriteLine("PnL Single. Request Id: {0}, Pos {1}, Daily PnL {2}, Unrealized PnL {3}, Realized PnL: {4}, Value: {5}", reqId, pos, dailyPnL, unrealizedPnL, realizedPnL, value);
            //UpdatePnL(reqId, pos, dailyPnL, unrealizedPnL, realizedPnL, value);
        }
        //! [pnlsingle]



        //! [completedorder]
        public virtual void completedOrder(Contract contract, Order order, OrderState orderState)
        {
            Console.WriteLine("CompletedOrder. PermID: " + order.PermId + ", ParentPermId: " + Util.LongMaxString(order.ParentPermId) + ", Account: "
                + order.Account + ", Symbol: " + contract.Symbol + ", SecType: " + contract.SecType +
                " , Exchange: " + contract.Exchange + ", Action: " + order.Action + ", OrderType: " + order.OrderType + ", TotalQty: " + order.TotalQuantity +
                ", CashQty: " + order.CashQty + ", FilledQty: " + order.FilledQuantity + ", LmtPrice: " + order.LmtPrice + ", AuxPrice: "
                + order.AuxPrice + ", Status: " + orderState.Status +
                ", CompletedTime: " + orderState.CompletedTime + ", CompletedStatus: " + orderState.CompletedStatus);
        }
        //! [completedorder]

        //! [completedordersend]
        public virtual void completedOrdersEnd()
        {
            Console.WriteLine("CompletedOrdersEnd");
        }

        public void error(int id, long errorTime, int errorCode, string errorMsg, string advancedOrderRejectJson)
        {
            Console.WriteLine($"id: {id}, id: {errorTime}, id: {errorCode}, id: {errorMsg}, id: {advancedOrderRejectJson}");
            logger.Error($"id: {id}, id: {errorTime}, id: {errorCode}, id: {errorMsg}, id: {advancedOrderRejectJson}");
        }


        //! [historicaldata]
        public virtual void historicalData(int reqId, Bar bar)
        {
            // IbkrHistoryIngestService makes request for history bars
            // this handles the data as they arrive by invoking the delegate
            Console.WriteLine("HistoricalData recieved. " + reqId + " - Time: " + bar.Time + ", Open: " + bar.Open + ", High: " + bar.High + ", Low: " + bar.Low + ", Close: " + bar.Close + ", Volume: " + bar.Volume + ", Count: " + bar.Count + ", WAP: " + bar.WAP);
            //HistoricalBar?.Invoke(reqId, bar);
        }
        //! [historicaldata]


        //! [historicaldataend]
        public virtual void historicalDataEnd(int reqId, string startDate, string endDate)
        {
            // IbkrHistoryIngestService makes request for history bars
            // this handles the data as they arrive by invoking the delegate
            Console.WriteLine("HistoricalDataEnd - " + reqId + " from " + startDate + " to " + endDate);
            //HistoricalDataEnded?.Invoke(reqId, startDate, endDate);
        }
        //! [historicaldataend]

    }
}
