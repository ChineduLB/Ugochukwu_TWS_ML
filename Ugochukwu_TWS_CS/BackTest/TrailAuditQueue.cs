using System.Threading.Channels;
using Ugochukwu_TWS_CS.Model;


namespace Ugochukwu_TWS_CS.BackTest
{

    // Services/TrailAuditQueue.cs
    public interface ITrailAuditQueue
    {
        bool TryEnqueue(TrailOrderAdjustment item);                 // non-blocking
        ValueTask EnqueueAsync(TrailOrderAdjustment item, CancellationToken ct = default); // optional
        ChannelReader<TrailOrderAdjustment> Reader { get; }
    }

    public sealed class TrailAuditQueue : ITrailAuditQueue
    {
        private readonly Channel<TrailOrderAdjustment> _channel;

        public TrailAuditQueue(int capacity = 10000)
        {
            var opts = new BoundedChannelOptions(capacity)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.DropOldest // keep most recent
            };
            _channel = Channel.CreateBounded<TrailOrderAdjustment>(opts);
        }

        public bool TryEnqueue(TrailOrderAdjustment item) => _channel.Writer.TryWrite(item);
        public ValueTask EnqueueAsync(TrailOrderAdjustment item, CancellationToken ct = default)
            => _channel.Writer.WriteAsync(item, ct);
        public ChannelReader<TrailOrderAdjustment> Reader => _channel.Reader;
    }

}
