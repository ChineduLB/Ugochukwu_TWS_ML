using DocumentFormat.OpenXml.Drawing.Charts;
using IBApi;
using log4net;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.TradeHandler;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    /// <summary>
    /// Handle Placement of new TP/SL orders
    /// </summary>
    public class ExitOrderPlacementManager
    {
        private static ILog logger = LogManager.GetLogger(typeof(ExitOrderPlacementManager));
        private readonly IServiceProvider _services;
        IbkrService _ibkrService;

        public ExitOrderPlacementManager(IbkrService ibkrService)
        {
            _ibkrService = ibkrService;
        }

        public IbkrService IbkrService { get; }

        public void SubmitExitOrder(string symbol, OrderDetail orderDetail)
        {

            // Find the active order for this symbol
            var activeOrders = _ibkrService.GetOpenOrdersBySymbol(orderDetail.Ticker);

            if (activeOrders.Count > 0)
            {
                throw new Exception($"[SubmitExitOrder] Orders Exist for {orderDetail.Ticker}");
            }

            logger.Info($"Start Submit ExitOrder Order Order - for {symbol}");

            _ibkrService.PlaceExitOrder(symbol, orderDetail);

            logger.Info($"Complete Submit ExitOrder Order Order - for {symbol}");
        }
    }

}
