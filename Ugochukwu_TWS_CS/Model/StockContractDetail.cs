using IBApi;

namespace Ugochukwu_TWS_CS.Model
{
    public class StockContractDetail
    {
        public StockContractDetail()
        {
        }

        public StockContractDetail(int reqId, ContractDetails contractDetail)
        {
            ReqId = reqId;
            ConId = contractDetail.Contract.ConId;
            Currency = contractDetail.Contract.Currency;
            Exchange = contractDetail.Contract.Exchange;
            Symbol = contractDetail.Contract.Symbol;
            SecType = contractDetail.Contract.SecType;
            TradingClass = contractDetail.Contract.TradingClass;
            PrymaryExchange = contractDetail.Contract.PrimaryExch;
        }


        public StockContractDetail(int reqId, int Conid, string symbol, string currency, string exchange,
            string secType, string tradingClass, string prymaryExchange)
        {
            ReqId = reqId;
            ConId = Conid;
            Currency = currency;
            Exchange = exchange;
            Symbol = symbol;
            SecType = secType;
            TradingClass = tradingClass;
            PrymaryExchange = prymaryExchange;
        }

        public int ReqId { get; private set; }
        public int ConId { get; set; }
        public string Currency { get; set; }
        public string Exchange { get; set; }
        public string Symbol { get; set; }
        public string SecType { get; set; }
        public string TradingClass { get; set; }
        public string PrymaryExchange { get; set; }

    }
}
