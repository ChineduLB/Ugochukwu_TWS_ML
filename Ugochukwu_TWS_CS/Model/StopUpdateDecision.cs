using DocumentFormat.OpenXml.Drawing.Charts;
using log4net;
using System.Text;

namespace Ugochukwu_TWS_CS.Model
{
    public class StopUpdateDecision
    {
        private static ILog logger = LogManager.GetLogger(typeof(Constants));

        public double NewStopPrice { get; set; }
        public double LockedProfitPercent { get; set; }
        public double NewTrailingStopPercent { get; set; } // NEW
        public bool IsUpdated { get; set; }
        public string Reason { get; set; } = "";


        public override string ToString()
        {
            try
            {
                StringBuilder result = new StringBuilder();
                result.Append("NewStopPrice = ").Append(NewStopPrice).AppendLine()
                .Append("LockedProfitPercent = ").Append(LockedProfitPercent).AppendLine()
                .Append("NewTrailingStopPercent = ").Append(NewTrailingStopPercent).AppendLine()
                .Append("IsUpdated = ").Append(IsUpdated).AppendLine()
                .Append("Reason = ").Append(Reason).AppendLine();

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
