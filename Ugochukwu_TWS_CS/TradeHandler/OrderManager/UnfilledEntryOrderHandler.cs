using DocumentFormat.OpenXml.Drawing.Charts;
using IBApi;
using log4net;
using Microsoft.Extensions.DependencyInjection;
using System.Text;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    /// <summary>
    /// Handles unfilled EntryOrder Order, Spread/volatility spike
    /// if price moved away, order been sitting for a while or session end
    /// </summary>
    public class UnfilledEntryOrderHandler
    {
        private static ILog logger = LogManager.GetLogger(typeof(UnfilledEntryOrderHandler));

        private IbkrService _ibkrService { get; set; }
        private L2UpdateCache _l2UpdateCache { get; set; }

        private readonly List<string> AllSymbols;
        private readonly IServiceProvider _serviceProvider;
        private readonly TimeSpan MaxOrderAge = TimeSpan.FromMinutes(5);
        private readonly double PriceDeviationThreshold = 0.5;
        private readonly double MaxAllowedSpread = 0.05;
        private readonly double HighATRThreshold = 0.03;
        private readonly double RVOLSpikeThreshold = 3.0;
        private readonly UnfilledOrderConfig _config;

        private readonly TimeSpan StockSessionEndTime = new TimeSpan(16, 0, 0); // 4:00 PM ET
        private readonly TimeZoneInfo EasternTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

        private bool SessionCleanupDone = false;
        public UnfilledEntryOrderHandler(IbkrService ibkrService, L2UpdateCache l2UpdateCache)
        {
            AllSymbols = TradedSymbolConfig.AllTradedSymbols;
            _config = new UnfilledOrderConfig();
            _ibkrService = ibkrService;
            _l2UpdateCache = l2UpdateCache;
        }

        public void HandleUnfilledEntryOrders(string symbol, TradeAlert tradeAlert)
        {
            var currentTimeUtc = TimeHelper.EstNow;
            if (IsStockSessionEndingSoon(currentTimeUtc) && !SessionCleanupDone)
            {
                // TODO ... unrem this
                //EndOfSessionCleanup();
                //SessionCleanupDone = true;
                //return;
            }

            logger.Info($" start Handle Unfilled Entry Orders for: {symbol} ");

            Position position = _ibkrService.GetPosition(symbol);
            var openOrders = _ibkrService.GetOpenOrdersBySymbol(symbol);
            var orders = openOrders.Values.ToList();
            var ordersToCancel = new List<OrderDetail>();

            // If Position exists return
            if (position != null && position?.Quantity != 0)
                return;

            logger.Info($" Open Unfilled Entry Orders for: {symbol} == {openOrders.Count}");

            // Multiple EntryOrder Orders - Bug in code
            if (openOrders.Count > 2)
            {
                logger.Error($"Multiple unfilled entry orders exist for {symbol}, Cancelling all");
                foreach (var order in openOrders)
                    _ibkrService.CancelOrder(order.Value.OrderId, order.Value.Ticker);
            }
            else if (openOrders.Count == 2)
            {

                var parentOrder = orders.FirstOrDefault(o => o.OrderType == "STP LMT" && o.ParentId == 0);
                var lmtEntryOrder = orders.FirstOrDefault(o => o.OrderType == "LMT" && o.ParentId == 0);
                parentOrder = parentOrder != null ? parentOrder : lmtEntryOrder;
                var childTrailOrder = orders.FirstOrDefault(o => o.OrderType.Contains("TRAIL") && o.ParentId == parentOrder?.OrderId);


                // Update Action
                tradeAlert.Bias = parentOrder.Action;
                bool IsLongOrder = parentOrder.Action == Model.Constants.BUY && childTrailOrder.Action == Model.Constants.SELL;
                bool IsShortOrder = parentOrder.Action == Model.Constants.SELL && childTrailOrder.Action == Model.Constants.BUY;

                if (IsLongOrder || IsShortOrder)
                {
                    HandleUnfilledOrders(parentOrder, childTrailOrder, tradeAlert, _ibkrService);
                }
                else
                {
                    // If we get here...there is a mismatch btw the entry order action and the trail order action
                    logger.Error($"EntryOrder/Trail Order Action Mismatch: EntryOrderAction: {parentOrder.Action}, TrailOrderAction: {childTrailOrder.Action}");
                }
            }
        }

        private bool IsStockSessionEndingSoon(DateTime utcNow)
        {
            DateTime easternNow = TimeZoneInfo.ConvertTimeFromUtc(utcNow, EasternTimeZone);
            return easternNow.TimeOfDay >= StockSessionEndTime;
        }

        public void EndOfSessionCleanup()
        {
            logger.Info("[EndOfSessionCleanup] Session ending — cancelling all unfilled entry orders for stocks...");

            using (var scope = _serviceProvider.CreateScope())
            {
                _ibkrService = scope.ServiceProvider.GetRequiredService<IbkrService>();
                foreach (var symbol in AllSymbols)
                {
                    var openOrders = _ibkrService.GetOpenOrdersBySymbol(symbol);
                    var position = _ibkrService.GetPosition(symbol);

                    // Only clean if no position and possible entry bracket exists
                    if (position == null || position.Quantity == 0)
                        continue;
                    var orders = openOrders.Values.ToList();
                    var parentOrder = orders.FirstOrDefault(o => o.OrderType == "STP LMT" && o.ParentId == 0);
                    var childTrailOrder = orders.FirstOrDefault(o => o.OrderType.Contains("TRAIL") && o.ParentId == parentOrder?.OrderId);
                    var lmtEntryOrder = orders.FirstOrDefault(o => o.OrderType == "LMT" && o.ParentId == 0);

                    if (parentOrder != null)
                    {
                        _ibkrService.CancelOrder(parentOrder.OrderId, parentOrder.Ticker);
                    }
                    if (childTrailOrder != null)
                    {
                        _ibkrService.CancelOrder(childTrailOrder.OrderId, childTrailOrder.Ticker);
                    }
                    if (lmtEntryOrder != null)
                    {
                        _ibkrService.CancelOrder(lmtEntryOrder.OrderId, lmtEntryOrder.Ticker);
                    }

                }
            }
            logger.Info("[EndOfSessionCleanup] End of session cleanup complete.");
        }

        private async void HandleUnfilledOrders(OrderDetail parentorder, OrderDetail trailStopOrder, TradeAlert alert, IbkrService ibkrService)
        {
            logger.Info($"Start Handle Unfilled Orders When No Positions Exist For: {alert.Ticker}");

            //var validBars = bars.Where(b => b != null).ToList();
            var bars = ibkrService.GetRecentBars(alert.Symbol);

            if (bars == null || bars.Count < 5)
            {
                logger.Warn($"[HandleUnfilledOrders] Missing recent bars for {alert.Symbol}");
                return;
            }

            var now = TimeHelper.EstNow;
            var symbol = parentorder.Ticker;
            var action = parentorder.Action == Model.Constants.BUY ? "Long" : "Short";

            string? allreasons = String.Empty;
            bool spreadWidened = HasSpreadWidened(parentorder, alert, out var hreason);
            allreasons += $"\n{hreason}";

            bool isvol = IsVolatilitySpiking(bars, out var ireason);
            allreasons += $"\n{ireason}";

            bool isSig = IsSignalInvalidated(bars, parentorder, out var isreason);
            allreasons += $"\n{isreason}";

            bool isEnd = IsStockSessionEnding(symbol, now, out var sreason);
            allreasons += $"\n{sreason}";

            bool hasExceededMaxWaitTime = HasExceededMaxWaitTime(parentorder, now, out var reason);
            allreasons += $"\n{reason}";

            bool isCanceled = false;

            if (hasExceededMaxWaitTime)
            {
                logger.Info($"Remove Unfilled {action} Entry Order for {symbol}: Reason: {reason}, ChildOrderID: {trailStopOrder.OrderId}, " +
                    $"ParentOrderId: {parentorder.OrderId}, AllReasons: {allreasons}");

                ibkrService.CancelOrder(trailStopOrder.OrderId, trailStopOrder.Ticker);
                ibkrService.CancelOrder(parentorder.OrderId, parentorder.Ticker);
                isCanceled = true;
                await LogCancelledOrders(parentorder, trailStopOrder, alert, allreasons, isCanceled);
            }
            else if (spreadWidened || isvol || isSig || isEnd)
            {
                allreasons += $"\n Just Logging this to see orders that could be cancelled by spreadWidened: {spreadWidened}, " +
                    $"IsVolatilitySpiking: {isvol}, IsSignalInvalidated: {isSig}, IsStockSessionEnding: {isEnd}, ";
                isCanceled = false;
                await LogCancelledOrders(parentorder, trailStopOrder, alert, allreasons, isCanceled);
            }
            else
                logger.Info($"Criteria Still Valid for: {parentorder.Ticker} ");
        }



        private bool HasExceededMaxWaitTime(OrderDetail order, DateTime now, out string reason)
        {
            var submitTimeDiff = Math.Abs(order.SubmitTime.Subtract(TimeHelper.EstNow).TotalSeconds);
            if (submitTimeDiff > _config.MaxWaitTimeSeconds)
            {
                reason = $"HasExceededMaxWaitTime: True, Exceeded max wait time, SubmitTime: {order.SubmitTime}, CancelTime: {now}, " +
                    $"submitTimeDiff: {submitTimeDiff}, MaxWaitTimeSeconds: {_config.MaxWaitTimeSeconds}";
                return true;
            }

            reason = $"HasExceededMaxWaitTime: False, submitTimeDiff: {submitTimeDiff}, MaxWaitTimeSeconds: {_config.MaxWaitTimeSeconds}";
            return false;
        }

        private bool HasPriceDeviatedTooFar(OrderDetail order, double marketPrice, out string reason)
        {
            double deviation = order.Action == Model.Constants.BUY
                ? (marketPrice - order.LmtPrice) / order.LmtPrice
                : (order.LmtPrice - marketPrice) / order.LmtPrice;

            if (deviation < 0 || Math.Abs(deviation) > _config.MaxPriceDeviationPercent)
            {
                reason = $"HasPriceDeviatedTooFar: True, Price moved unfavorably ({deviation:P}), marketPrice: {marketPrice} order.LmtPrice: {order.LmtPrice}";
                return true;
            }

            reason = $"HasPriceDeviatedTooFar: False, deviation: {deviation:P}, marketPrice: {marketPrice} order.LmtPrice: {order.LmtPrice}";
            return false;
        }

        private bool HasSpreadWidened(OrderDetail order, TradeAlert alert, out string reason)
        {
            var spreadFrac = _l2UpdateCache.GetTopOfBookSpreadFraction(order.Ticker);
            if (spreadFrac is not double live)
            {
                reason = $"can't measure on missing spreadFrac";
                return false; // can't measure; don't cancel on missing data
            }

            var isExtendedHours = MarketClock.IsOutSideTradingHours();
            var cap = SpreadPolicy.GetMaxAllowedSpreadFraction(order.Ticker, alert.Close, alert.ATR, isExtendedHours);
            if (spreadFrac.HasValue && (spreadFrac >= cap * 1.5 || (spreadFrac > cap)))
            {
                reason = $"HasSpreadWidened: True, Spread too wide ({spreadFrac:P}), MaxSpreadPercent: {cap}";
                return true;
            }

            reason = $"HasSpreadWidened: False, Spread ({spreadFrac:P}), MaxSpreadPercent: {cap}";
            return false;
        }

        private bool IsVolatilitySpiking(List<RealTimeBar> bars, out string reason)
        {
            var validBars = bars.Where(b => b != null).ToList();

            if (!validBars.Any())
            {
                reason = "IsVolatilitySpiking: False, no valid bars to calculate ATR.";
                return false;
            }

            var atr = validBars.Average(b => b.High - b.Low);

            if (atr > _config.MaxAtrThreshold)
            {
                reason = $"IsVolatilitySpiking: True, Volatility spike detected (ATR: {atr:F4}, MaxAtrThreshold: {_config.MaxAtrThreshold})";
                return true;
            }

            reason = $"IsVolatilitySpiking: False, ATR: {atr:F4}, MaxAtrThreshold: {_config.MaxAtrThreshold}";
            return false;
        }

        private bool IsSignalInvalidated(List<RealTimeBar> bars, OrderDetail order, out string reason)
        {
            var validBars = bars.Where(b => b != null).ToList();
            var last = validBars.Last();

            if (order.Action == Model.Constants.BUY) // IsLong
            {
                if (last.RSI < 45 || last.Close < last.LowerVwapBand)
                {
                    reason = "IsSignalInvalidated: True, Long signal invalidated (RSI dropped or below LowerVWAP), " +
                        $"last.RSI: {last.RSI}, last.Close: {last.Close}, last.LowerVwapBand: {last.LowerVwapBand}";
                    return true;
                }
                reason = $"IsSignalInvalidated: False, last.RSI: {last.RSI}, last.Close: {last.Close}, last.LowerVwapBand: {last.LowerVwapBand}";
            }
            else // short
            {
                if (last.RSI > 55 || last.Close > last.UpperVwapBand)
                {
                    reason = "IsSignalInvalidated: True, Short signal invalidated (RSI climbed or above UpperVWAP), " +
                        $"last.RSI: {last.RSI}, last.Close: {last.Close}, last.UpperVwapBand: {last.UpperVwapBand}";
                    return true;
                }
                reason = $"IsSignalInvalidated: False, last.RSI: {last.RSI}, last.Close: {last.Close}, last.UpperVwapBand: {last.UpperVwapBand}";
            }
            return false;
        }

        private bool IsStockSessionEnding(string symbol, DateTime now, out string reason)
        {
            if (!symbol.EndsWith("USD")) // crude check for stock vs crypto
            {
                var sessionEnd = new TimeSpan(15, 57, 0);
                if (now.TimeOfDay > sessionEnd)
                {
                    reason = "IsStockSessionEnding: True, Approaching stock session end";
                    return true;
                }
            }
            reason = "IsStockSessionEnding: False";
            return false;
        }

        private async Task LogCancelledOrders(OrderDetail parent, OrderDetail child, TradeAlert alert, string reasons, bool isCanceled)
        {
            try
            {
                if (!DateTime.TryParse(alert.Time, out var alertTime) && !DateTime.TryParse(alert.Timenow, out alertTime))
                    alertTime = TimeHelper.EstNow;

                var sbfinstr = new StringBuilder();
                sbfinstr.AppendLine($"Order Details. IsCanceled = {isCanceled} for {alert.Ticker} @ {alertTime},  ")
                    .AppendLine($"parent Details: \n{parent}")
                    .AppendLine($"Child Order Details: \n{child}")
                    .AppendLine($"Message: \n {reasons}")
                    .AppendLine();

                // Log to a file based on today's date
                string fileDir = $"C:\\logs\\cancelledorders\\";
                string datePart = TimeHelper.EstNow.ToString("yyyy-MM-dd");
                string fileName = $"CancelledOrders_{datePart}.txt";

                string filePath = System.IO.Path.Combine(fileDir, fileName);

                Directory.CreateDirectory(fileDir); // Ensure logs folder exists
                await File.AppendAllTextAsync(filePath, sbfinstr.ToString());
                logger.Info($"✅ Appended eval results to: {filePath}");
            }
            catch (Exception exc)
            {
                logger.Error(exc);
            }
        }
    }

    public class UnfilledOrderConfig
    {
        public double MaxWaitTimeSeconds { get; set; } = 120;
        public double MaxPriceDeviationPercent { get; set; } = 0.003; // 0.3%
        public double MaxSpreadPercent { get; set; } = 0.005; // 0.5%
        public double MaxAtrThreshold { get; set; } = 0.08;
    }
}
