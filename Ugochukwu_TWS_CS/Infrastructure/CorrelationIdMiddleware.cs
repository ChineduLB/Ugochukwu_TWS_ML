using System;
using log4net;

namespace Ugochukwu_TWS_CS.Infrastructure
{
    /// <summary>
    /// Pushes CorrelationId into log4net.LogicalThreadContext for the lifetime of the scope.
    /// </summary>
    public sealed class CorrelationScope : IDisposable
    {
        private readonly string _key;

        private CorrelationScope(string key, string value)
        {
            _key = key;
            log4net.LogicalThreadContext.Properties[_key] = value;
        }

        public static CorrelationScope Begin(string correlationId)
            => new CorrelationScope("CorrelationId", correlationId);

        public void Dispose()
        {
            // prevent leaks across reused thread-pool threads
            log4net.LogicalThreadContext.Properties.Remove(_key);
        }
    }
}
