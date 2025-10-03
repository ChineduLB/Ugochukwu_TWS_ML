using System.Collections.Concurrent;
using System.Threading.Channels;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.BackTest
{
    public class TickFieldData
    {
        public double? Price { get; set; }
        public double? Size { get; set; }
        public DateTime LastUpdatedUtc { get; set; }

        public bool IsComplete => Price.HasValue && Size.HasValue;

        
    }

    public interface ITickPriceQueue
    {
        ValueTask EnqueueAsync(TickPriceRecord tick, CancellationToken cancellationToken = default);
        ValueTask<TickPriceRecord> DequeueAsync(CancellationToken cancellationToken = default);
        bool TryDequeue(out TickPriceRecord tick);
    }


    public class TickPriceQueue : ITickPriceQueue
    {
        
        private readonly Channel<TickPriceRecord> _channel = Channel.CreateUnbounded<TickPriceRecord>();

        public ValueTask EnqueueAsync(TickPriceRecord tick, CancellationToken cancellationToken = default) =>
            _channel.Writer.WriteAsync(tick, cancellationToken);

        public ValueTask<TickPriceRecord> DequeueAsync(CancellationToken cancellationToken = default) =>
            _channel.Reader.ReadAsync(cancellationToken);

        public bool TryDequeue(out TickPriceRecord tick) =>
            _channel.Reader.TryRead(out tick);
    }


}
