using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xunit;
using System.Threading.Tasks;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.TradeHandler.OrderManager;

namespace Ugochukwu_TWS_CS.Tests.Console.TradeHandler.OrderManager
{
    public sealed class StopLossManagerTest
    {
        [Fact]
        public void Test_CalculateEntryStopLossPercentage()
        {
            var position = new Position();
            string symbol = "QBTS";
            decimal totalQty = 200;
            position.Symbol = symbol;

            position.IsProfitable = true;
            position.Quantity = totalQty;
            position.EntryPrice = 16.05;
            //position.UnrealizedPnL = 5.0600000000002865;
            position.UnrealizedPnL = 30.00000000000007;

            //double currentPrice = 18.3653;
            //RealTimeBar latestBar = new RealTimeBar();
            //latestBar.UpperVwapBand = 18.2558;
            //latestBar.LowerVwapBand = 17.7643;
            //latestBar.ATR = 0.0846;

            double currentPrice = 14.76;
            RealTimeBar latestBar = new RealTimeBar();
            latestBar.UpperVwapBand = 14.6191;
            latestBar.LowerVwapBand = 14.5138;
            latestBar.VWAP = 14.5665;
            latestBar.ATR = 0.0526;

            OrderDetail detail = new OrderDetail();
            detail.Ticker = symbol;
            detail.TrailPercentage = 1.24;
            detail.OrderType = Model.Constants.TrailStopOrderType;

            var result = new StopLossManager().CalculateDynamicTighterTrailPct(position.EntryPrice,
                currentPrice, position, latestBar, detail);
            //var result = new StopLossManager().TryTightenTrailingStop(detail,position.EntryPrice, currentPrice, position, latestBar);

           
            Assert.True(result.IsUpdated);
        }
    }
}
