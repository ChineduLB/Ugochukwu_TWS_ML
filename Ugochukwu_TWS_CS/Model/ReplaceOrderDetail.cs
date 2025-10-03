
using DocumentFormat.OpenXml.Drawing.Charts;
using System.Collections.Generic;

namespace Ugochukwu_TWS_CS.Model
{
    /// <summary>
    /// Data Structure for tracking Active Orders
    /// </summary>
    public class ReplaceOrderDetail
    {
        public ReplaceOrderDetail(string symbol, OrderDetail replacementOrder, bool isExit)
        {
            Symbol = symbol;
            ReplacementOrder = replacementOrder;
            IsExit = isExit;
            replacementOrder.IsExit = isExit;

        }

        public ReplaceOrderDetail()
        {
            
        }

        public string Symbol { get; set; }
        public OrderDetail OldOrder { get; set; }
        public OrderDetail ReplacementOrder { get; set; } = new OrderDetail();
        public bool IsExit { get; }

        // symbol, replacementOrder, isExit

        internal OrderDetail NewOrderFrom(OrderDetail order)
        {
            return new OrderDetail()
            {
                PermId = order.PermId,
                OrderId = order.OrderId,
                Account = order.Account,
                Ticker = order.Ticker,
                SecType = order.SecType,
                Exchange = order.Exchange,
                Action = order.Action,
                OrderType = order.OrderType,
                TotalQty = order.TotalQty,
                LmtPrice = order.LmtPrice,
                AuxPrice = order.AuxPrice,
                Status = order.Status,
                TrailPercentage = order.TrailPercentage,
                TrailStopPrice = order.TrailStopPrice,
                CumQty = order.CumQty,
                Currency = order.Currency,
                ActiveStartTime = order.ActiveStartTime,
                ActiveStopTime = order.ActiveStopTime,
                GoodTillDate = order.GoodTillDate,
            };
        }
    }
}
