using IBApi;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr
{
    public partial class IbkrService
    {
        public int PlaceForexShortEntryAndTrailStopOrder(TradeAlert tradeAlert)
        {

            Order parentOrder = new Order();
            Order stopLossOrder = new Order();
            Contract contract = new Contract();

            contract.Symbol = tradeAlert.Ticker.ToUpper(); // "EUR"
            contract.SecType = tradeAlert.SecType.ToUpper(); // "CASH";
            contract.Exchange = tradeAlert.Exchange.ToUpper(); // "IDEALPRO";
            contract.Currency = tradeAlert.Currency.ToUpper(); // "USD";

            // EntryOrder Order Details
            //NextOrderId++;
            parentOrder.OrderId = NextOrderId;
            parentOrder.OrderType = "STP LMT";
            parentOrder.LmtPrice = GetDecimalRounding(tradeAlert, tradeAlert.Price);// Math.Round(_tradeAlert.Price, 2, MidpointRounding.AwayFromZero);
            var plusPctg = Math.Round((parentOrder.LmtPrice * 0.002), 2, MidpointRounding.AwayFromZero);
            parentOrder.AuxPrice = parentOrder.LmtPrice + plusPctg;
            parentOrder.Action = "SELL";
            parentOrder.TotalQuantity = Math.Abs(Convert.ToInt32(tradeAlert.TotalQuantity));
            parentOrder.Transmit = false; // set to false so it desn't get transmitted by itself
            parentOrder.Tif = "GTC"; // Time in Force --> Good Till Cancelled

            // Stop Loss Order Details
            //NextOrderId++;
            //stopLossOrder.OrderId = IbkrApi.IBClient.NextOrderId;
            stopLossOrder.OrderId = parentOrder.OrderId + 1;
            stopLossOrder.Action = "BUY";
            stopLossOrder.TotalQuantity = Math.Abs(Convert.ToInt32(tradeAlert.TotalQuantity));
            stopLossOrder.OrderType = "TRAIL";
            var trailValue = _stopLossManager.CalculateEntryStopLossPercentage(tradeAlert, PositionType.Short);//Model.Constants.GetInitialTrailPctgValue(tradeAlert);
            stopLossOrder.TrailingPercent = Math.Round(trailValue, 2, MidpointRounding.AwayFromZero);
            stopLossOrder.ParentId = parentOrder.OrderId;
            stopLossOrder.Transmit = true; // set this to True so it activates the parent order
            stopLossOrder.Tif = "GTC"; // Time in Force --> Good Till Cancelled

            //orderInfo. = true;
            PlaceIbkrOrder(parentOrder.OrderId, contract, parentOrder);
            PlaceIbkrOrder(stopLossOrder.OrderId, contract, stopLossOrder, false, true);

            LogPlacedTrailOrderCompleteDetail(contract, parentOrder, stopLossOrder, "PlaceShortEntryAndTrailStopOrder");

            return 0;
        }

        public int PlaceForexLongEntryAndTrailStopOrder(TradeAlert tradeAlert)
        {
            logger.Info($"Start PlaceLongEntryAndTrailStopOrder for {tradeAlert.Ticker}");

            Order parentOrder = new Order();
            Order stopLossOrder = new Order();
            Contract contract = new Contract();

            contract.Symbol = tradeAlert.Ticker.ToUpper(); // "EUR"
            contract.SecType = tradeAlert.SecType.ToUpper(); // "CASH";
            contract.Exchange = tradeAlert.Exchange.ToUpper(); // "IDEALPRO";
            contract.Currency = tradeAlert.Currency.ToUpper(); // "USD";

            // EntryOrder Order Details
            //NextOrderId++;
            parentOrder.OrderId = NextOrderId;
            parentOrder.OrderType = "STP LMT";
            parentOrder.LmtPrice = GetDecimalRounding(tradeAlert, tradeAlert.Price); // Math.Round(_tradeAlert.Price, 2, MidpointRounding.ToZero);
            var minusPctg = Math.Round((parentOrder.LmtPrice * 0.002), 2, MidpointRounding.AwayFromZero);
            parentOrder.AuxPrice = parentOrder.LmtPrice - minusPctg;
            parentOrder.Action = Model.Constants.BUY;
            parentOrder.TotalQuantity = Math.Abs(Convert.ToInt32(tradeAlert.TotalQuantity));
            parentOrder.Transmit = false; // set to false so it desn't get transmitted by itself
            parentOrder.Tif = "GTC"; // Time in Force --> Good Till Cancelled
            //parentOrder.OutsideRth = true;

            // Stop Loss Order Details
            //NextOrderId++;
            //stopLossOrder.OrderId = IbkrApi.IBClient.NextOrderId;
            stopLossOrder.OrderId = parentOrder.OrderId + 1;
            stopLossOrder.Action = Model.Constants.SELL;
            stopLossOrder.TotalQuantity = Math.Abs(Convert.ToInt32(tradeAlert.TotalQuantity));
            stopLossOrder.OrderType = "TRAIL";
            var trailValue = _stopLossManager.CalculateEntryStopLossPercentage(tradeAlert, PositionType.Long); //Model.Constants.GetInitialTrailPctgValue(tradeAlert);
            stopLossOrder.TrailingPercent = Math.Round(trailValue, 2, MidpointRounding.ToZero);
            stopLossOrder.ParentId = parentOrder.OrderId;
            stopLossOrder.Transmit = true; // set this to True so it activates the parent order
            stopLossOrder.Tif = "GTC"; // Time in Force --> Good Till Cancelled
            //stopLossOrder.OutsideRth = true;

            //orderInfo. = true;
            PlaceIbkrOrder(parentOrder.OrderId, contract, parentOrder);
            PlaceIbkrOrder(stopLossOrder.OrderId, contract, stopLossOrder, false, true);

            LogPlacedTrailOrderCompleteDetail(contract, parentOrder, stopLossOrder, "PlaceLongEntryAndTrailStopOrder");

            return 0;
        }
    }
}
