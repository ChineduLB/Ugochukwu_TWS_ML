using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.MarketDataHandler
{
    public class BbKeltnetHandler : IMarkertData
    {
        public string SaveMktData(TradeAlert tradeAlert)
        {
            // Save _ticker --> BB-Keltner details here
            //MarketData.UpdateBbKeltner(_tradeAlert);
            return tradeAlert.ToString();
        }
    }
}
