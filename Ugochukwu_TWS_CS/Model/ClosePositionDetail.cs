using System.Text;

namespace Ugochukwu_TWS_CS.Model
{
    public class ClosePositionDetail
    {
        public static readonly ClosePositionDetail EmptyPositionDetail = new ClosePositionDetail();
        public double PositionQty { get; set; }
        public double PositionTotalCost { get; set; }
        public double PositionIndividualCost { get; set; }
        public double ClosePrice { get; set; }
        public double CloseCost { get; set; }
        public double UnrelaizedPnL { get; set; }
        public double CloseFee { get; set; }
        public double CloseQty { get; set; }
        public double CloseTotalQty { get; set; }
        public bool IsProfitable { get; set; }

        public string CloseAction { get; set; }
        public string Description { get; set; }
        public string Symbol { get; set; }

        public string Ticker { get; set; }

        public DateTime CloseDate { get; set; }
        public DateTime OpenDate { get; set; }

        public ClosePositionDetail(double positionQty, double positionPrice, double positionCost, double closePrice, double closeCost, 
            double unrealizedPnl, bool isProfitable, double closeFee, double closeQty, double closeTotalQty, string symbol, 
            string ticker, DateTime openDate, string closeAction, string description)
        {
            PositionQty = positionQty;
            PositionIndividualCost = positionPrice;
            PositionTotalCost = positionCost;
            ClosePrice = closePrice;
            CloseCost = closeCost;
            UnrelaizedPnL = unrealizedPnl;
            CloseFee = closeFee;
            CloseAction = closeAction;
            Description = description;
            CloseTotalQty = closeTotalQty;
            IsProfitable = isProfitable;
            Symbol = symbol;
            Ticker = ticker;
            OpenDate = openDate;
            CloseQty = closeTotalQty;
        }

        public ClosePositionDetail()
        {
        }

        public override string ToString()
        {
            StringBuilder result = new StringBuilder();
            result.Append("_ticker = ").Append(Ticker).AppendLine()
            .Append("CloseTotalQty = ").Append(CloseTotalQty).AppendLine()
            .Append("PositionQty = ").Append(PositionQty).AppendLine()
            .Append("PositionIndividualCost = ").Append(PositionIndividualCost).AppendLine()
            .Append("PositionTotalCost = ").Append(PositionTotalCost).AppendLine()
            .Append("ClosePrice = ").Append(ClosePrice).AppendLine()
            .Append("CloseCost = ").Append(CloseCost).AppendLine()
            .Append("UnrelaizedPnL = ").Append(UnrelaizedPnL).AppendLine()
            .Append("CloseFee = ").Append(CloseFee).AppendLine()
            .Append("CloseAction = ").Append(CloseAction).AppendLine()
            .Append("IsProfitable == ").Append(IsProfitable).AppendLine()
            .Append("OpenDate == ").Append(OpenDate).AppendLine()
            .Append("Description = ").Append(Description).AppendLine();

            return result.ToString();
        }
    }
}
