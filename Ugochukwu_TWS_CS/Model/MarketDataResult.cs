namespace Ugochukwu_TWS_CS.Model
{
    public class MarketDataResult
    {

        public bool HasData = false;
        public double Ema200 = 0.0;
        public double DiPlus = 0.0;
        public double DiMinus = 0.0;
        public double ADX = 0.0;
        public double FastEma = 0.0;
        public double MediumEma = 0.0;
        public double SlowEma = 0.0;


        public MarketDataResult()
        {
        }

        public MarketDataResult(bool hasData, double ema200)
        {
            HasData = hasData;
            Ema200 = ema200;

        }

        public MarketDataResult(double fastEma, double medEma, double slowEma, bool hasData  )
        {
            HasData = hasData;
            FastEma = fastEma;
            MediumEma = medEma;
            SlowEma = slowEma;

        }

        public MarketDataResult(bool hasData, double diplus, double diminus, double adx)
        {
            HasData = hasData;
            DiPlus = diplus;
            DiMinus = diminus;
            ADX = adx;

        }
    }

    
}
