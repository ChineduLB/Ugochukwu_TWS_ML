using log4net;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Infrastructure;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.Services
{
    /// <summary>
    /// Wires aggregator -> indicators -> _tradeAlert handler.
    /// Call OnIbkrRealTimeBar from your IBKR EWrapper.realtimeBar.
    /// </summary>
    public sealed class MinuteAlertOrchestrator
    {
        private readonly BarAggregator _aggregator;
        private readonly IndicatorEngine _engine;
        private readonly AlertPipeline _pipeline;
        private readonly ILog _logger = LogManager.GetLogger(typeof(MinuteAlertOrchestrator));

        public MinuteAlertOrchestrator(BarAggregator aggregator, IndicatorEngine engine, AlertPipeline pipeline)
        {
            _aggregator = aggregator;
            _engine = engine;
            _pipeline = pipeline;

            _aggregator.OnBarClosed += HandleBarClosed;
        }

        public void OnIbkrRealTimeBar(IbkrRealTimeBar bar) => _aggregator.OnRealTimeBar(bar);

        private void HandleBarClosed(AggregatedBar bar)
        {
            try
            {
                var alert = _engine.BuildAlert(bar);

                // alert.CorrelationId == very useful to trace a single alert through logs
                using (CorrelationScope.Begin(alert.CorrelationId))
                {
                    _pipeline.Handle(alert); // your hook
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to process bar {bar.Symbol} @ {bar.EndEt} \n {ex}");
            }
        }

        public void Flush() => _aggregator.Flush();
    }
}
