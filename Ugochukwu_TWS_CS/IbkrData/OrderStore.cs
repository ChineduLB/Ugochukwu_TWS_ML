//using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.Office2016.Drawing.ChartDrawing;
using IBApi;
//using IBApi.protobuf;
using log4net;
using System.Collections.Concurrent;
using System.Text;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.IbkrData
{
    
    public class OrderStore
    {
        private static ILog logger = LogManager.GetLogger(typeof(OrderStore));
        public static readonly OrderStore EmptyOrder = new OrderStore();
        //public ConcurrentDictionary<OrderIdPermId, OrderDetail> _submittedOrders = new();

        public OrderStore()
        { }

        public ConcurrentDictionary<long, OrderDetail> _submittedOrders = new();
        public ConcurrentDictionary<int, OrderDetail> _tempOrders = new(); // orderId → Order
        private readonly ConcurrentDictionary<long, bool> _openOrdersFromIBKR = new();


        /// <summary>
        /// Store submitted orders here till Ack. is recieved from IBKR, then move to _submittedOrders
        /// Because we only get Permid from IBKR after Ack, and Orderid is not usable across app restarts
        /// </summary>
        /// <param name="orderId"></param>
        /// <param name="order"></param>
        public void AddTempOrder(int orderId, OrderDetail order)
        {
            logger.Info($"Start Add Temp Order for: {order.Ticker}, OrderId: {orderId} ");
            _tempOrders.AddOrUpdate(orderId, order, (key, existing) => order);
            logger.Info($"Complete Add Temp Order for: {order.Ticker}, OrderId: {orderId} ");
        }

        public void UpdatePlacedOrderTracker(Order order, Contract contract, bool isExit = false)
        {
            var submitteOrder = new OrderDetail()
            {
                PermId = order.PermId,
                OrderId = order.OrderId,
                ParentId = order.ParentId,
                Ticker = contract.Symbol,
                OrderType = order.OrderType,
                Action = order.Action,
                TotalQty = order.TotalQuantity,
                LmtPrice = order.LmtPrice,
                SecType = contract.SecType,
                Exchange = contract.Exchange,
                Currency = contract.Currency,
                AuxPrice = order.AuxPrice,
                TrailPercentage = order.TrailingPercent,
                CashQyt = order.CashQty,
                Status = Model.Constants.AwaitingAcknowledgement,
                SubmitTime = TimeHelper.EstNow,
                EnableOutsideRth = order.OutsideRth,
                ParentEntryPrice = order.LmtPrice, // the lmtPrice is populated in Tradingbot for TrailOrders to track this
                IsExit = isExit
            };

            AddTempOrder(order.OrderId, submitteOrder);
        }

        public OrderDetail? UpdateOrderStatus(long permId, OrderDetail order)
        {
            logger.Info($"Start UpdateOrderStatus for OrderId: {order.OrderId}, " +
                $"PermId: {permId}, Status: {order.Status}, \n{order} ");

            // Hack to keep track of Parent order entry price for trail orders
            _tempOrders.TryGetValue(order.OrderId, out var tmpOrder);
            if (tmpOrder != null && tmpOrder.OrderType == Model.Constants.TrailStopOrderType)
            {
                order.ParentEntryPrice = tmpOrder.ParentEntryPrice;
            }

            // Remove Temp Order
            RemoveTempOrder(order.OrderId);

            if (!_submittedOrders.TryGetValue(permId, out OrderDetail orderDetail))
            {
                orderDetail = new OrderDetail();
                _submittedOrders[permId] = orderDetail;
                logger.Error($"Missing Submitted Order, OrderId: {order.OrderId}, PermId: {permId} On UpdateOrderStatus");
            }

            orderDetail.PermId = permId;
            orderDetail.Status = order.Status;
            orderDetail.LastSharesFilled = order.LastSharesFilled;
            orderDetail.OrderId = order.OrderId;
            orderDetail.ParentId = order.ParentId;
            orderDetail.LastFillPrice = order.LastFillPrice;
            orderDetail.ClientId = order.ClientId;
            orderDetail.WhyHeld = order.WhyHeld;
            orderDetail.MktCapPrice = order.MktCapPrice;
            orderDetail.AvgFillPrice = order.AvgFillPrice;
            orderDetail.Filled = order.Filled;
            orderDetail.Remaining = order.Remaining;
            orderDetail.ParentEntryPrice = order.ParentEntryPrice;

            // If Order is filled or cancelled, remove from filled Orders
            if (order.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) ||
                order.Status.Equals("Inactive", StringComparison.OrdinalIgnoreCase) ||
                order.Status.Equals("Filled", StringComparison.OrdinalIgnoreCase) ||
                order.Status.Equals("ApiCancelled", StringComparison.OrdinalIgnoreCase))
            {
                RemoveFiledOrCancelledOrderFromSubmittedOrders(permId, orderDetail);
            }

            logger.Info($"Complete UpdateOrderStatus for OrderId: {order.OrderId}, PermId: {permId}. Status: {orderDetail.Status}\n{orderDetail} ");

            return orderDetail;
               
        }

        /// <summary>
        /// Called from orderStatus Callback to remove filled and cancelled orders
        /// and Market Closed Cleanup Service
        /// </summary>
        /// <param name="permId"></param>
        /// <param name="orderDetail"></param>
        public void RemoveFiledOrCancelledOrderFromSubmittedOrders(long permId, OrderDetail orderDetail)
        {
            var toRemove = _submittedOrders.FirstOrDefault(kvp => kvp.Value.OrderId == orderDetail.OrderId );
            if (toRemove.Key != 0)
            {
                RemoveSubmittedOrder(toRemove.Key);
                logger.Info($" Removed Filled, Cancelled or Inactive Order: {toRemove.Key} for Symbol: {orderDetail.Ticker} from _submittedOrders");
            }
        }

        public bool RemoveTempOrder(int orderid)
        {
            if (_tempOrders.TryRemove(orderid, out var orderDetail))
            {
                logger.Info($"Removed Temp Order: \n{orderDetail.ToString()}");
                return true;
            }
            else
            {
                logger.Info($"Could not Find Temp OrderId: {orderid} in _tempOrders:");
                return false;
            }
        }

        public void RemoveSubmittedOrder(long permId)
        {
            if (_submittedOrders.TryRemove(permId, out var orderDetail))
            {
                logger.Info($"Removed Submitted Order: \n{orderDetail.ToString()}");
            }
        }

        /// <summary>
        /// Called from execDetails CallBack
        /// </summary>
        public void AddOrUpdateOrderOnExecDetailCallBack(long permId, OrderDetail order)
        {
            logger.Info($"Start AddOrUpdateOrderOnExecDetailCallBack for: {order.Ticker}. Remove from TempOrders if Necessary and add to _submittedOrders");
            RemoveTempOrder(order.OrderId);

            if (_submittedOrders.TryGetValue(permId, out var detail))
            {
                logger.Info($"Start Update Order On ExecDetail CallBack for: {order.Ticker}. permId: {permId}, FillPrice: {order.Price}, SharesFilled: {order.LastSharesFilled}, " +
                    $"TotalQty: {detail.TotalQty}, CumQty: {detail.CumQty}, LastFillPrice: {detail.Price}, LastFillTime: {detail.LastFillTime}");

                detail.LastFillPrice = order.Price; // double
                detail.LastFillTime = order.LastFillTime; //string
                detail.LastSharesFilled = order.LastSharesFilled; //decimal
                detail.TotalQty += order.TotalQty; //decimal
                detail.LastExecId = order.LastExecId; //string
                detail.Price = order.Price;
                detail.Currency = order.Currency;
                detail.Exchange = order.Exchange;
                detail.OrderId = order.OrderId;
                detail.SecType = order.SecType;
                detail.CumQty = (double)order.CumQty;

                logger.Info($"Complete Update Order On ExecDetail CallBack for: {order.Ticker}. permId: {permId}, FillPrice: {detail.Price}, SharesFilled: {detail.LastSharesFilled}, " +
                    $"TotalQty: {detail.TotalQty}, CumQty: {detail.CumQty}, LastFillPrice: {detail.Price}, LastFillTime: {detail.LastFillTime} ...Details\n{detail}");

            }
            else
            {
                logger.Info($"Start Add new orderdetail to _submittedOrders.. Details: \n{order}");
                var addToSumbmit = _submittedOrders.AddOrUpdate(permId, order, (key, existing) => order);
            }
        }

        /// <summary>
        ///  Called from IBKR Event openOrder
        /// </summary>
        public void OnOpenOrder(long permId, OrderDetail orderDetail)
        {
            logger.Info($"Start Handle Open Order Acknowledgement for OrderId: {orderDetail.OrderId}, PermId: {permId}, " +
                $"Symbol: {orderDetail.Ticker}, TempOrdersCount: {_tempOrders.Count}, _submittedOrdersCount: {_submittedOrders.Count}");

            // Hack to keep track of Parent order entry price for trail orders
            _tempOrders.TryGetValue(orderDetail.OrderId, out var tmpOrder);
            if (tmpOrder != null && tmpOrder.OrderType == Model.Constants.TrailStopOrderType)
            {
                orderDetail.ParentEntryPrice = tmpOrder.ParentEntryPrice;
            }

            // Remove from Temp Order if existing in TempOrders
            RemoveTempOrder(orderDetail.OrderId);

            //orderDetail.Status = "Acknowledged";
            orderDetail.SubmitTime = TimeHelper.EstNow;

            //_latestOpenOrders[permId] = orderDetail;
            _submittedOrders[permId] = orderDetail;

            logger.Info($"Complete Handle Open Order Acknowledgement for OrderId: {orderDetail.OrderId},  PermId: {permId}, Symbol: {orderDetail.Ticker}" +
                $", TempOrdersCount: {_tempOrders.Count}, _submittedOrdersCount: {_submittedOrders.Count}");

        }


        /// <summary>
        /// Get list of all symbols for surrently placed orders
        /// </summary>
        /// <returns></returns>
        public ConcurrentDictionary<long, OrderDetail> GetAllOpenOrders()
        {
            var allOrders = new ConcurrentDictionary<long, OrderDetail>();
            foreach (var kvp in _tempOrders)
                allOrders[kvp.Key] = kvp.Value;
            foreach (var kvp in _submittedOrders)
                allOrders[kvp.Key] = kvp.Value;
            return allOrders;
        }

        


        public void LogAllOpenOrders(ibkr.IbkrService ibkrService)
        {
            try
            {
                int ctr = 0;
                StringBuilder sb = new StringBuilder();
                sb.AppendLine($"=== Current Temp Orders - Count: {_tempOrders.Count} ===");
                foreach (var valuePair in _tempOrders)
                {
                    var detail = valuePair.Value;
                    sb.Append($"{ctr++} - ").Append($"{detail.Ticker} == {detail.Status}, ActiveStartTime: {detail.ActiveStartTime}, " +
                        $"SubmitTime: {detail.SubmitTime}, OrderId: {detail.OrderId}, PermId: {detail.PermId}, Action: {detail.Action}, TotalQty: {detail.TotalQty}, " +
                        $"OrderType: {detail.OrderType}, LmtPrice: {detail.LmtPrice}, TrailStopPrice: {detail.TrailStopPrice}" +
                        $", AuxPrice: {detail.AuxPrice}, TrailPercentage: {detail.TrailPercentage}").AppendLine();
                }
               
                logger.Info(sb.ToString());

                sb.AppendLine($"=== Current Submitted Orders - Count: {_submittedOrders.Count}  ===");
                sb.Clear();
                foreach (var smpair in _submittedOrders)
                {
                    var smdetail = smpair.Value;
                    var recentBars = ibkrService.GetRecentBars(smdetail.Ticker);
                    if (recentBars.Count <= 0)
                        logger.Warn($"Missing recent bars for {smdetail.Ticker}");
                    else
                    {
                        RealTimeBar latestBar = recentBars[^1];
                        sb.Append($"{ctr++} - ").Append($"{smdetail.Ticker} == {smdetail.Status}, ActiveStartTime: {smdetail.ActiveStartTime}, " +
                             $"SubmitTime: {smdetail.SubmitTime}, Action: {smdetail.Action}, TotalQty: {smdetail.TotalQty}, " +
                             $"OrderType: {smdetail.OrderType}, LmtPrice: {smdetail.LmtPrice}, TrailStopPrice: {smdetail.TrailStopPrice}" +
                             $", AuxPrice: {smdetail.AuxPrice}, TrailPercentage: {smdetail.TrailPercentage}, CurrentMarketPrice: {latestBar.Price}, " +
                             $"OrderId: {smdetail.OrderId}, PermId: {smdetail.PermId},").AppendLine();
                    }
                }
                logger.Info(sb.ToString());
            }
            catch (Exception ex)
            {
                logger.Error($"Error Logging open orders: \n{ex}");
            }
        }


        public Dictionary<long, OrderDetail> GetOpenOrdersBySymbol(string symbol)
        {
            //LogAllOpenOrders();
            var allOrders = new Dictionary<long, OrderDetail>();

            foreach (var kvp in _tempOrders.Where(x => x.Value.Ticker == symbol))
                allOrders[kvp.Key] = kvp.Value;

            foreach (var kvp in _submittedOrders.Where(x => x.Value.Ticker == symbol))
                allOrders[kvp.Key] = kvp.Value;

            return allOrders;
        }

        /// <summary>
        /// Get list of all symbols for surrently placed orders
        /// </summary>
        /// <returns></returns>
        public List<string> GetAllOpenOrderSymbols()
        {
            var allOrders = GetAllOpenOrders();
            return allOrders
                .Select(kvp => kvp.Value.Ticker)
                .Distinct()
                .ToList();
        }


        


        /// <summary>
        /// Called from execDetails CallBack
        /// </summary>
        public void UpdateOrdersOnExceDetailCallBack(int reqId, IBApi.Contract contract, IBApi.Execution execution)
        {
            logger.Info($"UpdateOrdersOnExceDetailCallBack - permid: {execution.PermId}, orderid: {execution.OrderId}, time: {execution.Time}," +
                $" share: {execution.Shares}, execid: {execution.ExecId}" +
                $", symbol: {contract.Symbol}, currency: {contract.Currency}, exchange: {contract.Exchange}, sectype: {contract.SecType}");
            string side = execution.Side;
            bool isBuy = side == "BOT";

            if (!_submittedOrders.TryGetValue(execution.PermId, out var orderDetail))
            {
                orderDetail = new OrderDetail();
                _submittedOrders[execution.PermId] = orderDetail;
                logger.Warn($"Created New OrderDetail from Exec Details CallBack. Ticker: {contract.Symbol}, price: {execution.Price}, shares: {execution.Shares}");
            }
            else
                logger.Info($"Start Update Existing Order on ExceDetail CallBack. Ticker: {contract.Symbol}, price: {execution.Price}, shares: {execution.Shares}");

            var action = "UnknownSide";
            if (execution.Side == "BOT")
                action = Model.Constants.BUY;
            else if(execution.Side == "SLD")
                action = Model.Constants.SELL;

            orderDetail.LastFillPrice = execution.Price; // double
            orderDetail.LastFillTime = execution.Time; //string
            orderDetail.LastSharesFilled = execution.Shares; //decimal
            orderDetail.TotalQty += execution.Shares; //decimal
            orderDetail.LastExecId = execution.ExecId; //string
            orderDetail.Price = execution.Price;
            orderDetail.Currency = contract.Currency;
            orderDetail.Exchange = contract.Exchange;
            orderDetail.OrderId = execution.OrderId;
            orderDetail.SecType = contract.SecType;
            orderDetail.CumQty = (double)execution.CumQty;
            orderDetail.PermId = execution.PermId;
            orderDetail.Action = action;
            orderDetail.Ticker = contract.Symbol;

            AddOrUpdateOrderOnExecDetailCallBack(execution.PermId, orderDetail);
            
        }
    }
}
