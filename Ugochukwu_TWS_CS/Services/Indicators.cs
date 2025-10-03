namespace Ugochukwu_TWS_CS.Services
{
    internal sealed class Ema
    {
        private readonly double _k;
        private bool _seeded;
        private double _ema;

        public Ema(int period)
        {
            period = Math.Max(1, period);
            _k = 2.0 / (period + 1.0);
        }

        public double Update(double value)
        {
            if (!_seeded) { _ema = value; _seeded = true; return _ema; }
            _ema = value * _k + _ema * (1.0 - _k);
            return _ema;
        }

        public bool IsReady => _seeded;
        public double Value => _ema;
    }

    internal sealed class WilderRsi
    {
        private readonly int _period;
        private double _avgGain, _avgLoss;
        private double? _prevClose;
        private int _count;
        private bool _seeded;

        public WilderRsi(int period) => _period = Math.Max(1, period);

        public double? Update(double close)
        {
            if (_prevClose is null) { _prevClose = close; return null; }

            var change = close - _prevClose.Value;
            var gain = Math.Max(0, change);
            var loss = Math.Max(0, -change);

            if (!_seeded)
            {
                _avgGain = (_avgGain * Math.Min(_period - 1, _count) + gain) / Math.Min(_period, _count + 1);
                _avgLoss = (_avgLoss * Math.Min(_period - 1, _count) + loss) / Math.Min(_period, _count + 1);
                _count++;
                if (_count >= _period) _seeded = true;
            }
            else
            {
                _avgGain = (_avgGain * (_period - 1) + gain) / _period;
                _avgLoss = (_avgLoss * (_period - 1) + loss) / _period;
            }

            _prevClose = close;

            if (!_seeded) return null;
            if (_avgLoss == 0) return 100.0;

            var rs = _avgGain / _avgLoss;
            return 100.0 - (100.0 / (1.0 + rs));
        }
    }

    internal sealed class Atr
    {
        private readonly int _period;
        private double? _prevClose;
        private double _atr;
        private int _count;
        private bool _seeded;

        public Atr(int period) => _period = Math.Max(1, period);

        public double? Update(double high, double low, double close)
        {
            double tr;
            if (_prevClose is null) tr = high - low;
            else
            {
                var pc = _prevClose.Value;
                tr = Math.Max(high - low, Math.Max(Math.Abs(high - pc), Math.Abs(low - pc)));
            }

            if (!_seeded)
            {
                _atr = (_atr * Math.Min(_period - 1, _count) + tr) / Math.Min(_period, _count + 1);
                _count++;
                if (_count >= _period) _seeded = true;
            }
            else
            {
                _atr = ((_atr * (_period - 1)) + tr) / _period;
            }

            _prevClose = close;
            return _seeded ? _atr : (double?)null;
        }

        public double? Value => _seeded ? _atr : (double?)null;
    }

    internal sealed class RollingWindow
    {
        private readonly int _capacity;
        private readonly Queue<double> _q = new();

        public RollingWindow(int capacity) => _capacity = Math.Max(1, capacity);

        public void Add(double v)
        {
            _q.Enqueue(v);
            while (_q.Count > _capacity) _q.Dequeue();
        }

        public int Count => _q.Count;
        public double SMA => _q.Count == 0 ? 0 : _q.Average();

        public double StdDev
        {
            get
            {
                if (_q.Count == 0) return 0;
                var mean = _q.Average();
                var varc = _q.Sum(x => (x - mean) * (x - mean)) / _q.Count;
                return Math.Sqrt(varc);
            }
        }
    }

    internal sealed class SessionVwap // generic cumulator (we drive resets externally)
    {
        private double _cumPV, _cumVol;
        public void Reset() { _cumPV = 0; _cumVol = 0; }
        public void Update(double price, double volume) { _cumPV += price * Math.Max(0, volume); _cumVol += Math.Max(0, volume); }
        public double? Value => _cumVol > 0 ? _cumPV / _cumVol : (double?)null;
    }

}
