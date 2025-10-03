using log4net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;

namespace Ugochukwu_TWS_CS.ibkr
{
    public sealed class IndicatorWarmupService : BackgroundService
    {
        private readonly IServiceProvider _sp;
        private static ILog logger = LogManager.GetLogger(typeof(IndicatorWarmupService));

        public IndicatorWarmupService(IServiceProvider sp)
        {
            _sp = sp;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                using var scope = _sp.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<TradingDbContext>();
                var engine = scope.ServiceProvider.GetRequiredService<IndicatorEngine>();
                var vwap = scope.ServiceProvider.GetRequiredService<AnchoredVwapCalculator>();
                var cfg = scope.ServiceProvider.GetRequiredService<IOptions<IndicatorConfig>>().Value;
                var clock = scope.ServiceProvider.GetRequiredService<EtClock>();

                // 1) Today’s anchor instant (ET)
                var todayEt = EtClock.TodayEt;
                var anchorEt = cfg.AnchoredVwap.Mode == VwapAnchorMode.Daily
                    ? clock.CreateEtDateTime(todayEt, TimeSpan.Zero)
                    : clock.CreateEtDateTime(
                        todayEt,
                        cfg.AnchoredVwap.IncludeExtendedHours ? TimeSpan.FromHours(4) : TimeSpan.FromHours(9.5));

                var nowEt = EtClock.NowEt;

                // 2) Your configured trading symbols
                var symbols = TradedSymbolConfig.AllTradedSymbols;

                logger.Info($"Indicator warmup starting for {symbols.Count} symbols. Anchor: {anchorEt}, Now: {nowEt}");

                foreach (var symbol in symbols)
                {
                    stoppingToken.ThrowIfCancellationRequested();

                    // 3) Load bars from DB in [anchor..now]
                    var rows = await db.HistoricalData
                        .Where(r => r.Symbol == symbol &&
                                    (r.BarTimeUtc ?? r.BarTime) >= anchorEt.UtcDateTime &&
                                    (r.BarTimeUtc ?? r.BarTime) <= nowEt.UtcDateTime)
                        .OrderBy(r => (r.BarTimeUtc ?? r.BarTime))
                        .Select(r => new
                        {
                            r.Symbol,
                            EndUtc = (DateTime?)(r.BarTimeUtc) ?? r.BarTime,
                            r.OpenPrice,
                            r.HighPrice,
                            r.LowPrice,
                            r.ClosePrice,
                            r.Volume
                        })
                        .ToListAsync(stoppingToken);

                    if (rows.Count == 0) continue;

                    // 4) Map to AggregatedBar in ET (DST-safe)
                    var barsAsc = rows.Select(x =>
                    {
                        var endEt = clock.FromUtc(x.EndUtc.ToUniversalTime());
                        return new AggregatedBar
                        {
                            Symbol = x.Symbol,
                            EndEt = endEt,
                            Open = x.OpenPrice,
                            High = x.HighPrice,
                            Low = x.LowPrice,
                            Close = x.ClosePrice,
                            Volume = x.Volume,
                            //TypicalPrice = (x.HighPrice + x.LowPrice + x.ClosePrice) / 3.0 <-- Set in Aggregator
                        };
                    }).OrderBy(b => b.EndEt).ToList();

                    // 5) Prime VWAP & warm indicators
                    vwap.PrimeFromHistory(symbol, barsAsc);
                    foreach (var b in barsAsc)
                        engine.WarmFromBar(b);

                    logger.Info($"Warmup OK for {symbol} with {barsAsc.Count} bars");
                }

                logger.Info($"Indicator warmup complete.");
            }
            catch (OperationCanceledException) { /* shutting down */ }
            catch (Exception ex)
            {
                logger.Error($"IndicatorWarmupService failed. {ex}");
            }
        }
    }
}
