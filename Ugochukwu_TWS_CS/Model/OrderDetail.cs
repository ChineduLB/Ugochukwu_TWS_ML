using IBApi;
using System.Text;

namespace Ugochukwu_TWS_CS.Model
{
    public class OrderDetail
    {
        public long PermId { get; set; }
        public int ClientId { get; set; }
        public int OrderId { get; set; }
        public string Account { get; set; }
        //public string Symbol { get; set; }
        public string Ticker { get; set; }
        public string SecType { get; set; } = Model.Constants.STK;
        public string Exchange { get; set; } = Model.Constants.SMART;
        public string Action { get; set; }
        public string OrderType { get; set; }
        public decimal TotalQty { get; set; }
        public double CashQyt { get; set; }
        public double LmtPrice { get; set; }
        public double AuxPrice { get; set; }
        public double TrailStopPrice { get; set; }
        public double TrailPercentage { get; set; }
        public string Status { get; set; }
        public string Currency { get; set; } = Model.Constants.USD;

        // Status Items
        public decimal Filled { get; set; }
        public decimal Remaining { get; set; }
        public double AvgFillPrice { get; set; }
        public int ParentId { get; set; }
        public double LastFillPrice { get; set; }

        public string LastFillTime { get; set; }
        public decimal LastSharesFilled { get; set; }
        public string LastExecId { get; set; }

        public string WhyHeld { get; set; }
        public double MktCapPrice { get; set; }

        public double CurrentMarketPrice { get; set; }

        // PNL Properties
        public double PositionCost { get; set; }
        public double CloseCost { get; set; }
        public double CostDiff { get; set; }
        public bool IsProfitable { get; set; }

        public string ActiveStartTime { get; set; }
        public string ActiveStopTime { get; set; }

        public string GoodTillDate { get; set; }
        public double Price { get; internal set; }

        public DateTime SubmitTime { get; set; }
        public bool IsBracketConverted { get; internal set; }
        public double CumQty { get; set; }

        public bool EnableOutsideRth { get; set; }

        public bool IsExit { get; internal set; }
        public bool Transmit { get; internal set; }
        public string ReplacementOrderType { get; internal set; }
        public double ParentEntryPrice { get; internal set; }

        public OrderDetail(long permid, int clientid, int orderid, string account, string symbol, string sectype, string exchange, string action, string ordertype,
            decimal totalQty, double cashQyt, double lmtPrice, double auxPrice, string status, double trailStopPrice, double trailPctg, string currency,
            string activeStartTime, string activeStopTime, string goodTillDate)
        {
            //OpenOrder.PermID: 24382464, ClientId: 0, OrderId: 325467180, Account: DU4960545, Symbol: EUR, SecType: CASH , Exchange: IDEALPRO, Action: BUY, OrderType: LMT, TotalQty: 25, CashQty: 0, LmtPrice: 1.09, AuxPrice: 0, Status: PreSubmitted
            PermId = permid;
            ClientId = clientid;
            OrderId = orderid;
            Account = account;
            Ticker = symbol;
            if (sectype == Model.Constants.CASH)
                Ticker = symbol + ".USD";
            else
                Ticker = symbol;

            SecType = sectype;
            Exchange = exchange;
            Action = action;
            OrderType = ordertype;
            TotalQty = totalQty;
            CashQyt = cashQyt;
            LmtPrice = lmtPrice;
            AuxPrice = auxPrice;
            Status = status;
            TrailStopPrice = trailStopPrice;
            TrailPercentage = trailPctg;
            Currency = currency;
            ActiveStartTime = activeStartTime;
            ActiveStopTime = activeStopTime;
            GoodTillDate = goodTillDate;
        }
        public OrderDetail()
        {
            
        }
        public override string ToString()
        {
            StringBuilder result = new StringBuilder();
            result.Append("Account = ").Append(Account).AppendLine()
            .Append("Ticker = ").Append(Ticker).AppendLine()
            .Append("SecType = ").Append(SecType).AppendLine()
            .Append("OrderType = ").Append(OrderType).AppendLine()
            .Append("Account = ").Append(Account).AppendLine()
            .Append("Status = ").Append(Status).AppendLine()
            .Append("Action = ").Append(Action).AppendLine()
            .Append("TotalQty = ").Append(TotalQty).AppendLine()
            .Append("LmtPrice = ").Append(LmtPrice).AppendLine()
            .Append("ParentEntryPrice = ").Append(ParentEntryPrice).AppendLine()
            .Append("AuxPrice = ").Append(AuxPrice).AppendLine()
            .Append("TrailStopPrice = ").Append(TrailStopPrice).AppendLine()
            .Append("TrailPercentage = ").Append(TrailPercentage).AppendLine()
            .AppendLine($"ParentOrderId: {ParentId}")
            .Append("OrderId = ").Append(OrderId).AppendLine()
            .Append("ClientId = ").Append(ClientId).AppendLine()
            .Append("CashQyt = ").Append(CashQyt).AppendLine()
            .Append("Exchange = ").Append(Exchange).AppendLine()
            .Append("Currency = ").Append(Currency).AppendLine()
            .Append("ActiveStartTime = ").Append(ActiveStartTime).AppendLine()
            .Append("ActiveStopTime = ").Append(ActiveStopTime).AppendLine()
            .Append("GoodTillDate = ").Append(GoodTillDate).AppendLine();

            return result.ToString();
        }

    }
}
