using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.MarketDataHandler
{
    public class AdxHandler : IMarkertData
    {
        public string SaveMktData(TradeAlert tradeAlert)
        {
            // Save ATR
            //MarketData.UpdateADX(_tradeAlert);
            return tradeAlert.ToString();
        }
    }
}
