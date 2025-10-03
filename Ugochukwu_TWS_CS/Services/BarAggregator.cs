using log4net;
using Microsoft.Extensions.Options;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.Services
{
    /// <summary>
    /// Aggregates IBKR 5s bars into ET-aligned bars of BarSizeMinutes.
    /// Buckets are aligned in ET (America/New_York).
    /// </summary>
    public sealed class BarAggregator
    {
        private readonly EtClock _clock;
        private readonly TimeSpan _barSize;
        private static ILog _logger = LogManager.GetLogger(typeof(BarAggregator));

        private sealed class Bucket
        {
            public DateTimeOffset StartEt;
            public bool HasAny;
            public double Open, High, Low, Close, Volume;
        }

        private readonly Dictionary<string, Bucket> _buckets = new();

        public event Action<AggregatedBar>? OnBarClosed;

        public BarAggregator(EtClock clock, IOptions<IndicatorConfig> cfg)
        {
            _clock = clock;
            _barSize = TimeSpan.FromMinutes(Math.Max(1, cfg.Value.BarSizeMinutes));
        }

        public void OnRealTimeBar(IbkrRealTimeBar bar)
        {
            var etEnd = _clock.FromEpochSecondsToEt(bar.EpochSeconds);
            var bucketStart = _clock.AlignToBarStart(etEnd, _barSize);

            if (!_buckets.TryGetValue(bar.Symbol, out var bucket))
            {
                bucket = new Bucket { StartEt = bucketStart };
                _buckets[bar.Symbol] = bucket;
            }

            // New bucket? Close previous
            if (bucket.HasAny && bucket.StartEt != bucketStart)
            {
                CloseBucket(bar.Symbol, bucket);
                bucket = new Bucket { StartEt = bucketStart };
                _buckets[bar.Symbol] = bucket;
            }

            // Update bucket with this 5s bar
            if (!bucket.HasAny)
            {
                bucket.HasAny = true;
                bucket.Open = bar.Open;
                bucket.High = bar.High;
                bucket.Low = bar.Low;
                bucket.Close = bar.Close;
                bucket.Volume = bar.Volume;
            }
            else
            {
                bucket.Close = bar.Close;
                if (bar.High > bucket.High) bucket.High = bar.High;
                if (bar.Low < bucket.Low) bucket.Low = bar.Low;
                bucket.Volume += bar.Volume;
            }
        }

        public void Flush()
        {
            foreach (var (symbol, bucket) in _buckets.ToArray())
            {
                if (bucket.HasAny)
                {
                    CloseBucket(symbol, bucket);
                    bucket.HasAny = false;
                }
            }
        }

        private void CloseBucket(string symbol, Bucket b)
        {
            var closed = new AggregatedBar
            {
                Symbol = symbol,
                StartEt = b.StartEt,
                EndEt = b.StartEt + _barSize,
                Open = b.Open,
                High = b.High,
                Low = b.Low,
                Close = b.Close,
                Volume = b.Volume
            };

            try { OnBarClosed?.Invoke(closed); }
            catch (Exception ex) { _logger.Error($"OnBarClosed handler failure \n{ex}"); }
        }
    }
}
