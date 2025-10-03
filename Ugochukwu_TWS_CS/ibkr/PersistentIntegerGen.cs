using IBApi;

namespace Ugochukwu_TWS_CS.ibkr
{
    public class PersistentIntegerGen
    {
        private readonly string _filePath;
        private int _current;

        public PersistentIntegerGen(string datatype)
        {
            if (datatype == Model.Constants.ReqMarketData)
                _filePath = Model.Constants.MktDataIdGenPath;
            else if (datatype == Model.Constants.ReqMarketDepth)
                _filePath = Model.Constants.MktDepthIdGenPath;
            else if (datatype == Model.Constants.ReqRealTimeBars)
                _filePath = Model.Constants.RealTimeBarsIdGenPath;
            else if (datatype == Model.Constants.BidAskMktData)
                _filePath = Model.Constants.BidAskMktDataIdGenPath;
            else if (datatype == Model.Constants.OneTimeHistoricalDataBars)
                _filePath = Model.Constants.OneTimeHistoricalDataBarsIdGenPath;
            else
                throw new Exception($"Unknown Market Data Type: {datatype}");

            _current = Load();
        }

        public int GetNext()
        {
            int next = Interlocked.Increment(ref _current);
            Save(next);
            return next;
        }

        private int Load()
        {
            if (!File.Exists(_filePath))
                return 0;

            string content = File.ReadAllText(_filePath);
            return int.TryParse(content, out int result) ? result : 0;
        }

        private void Save(int value)
        {
            File.WriteAllText(_filePath, value.ToString());
        }
    }
}
