using Azure.Core;
using IBApi;
using log4net;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr
{
    public partial class IbkrService
    {

        public Position? GetPosition(string symbol)
        {
            var pos = PositionsManager.GetPosition(symbol);
            if (pos != null)
            {
                pos.RecentBars = GetRecentBars(symbol);
            }
            return pos;
        }

        public void LogAllOpenPositions()
        {
            PositionsManager.LogAllOpenPositions();
        }

        public List<string> GetAllCurrentlyActiveSymbols()
        {
            List<string> openPositionsSymbols = PositionsManager.GetAllOpenPositionSymbols();
            List<string> openOrdersSymbols = OrderManager.GetAllOpenOrderSymbols();

            return openPositionsSymbols.Concat(openOrdersSymbols).Distinct().ToList();
        }


        public List<Position> GetAllOpenPositions()
        {
            return PositionsManager.GetAllOpenPositions();
        }

        public List<OrderDetail> GetAllOpenOrders()
        {
            var allOrders = OrderManager.GetAllOpenOrders();
            return allOrders
                .Select(kvp => kvp.Value)
                .ToList();
        }

        public Dictionary<long, OrderDetail> GetOpenOrdersBySymbol(string symbol)
        {
            return OrderManager.GetOpenOrdersBySymbol(symbol);
        }


        public void UpdateOrdersTracker(Order order, Contract contract, bool isExit = false)
        {
            OrderManager.UpdatePlacedOrderTracker(order, contract, isExit);
        }
    }
}
