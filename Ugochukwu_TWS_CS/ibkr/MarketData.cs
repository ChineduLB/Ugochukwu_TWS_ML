using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.Math;
using DocumentFormat.OpenXml.Spreadsheet;
using IBApi;
using log4net;
using OfficeOpenXml.Packaging.Ionic.Zlib;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Ugochukwu_TWS_CS.BackTest;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using Ugochukwu_TWS_CS.TradeHandler;
using Ugochukwu_TWS_CS.TradeHandler.OrderManager;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.ibkr
{
    public partial class IbkrService
    {
        public ConcurrentDictionary<string, SlidingPriceBuffer> PriceSlider = new ConcurrentDictionary<string, SlidingPriceBuffer>();
        public ConcurrentDictionary<string, DateTime> RunningAssets = new ConcurrentDictionary<string, DateTime>();

        // Uncomment to write L2 Market Order details to local file
        public MktDeptDataWriter excelWriter = new MktDeptDataWriter();
        public void UpdateRunningAssets(TradeAlert tradeAlert)
        {

            if (!RunningAssets.TryAdd(tradeAlert.Ticker, TimeHelper.EstNow))
            {
                try
                {
                    int ctr = 1;
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine();
                    RunningAssets[tradeAlert.Ticker] = TimeHelper.EstNow;
                    logger.Info($"========= START RUNNING ASSETS ==========\n  ");
                    foreach (var kvp in RunningAssets.Keys)
                    {
                        sb.AppendLine($"{ctr} - {kvp}");
                        ctr++;
                    }
                    logger.Info(sb.ToString());
                    logger.Info($"\n========= Complete RUNNING ASSETS ==========");
                }
                catch (Exception ex)
                {
                    logger.Error(ex);
                }
            }
        }


        public List<RealTimeBar> GetRecentBars(string symbol)
        {
            return _vwapTrackerSvc.GetRecentBars(symbol);
        }

        internal bool RealTimeBarsExistFor(TradeAlert tradeAlert)
        {
            List<RealTimeBar> recentBars = _vwapTrackerSvc.GetRecentBars(tradeAlert.Ticker);
            logger.Info($"RealTime Bars Count for: {tradeAlert.Ticker} == {recentBars.Count}");
            return recentBars.Count >= 5;
        }

        /// <summary>
        /// Update 5 Previous Bar Elements for Current Symbol
        /// </summary>
        /// <param name="tradeAlert"></param>
        public void UpdatePreviousHLOCV(TradeAlert tradeAlert)
        {
            List<RealTimeBar> recentBars = _vwapTrackerSvc.GetRecentBars(tradeAlert.Ticker);

            if (recentBars.Count < 5)
            {
                logger.Warn($"RecentBars Not yet available for {tradeAlert.Ticker}, Current Count = {recentBars.Count}");
            }
            // Safely assign available bars starting from the newest
            if (recentBars.Count > 0) tradeAlert.Bar0 = recentBars[^1];
            if (recentBars.Count > 1) tradeAlert.Bar1 = recentBars[^2];
            if (recentBars.Count > 2) tradeAlert.Bar2 = recentBars[^3];
            if (recentBars.Count > 3) tradeAlert.Bar3 = recentBars[^4];
            if (recentBars.Count > 4) tradeAlert.Bar4 = recentBars[^5];
            if (recentBars.Count > 5) tradeAlert.Bar5 = recentBars[^6];
            if (recentBars.Count > 6) tradeAlert.Bar6 = recentBars[^7];
            if (recentBars.Count > 7) tradeAlert.Bar7 = recentBars[^8];
            if (recentBars.Count > 8) tradeAlert.Bar8 = recentBars[^9];
            if (recentBars.Count > 9) tradeAlert.Bar9 = recentBars[^10];
        }

        /// <summary>
        /// Populate Order Book Details and add to realtime bars
        /// </summary>
        public void AddTradingViewBar(TradeAlert tradeAlert)
        {
            bool isExtendedHours = MarketClock.IsOutSideTradingHours();

            _vwapTrackerSvc.AddTradingViewBar(tradeAlert);

            // Update Bars
            UpdatePreviousHLOCV(tradeAlert);
        }

        public BestBidOffer? GetBestBidOffer(string symbol)
        {
            return _l2DataSvc.GetBestBidOffer(symbol);
        }


        /// <summary>
        /// Adaptive ATR-anchored way to size Take-Profit (TP) for scalping
        /// It’s fast (no back-and-forth scans), per-symbol tunable (via your existing
        /// designed for 1-minute scalp dynamics.
        /// </summary>
        public TakeProfitSnapshot ComputeTakeProfitTargets(string symbol, PositionType positionType)
        {
            // --- Gather current context ---
            var bars = _vwapTrackerSvc.GetRecentBars(symbol);
            if (bars is null || bars.Count == 0 || bars.Count < 5)
                return new TakeProfitSnapshot { Reason = $"No bars for {symbol}" };

            var lastBar = bars[^1];
            var alert = RealTimeBar.TradeAlertFromAlertBar(lastBar);

            var isExtended = MarketClock.IsOutSideTradingHours();
            bool isLong = positionType == PositionType.Long;

            // Current market price
            double lastPrice = GetLastTradePriceOrDefault(alert.Symbol);

            // Optional L2 context (helps TP sizing narrative)
            var (obiEval, obiDetail) = _l2DataSvc.GetObiImbalanceDetails(positionType, alert, isExtended);
            double? spreadFrac = _l2DataSvc.GetTopOfBookSpreadFraction(alert.Symbol); // fraction (0.003 = 0.3%)

            // Trend (ticks → analyzer → TrendResult has Strength/Monotonicity baked in)
            var trend = _exitTrendAnalyzer.GetTrend(symbol, alert.RVOL, alert.ATR, lastPrice);

            // --- Delegate to TP service (now trend-aware) ---
            var (t1Pct, t2Pct, reason) = _takeProfitService.ComputeTakeProfitTargets(
                symbol: alert.Symbol,
                positionType: positionType,
                lastPrice: lastPrice,
                alert: alert,
                trend: trend,                        // NEW: pass the TrendResult
                topOfBookSpreadFrac: spreadFrac,
                obiImbalance: obiDetail?.Imbalance,
                obiBaseThreshold: obiDetail?.BaseObiThreshold,
                isExtendedHours: isExtended
            );

            // --- Prices from returned percentages ---
            double tp1Price = lastPrice * (1 + (isLong ? +t1Pct : -t1Pct) / 100.0);
            double tp2Price = lastPrice * (1 + (isLong ? +t2Pct : -t2Pct) / 100.0);

            logger.Info(reason);

            return new TakeProfitSnapshot
            {
                TakePct1 = Math.Round(t1Pct, 3),
                TakePct2 = Math.Round(t2Pct, 3),
                TakePrice1 = tp1Price,
                TakePrice2 = tp2Price,
                Reason = reason
            };
        }

        public void UpdatePositionPnl(string symbol, double price)
        {
            var position = GetPosition(symbol);

            if (position == null || position.RecentBars.Count < 5)
                return;

            // Guard for junk inputs
            if (price <= 0 || position.EntryPrice <= 0 || position.Quantity == 0)
                return;

            var openOrders = GetOpenOrdersBySymbol(symbol);
            var lastestBar = position.RecentBars[^1];
            SymbolConfig profile = Model.TradedSymbolConfig.GetSymbolProfile(symbol);

            // Trend snapshot (shared by both branches)
            var trend = _exitTrendAnalyzer.GetTrend(symbol, lastestBar.RVOL, lastestBar.ATR, price);

            // TMP Minimum TP value
            double minTpValue = 15.00;

            logger.Info($"Start Update PNL for {position.Symbol}, PNL: {position.UnrealizedPnL}, IsProfitable: {position.IsProfitable}, " +
                $"EntryPrice: {position.EntryPrice}, MarketPrice: {price}, Quantity: {position.Quantity}, IsTrending: {position.IsTrending}, " +
                $"TakeProfitPctg: {position.TakeProfitPctg}, TakeProfitPrice: {position.TakeProfitPrice}, PositionType: {position.PositionType}, " +
                $"ProfitableViaTakeProfitPrice: {price >= position.TakeProfitPrice}, MinTpPrice: {minTpValue}");



            if (position.IsShort)
            {
                position.UnrealizedPnL = (position.EntryPrice - price) * Math.Abs((double)position.Quantity);
                position.TakeProfitPctg = profile.MaxRecTakeProfitPctg;
                position.TakeProfitPrice = position.EntryPrice * (1 - (position.TakeProfitPctg / 100.0));

                // Add TMP Min TP Price for Profitability
                //position.IsProfitable = price <= position.TakeProfitPrice;
                position.IsProfitable = (price <= position.TakeProfitPrice) || (position.UnrealizedPnL > minTpValue);

                bool isTrending = _exitTrendAnalyzer.IsTrending(position.Symbol, lastestBar.RVOL, lastestBar.ATR, price);
                position.IsTrending = trend.IsTrending && trend.Direction == TrendDir.Down;
                position.MarketPrice = price;
            }
            else if (position.IsLong)
            {
                position.UnrealizedPnL = (price - position.EntryPrice) * (double)position.Quantity;
                position.TakeProfitPctg = profile.MaxRecTakeProfitPctg;
                position.TakeProfitPrice = position.EntryPrice * (1 + (position.TakeProfitPctg / 100.0));

                // Add TMP Min TP Price for Profitability
                //position.IsProfitable = price >= position.TakeProfitPrice;
                position.IsProfitable = (price >= position.TakeProfitPrice) || (position.UnrealizedPnL > minTpValue);

                bool isTrending = _exitTrendAnalyzer.IsTrending(position.Symbol, lastestBar.RVOL, lastestBar.ATR, price);
                position.IsTrending = trend.IsTrending && trend.Direction == TrendDir.Up;
                position.MarketPrice = price;
            }

            logger.Info($"Complete Update PNL for {position.Symbol}, PNL: {position.UnrealizedPnL}, IsProfitable: {position.IsProfitable}, " +
                $"EntryPrice: {position.EntryPrice}, MarketPrice: {price}, Quantity: {position.Quantity}, IsTrending: {position.IsTrending}, " +
                $"TakeProfitPctg: {position.TakeProfitPctg}, TakeProfitPrice: {position.TakeProfitPrice}, PositionType: {position.PositionType}, " +
                $"ProfitableViaTakeProfitPrice: {price >= position.TakeProfitPrice}, minTpValue: {minTpValue}");
        }


        #region UpdatePositionPnl New Implementation - Uses TakeProfitService = Not currently used because returned TakeProfit Price and Percentage too small 

        /// <summary>
        /// NOT USED CURRENTLY --> Calls int TakeProfitService
        /// returns very small TakeProfit Price and Percentage
        /// Here’s a robust, adaptive ATR-anchored way to size your Take-Profit (TP) for scalping those symbols, 
        /// using only the data you already have (HLOCV, RVOL, ATR, EMA, VWAP, L2/BBO). 
        /// It’s fast (no back-and-forth scans), per-symbol tunable (via your existing TradedSymbolConfig.SymbolConfig), 
        /// and designed for 1-minute scalp dynamics.
        /// </summary>
        /// <param name="symbol"></param>
        /// <param name="price"></param>
        public void UpdatePositionPnlNew(string symbol, double price)
        {
            var position = GetPosition(symbol);
            if (position == null || position.RecentBars is null || position.RecentBars.Count < 5)
                return;

            // Guard for junk inputs
            if (price <= 0 || position.EntryPrice <= 0 || position.Quantity == 0)
                return;

            var latestBar = position.RecentBars[^1];

            var symbolProfile = Model.TradedSymbolConfig.GetSymbolProfile(symbol);

            // Trend snapshot (shared by both branches)
            var trend = _exitTrendAnalyzer.GetTrend(symbol, latestBar.RVOL, latestBar.ATR, price);

            // Local helper: ATR%- & RVOL-aware “Use TP2?” decision
            bool _useTier2(TrendResult tr, bool isLong, double atr, double lastPrice, double rvol, SymbolConfig prof)
            {
                if (!tr.IsTrending) return false;
                if (isLong && tr.Direction != TrendDir.Up) return false;
                if (!isLong && tr.Direction != TrendDir.Down) return false;

                // Scale slope threshold by ATR% (makes it comparable across names)
                double atrPct = (lastPrice > 0 && atr > 0) ? (atr / lastPrice) * 100.0 : 0.0; // percent
                double slopeThreshPctPerMin = Math.Max(
                    prof.T2SlopeFloorPctPerMin,
                    prof.T2SlopeAtrFrac * atrPct);

                // Base quality gates
                double minR2 = prof.T2MinR2;
                double minT = prof.T2MinT;

                // Loosen a bit if RVOL is high for this symbol
                if (rvol >= prof.T2RvolBoost)
                {
                    minR2 = Math.Max(0.0, minR2 + prof.T2R2DeltaOnBoost);
                    minT = Math.Max(0.0, minT + prof.T2TDeltaOnBoost);
                }

                bool slopeOk = Math.Abs(tr.SlopePctPerMin) >= slopeThreshPctPerMin;
                bool qualOk = tr.R2 >= minR2 && Math.Abs(tr.TScore) >= minT;
                bool monoOk = tr.MonoFrac >= prof.T2MinMonoFrac && tr.BestRun >= prof.T2MinRun;

                // If your TrendResult has Strength/Monotonicity fields, you can also require:
                // NEW: normalized metrics gates
                bool strengthOk = tr.Strength >= prof.T2MinStrength;
                bool monoScoreOk = tr.Monotonicity >= prof.T2MinMonoScore;

                bool result = slopeOk && qualOk && monoOk && strengthOk && monoScoreOk;
                logger.Info($"Check UseTier2 TakeProfit% for {symbol} == {result}, slopeOk: {slopeOk}, qualOk: {qualOk}, " +
                    $"monoOk: {monoOk}, strengthOk: {strengthOk}, MonotonicityOk: {monoScoreOk}");

                return result;
            }

            logger.Info($"Start Update PNL for {symbol} | PnL:{position.UnrealizedPnL} Entry:{position.EntryPrice} " +
                        $"Mkt:{price} Qty:{position.Quantity} PrevTrending:{position.IsTrending} TP%:{position.TakeProfitPctg}");

            if (position.IsShort)
            {
                // 1) Compute TP tiers (trend-aware inside)
                position.ProfitSnapshot = ComputeTakeProfitTargets(symbol, PositionType.Short);

                // 2) Choose TP1 vs TP2 based on trend strength
                var useT2 = _useTier2(trend, isLong: false, atr: latestBar.ATR, lastPrice: price, rvol: latestBar.RVOL, symbolProfile);
                var chosenPct = useT2 ? position.ProfitSnapshot.TakePct2 : position.ProfitSnapshot.TakePct1;

                // 3) PnL math
                position.UnrealizedPnL = (position.EntryPrice - price) * Math.Abs((double)position.Quantity);

                // 4) Apply chosen TP
                position.TakeProfitPctg = chosenPct;
                position.TakeProfitPrice = position.EntryPrice * (1 - (chosenPct / 100.0));
                position.IsProfitable = price <= position.TakeProfitPrice;

                // 5) Trend alignment flag for diagnostics
                position.IsTrending = trend.IsTrending && trend.Direction == TrendDir.Down;
                position.MarketPrice = price;

                logger.Info($"SHORT PNL Update for {symbol} | TakeProfitPctg%:{position.TakeProfitPctg:F3} (TakePct1:{position.ProfitSnapshot.TakePct1:F3}, " +
                    $"TakePct2:{position.ProfitSnapshot.TakePct2:F3}, useT2:{useT2}), " +
                    $"TakeProfitPrice:{position.TakeProfitPrice:F4} Trend:{trend.Direction} Slope%/min:{trend.SlopePctPerMin:F3}, " +
                    $"R2:{trend.R2:F2} T:{trend.TScore:F2} Mono:{trend.MonoFrac:F2} Run:{trend.BestRun} N:{trend.SampleCount} " +
                    $"ProfitSnapshot: {position.ProfitSnapshot}");
            }
            else if (position.IsLong)
            {
                // 1) Compute TP tiers (trend-aware inside)
                position.ProfitSnapshot = ComputeTakeProfitTargets(symbol, PositionType.Long);

                // 2) Choose TP1 vs TP2 based on trend strength
                var useT2 = _useTier2(trend, isLong: true, atr: latestBar.ATR, lastPrice: price, rvol: latestBar.RVOL, symbolProfile);
                var chosenPct = useT2 ? position.ProfitSnapshot.TakePct2 : position.ProfitSnapshot.TakePct1;

                // 3) PnL math
                position.UnrealizedPnL = (price - position.EntryPrice) * (double)position.Quantity;

                // 4) Apply chosen TP
                position.TakeProfitPctg = chosenPct;
                position.TakeProfitPrice = position.EntryPrice * (1 + (chosenPct / 100.0));
                position.IsProfitable = price >= position.TakeProfitPrice;

                // 5) Trend alignment flag for diagnostics
                position.IsTrending = trend.IsTrending && trend.Direction == TrendDir.Up;
                position.MarketPrice = price;

                logger.Info($"LONG PNL Update for {symbol} | TakeProfitPctg%:{position.TakeProfitPctg:F3} (TakePct1:{position.ProfitSnapshot.TakePct1:F3}, " +
                    $"TakePct2:{position.ProfitSnapshot.TakePct2:F3}, useT2:{useT2}), " +
                    $"TakeProfitPrice:{position.TakeProfitPrice:F4} Trend:{trend.Direction} Slope%/min:{trend.SlopePctPerMin:F3} " +
                    $"R2:{trend.R2:F2} T:{trend.TScore:F2} Mono:{trend.MonoFrac:F2} Run:{trend.BestRun} N:{trend.SampleCount}, " +
                    $"ProfitSnapshot: {position.ProfitSnapshot}");
            }

            logger.Info($"Complete Update PNL for {symbol} - {position.PositionType} | PnL:{position.UnrealizedPnL} IsProf:{position.IsProfitable}, " +
                        $"TP%:{position.TakeProfitPctg} TPpx:{position.TakeProfitPrice:F4}, " +
                        $"EntryPrice: {position.EntryPrice}, MarketPrice: {price}, Quantity: {position.Quantity}, IsTrending: {position.IsTrending}");
        }
        #endregion

    }
}
