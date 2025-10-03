using log4net;
using System.Text;
using Ugochukwu_TWS_CS.IbkrData;

namespace Ugochukwu_TWS_CS.Model
{
    public class Position
    {
        private static ILog logger = LogManager.GetLogger(typeof(Position));
        public string Symbol { get; set; }
        public decimal Quantity { get; set; }
        public double EntryPrice { get; set; }
        public double MarketPrice { get; set; }
        public double UnrealizedPnL { get; set; }

        public bool IsLong => Quantity > 0;
        public bool IsShort => Quantity < 0;
        public bool IsEmpty => Quantity == 0;


        public double TotalValue => (double)Quantity * EntryPrice;

        public bool IsProfitable { get; set; }
        public string PositionType { get; set; }

        public string SecType { get; set; }
        public string Exchange { get; set; }
        public string Currency { get; set; }

        public string Account { get; set; }

        public List<RealTimeBar> RecentBars { get; set; } = new();
        public bool IsTrending { get; set; }

        public double TakeProfitPrice { get; set; } = 0.0;
        public double TrailStopPrice { get; set; } = 0.0;
        public double TakeProfitPctg { get; set; }
        public TakeProfitSnapshot ProfitSnapshot { get; set; }

        public override string ToString()
        {
            try
            {
                StringBuilder result = new StringBuilder();
                result.Append("Symbol = ").Append(Symbol).AppendLine()
                .Append("Quantity = ").Append(Quantity).AppendLine()
                .Append("UnrealizedPnL = ").Append(UnrealizedPnL).AppendLine()
                .Append("MarketPrice = ").Append(MarketPrice).AppendLine()
                .Append("EntryPrice = ").Append(EntryPrice).AppendLine();

                return result.ToString();
            }
            catch (Exception ex)
            {
                logger.Error(ex);
            }
            return string.Empty;
        }
    }
}
