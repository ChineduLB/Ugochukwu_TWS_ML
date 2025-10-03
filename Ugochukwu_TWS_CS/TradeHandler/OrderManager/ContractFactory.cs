using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.VariantTypes;
using IBApi;
using System.Security.AccessControl;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    public static class ContractFactory
    {
        public static Contract CreatStockContract(string symbol)
        {
            return new Contract()
            {
                SecType = Model.Constants.STK,
                Symbol  = symbol,
                Currency = Model.Constants.USD,
                Exchange = Model.Constants.SMART
            };
        }
    }
}
