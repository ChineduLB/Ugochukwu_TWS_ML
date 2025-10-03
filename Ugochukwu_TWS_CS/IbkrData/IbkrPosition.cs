namespace Ugochukwu_TWS_CS.IbkrData
{
    public class IbkrPosition
    {
        public int SerNum { get; set; }
        public DateTime DateTime { get; set; }
        public string Symbol { get; set; }
        public int Position { get; set; }
        public double MarketPrice { get; set; }
        public double MarketValue { get; set; }
        public double AverageCost { get; set; }
        public double UnrealizedPNL { get; set; }
        public double RealizedPNL { get; set; }
        public string AccountName { get; set; }


        public IbkrPosition(DateTime dateTime, string symbol,
            int position, double marketPrice, double marketValue,
            double averageCost, double unrealizedPNL, double realizedPNL, string accountName)
        {
            DateTime = dateTime;
            Symbol = symbol ?? throw new ArgumentNullException(nameof(symbol));
            Position = position;
            MarketPrice = marketPrice;
            MarketValue = marketValue;
            AverageCost = averageCost;
            UnrealizedPNL = unrealizedPNL;
            RealizedPNL = realizedPNL;
            AccountName = accountName ?? throw new ArgumentNullException(nameof(accountName));
        }
    }
}
