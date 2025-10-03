using IBApi;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    public static class OrderFactory
    {
        public static OrderDetail CreateMarketOrder(string action, decimal quantity, string symbol, double price)
        {
            return new OrderDetail
            {
                Ticker = symbol,
                Action = action,
                OrderType = Model.Constants.MarketOrderType,
                TotalQty = quantity,
                IsExit = true,
                LmtPrice = price, // Used in case of outside trading hours
                Price = price, // Used in case of outside trading hours
                Currency = Model.Constants.USD,
                SecType = Model.Constants.STK,
                Exchange = Model.Constants.SMART
            };
        }

        public static OrderDetail CreateTrailingStopOrder(string action, decimal quantity, double trailPercent, string symbol, double price)
        {
            return new OrderDetail
            {
                Ticker = symbol,
                Action = action,
                OrderType = Model.Constants.TrailStopOrderType,
                TotalQty = quantity,
                TrailPercentage = trailPercent,
                TrailStopPrice = 0, // IB will auto-calculate
                Transmit = true,
                IsExit = true,
                LmtPrice = price, // Used in case of outside trading hours
                Price = price, // Used in case of outside trading hours
                Currency = Model.Constants.USD,
                SecType = Model.Constants.STK,
                Exchange = Model.Constants.SMART
            };
        }

        public static OrderDetail CreateLimitOrder(string action, decimal quantity, string symbol, double lmtPrice)
        {
            return new OrderDetail
            {
                Ticker = symbol,
                Action = action,
                OrderType = Model.Constants.LimitOrderType,
                TotalQty = quantity,
                IsExit = true,
                LmtPrice = lmtPrice,
                Price = lmtPrice,
                Currency = Model.Constants.USD,
                SecType = Model.Constants.STK,
                Exchange = Model.Constants.SMART
            };
        }
    }

}
