using System.Threading.Channels;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.BackTest
{

    public interface IHistoricalDataQueue
    {
        ValueTask EnqueueAsync(HistoricalData alert, CancellationToken cancellationToken = default);
        ValueTask<HistoricalData> DequeueAsync(CancellationToken cancellationToken = default);
    }

    public class HistoricalDataQueue: IHistoricalDataQueue
    {
        private readonly Channel<HistoricalData> _channel = Channel.CreateUnbounded<HistoricalData>();

        public ValueTask EnqueueAsync(HistoricalData alert, CancellationToken cancellationToken = default)
        => _channel.Writer.WriteAsync(alert, cancellationToken);

        public ValueTask<HistoricalData> DequeueAsync(CancellationToken cancellationToken = default)
            => _channel.Reader.ReadAsync(cancellationToken);
    }
}
