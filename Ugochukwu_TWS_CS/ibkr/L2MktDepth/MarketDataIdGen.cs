using IBApi;
using log4net;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr.L2MktDepth
{
    public class MarketDataIdGen
    {
        private static ILog logger = LogManager.GetLogger(typeof(MarketDataIdGen));



        public Dictionary<string, int> L2SymbolToTickerId = new();
        public Dictionary<string, Contract> L2SymbolContracts = new();
        public MarketDataIdGen()
        {
            var mktDepthNextIdGen = new PersistentIntegerGen(Model.Constants.ReqMarketDepth);

            foreach (var symbol in TradedSymbolConfig.AllTradedSymbols)
            {
                L2SymbolContracts[symbol] = CreateL2MktDeptDataContract(symbol);
                int reqId = mktDepthNextIdGen.GetNext();
                L2SymbolToTickerId[symbol] = reqId;
                logger.Info($"Created L2 Dept ReqId: {reqId} for {symbol} ");
            }
        }

        private Contract CreateL2MktDeptDataContract(string symbol)
        {
            return new Contract
            {
                Symbol = symbol,
                SecType = "STK",
                Exchange = "ISLAND",
                Currency = "USD"
            };
        }

        public Dictionary<int, string> GetTickerMap() =>
        L2SymbolToTickerId.ToDictionary(kvp => kvp.Value, kvp => kvp.Key);
    }
}
