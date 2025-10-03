namespace Ugochukwu_TWS_CS.Model
{
    public class AdxData
    {
        public double ATR = 0.0;
        public double DiPlus = 0.0;
        public double DiMinus = 0.0;
        public double ADX = 0.0;

        public AdxData(double diPlus, double diMinus, double aDX, double atr)
        {
            DiPlus = diPlus;
            DiMinus = diMinus;
            ADX = aDX;
            ATR = atr;
        }
    }
}
