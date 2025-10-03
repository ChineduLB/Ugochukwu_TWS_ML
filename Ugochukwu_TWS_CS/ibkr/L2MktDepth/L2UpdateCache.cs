using DocumentFormat.OpenXml.Drawing.Charts;
using log4net;
using System.Collections.Concurrent;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.ibkr.L2MktDepth
{
    public interface IL2TopOfBook
    {
        bool TryGetTopOfBookFromL2(
            string symbol,
            out double bidPx, out decimal bidSz,
            out double askPx, out decimal askSz,
            out DateTime ts);
    }


    public partial class L2UpdateCache : IL2TopOfBook
    {
        private static ILog logger = LogManager.GetLogger(typeof(L2UpdateCache));
        private readonly SpreadService _spreadService;
        private readonly IBboCache _bbo; // <— was BboResolver
        private readonly ConcurrentDictionary<string, DepthBook> _books = new();

        public L2UpdateCache(SpreadService spreadService, IBboCache bboCache) // <— ctor changed
        {
            _spreadService = spreadService;
            _bbo = bboCache;
        }



        /// <summary>
        /// IBKR updateMktDepthL2: operation 0=insert, 1=update, 2=delete; side 0=ASK, 1=BID
        /// </summary>
        public void Update(string symbol, int position, int operation, int side, double price, decimal size, string marketMaker)
        {
            var book = _books.GetOrAdd(symbol, _ => new DepthBook());

            bool isBid = side == 1;
            var dict = isBid ? book.Bids : book.Asks;
            var lck = isBid ? book.BidsLock : book.AsksLock;

            lock (lck)
            {
                switch (operation)
                {
                    case 0: // INSERT
                        InsertAt(dict, position, new DepthLevel { Price = price, Size = size, MarketMaker = marketMaker });
                        if (isBid) book.TotalBidVol += (double)size;
                        else book.TotalAskVol += (double)size;
                        break;

                    case 1: // UPDATE
                        if (dict.TryGetValue(position, out var prev))
                        {
                            if (isBid) book.TotalBidVol -= (double)prev.Size;
                            else book.TotalAskVol -= (double)prev.Size;
                        }
                        dict[position] = new DepthLevel { Price = price, Size = size, MarketMaker = marketMaker };
                        if (isBid) book.TotalBidVol += (double)size;
                        else book.TotalAskVol += (double)size;
                        break;

                    case 2: // DELETE
                        if (TryDeleteAt(dict, position, out var removed))
                        {
                            if (isBid) book.TotalBidVol -= (double)removed.Size;
                            else book.TotalAskVol -= (double)removed.Size;
                        }
                        break;
                }

                // Refresh side best
                if (isBid)
                {
                    if (dict.TryGetValue(0, out var top))
                    {
                        book.BestBidPrice = top.Price;
                        book.BestBidSize = top.Size;
                    }
                    else
                    {
                        book.BestBidPrice = 0.0;
                        book.BestBidSize = 0m;
                    }
                }
                else
                {
                    if (dict.TryGetValue(0, out var top))
                    {
                        book.BestAskPrice = top.Price;
                        book.BestAskSize = top.Size;
                    }
                    else
                    {
                        book.BestAskPrice = 0.0;
                        book.BestAskSize = 0m;
                    }
                }

                book.LastUpdate = TimeHelper.EstNow;
                System.Threading.Interlocked.Exchange(ref book.LastUpdateTicks, book.LastUpdate.Ticks);
            }
        }

        // Implement IL2TopOfBook
        public bool TryGetTopOfBookFromL2(string symbol,
            out double bidPx, out decimal bidSz,
            out double askPx, out decimal askSz,
            out DateTime ts)
        {
            bidPx = askPx = 0.0;
            bidSz = askSz = 0m;
            ts = default;

            if (!_books.TryGetValue(symbol, out var book)) return false;

            lock (book.BidsLock)
                lock (book.AsksLock)
                {
                    bidPx = book.BestBidPrice;
                    bidSz = book.BestBidSize;
                    askPx = book.BestAskPrice;
                    askSz = book.BestAskSize;
                    ts = book.LastUpdate;
                }

            return bidPx > 0 && askPx > 0;
        }
        private static void InsertAt(SortedDictionary<int, DepthLevel> dict, int pos, DepthLevel lvl)
        {
            var keysToShift = dict.Keys.Where(k => k >= pos).OrderByDescending(k => k).ToList();
            foreach (var k in keysToShift)
            {
                dict[k + 1] = dict[k];
                dict.Remove(k);
            }
            dict[pos] = lvl;
        }

        private static bool TryDeleteAt(SortedDictionary<int, DepthLevel> dict, int pos, out DepthLevel removed)
        {
            if (!dict.TryGetValue(pos, out removed))
                return false;

            dict.Remove(pos);
            var keysToShift = dict.Keys.Where(k => k > pos).OrderBy(k => k).ToList();
            foreach (var k in keysToShift)
            {
                dict[k - 1] = dict[k];
                dict.Remove(k);
            }
            return true;
        }

        // --- Unified BestBidOffer (IBboCache first, fallback L2) ---
        public BestBidOffer? GetBestBidOffer(string symbol)
        {
            // Prefer tick-based BBO (unlimited symbols)
            BboQuote q = null;
            _bbo.TryGet(symbol, out q);
            if (q == null)
                logger.Warn($"bb0 is null for {symbol}");


            bool isstale = _bbo.IsStale(symbol, TimeSpan.FromSeconds(3));
            if (isstale)
                logger.Warn($"bb0 is stale for {symbol}");

            if (q != null && !isstale)
            {
                var ts = (q.LastBidUpdate > q.LastAskUpdate) ? q.LastBidUpdate : q.LastAskUpdate;
                BestBidOffer res = new BestBidOffer();
                res.BestBidPrice = q.Bid;
                res.BestBidSize = q.BidSize;
                res.BestAskPrice = q.Ask;
                res.BestAskSize = q.AskSize;
                res.LastBidUpdate = q.LastBidUpdate;
                res.LastAskUpdate = q.LastAskUpdate;
                res.Timestamp = ts;
                return res;
            }



            //if (_bbo.TryGet(symbol, out var q) && !_bbo.IsStale(symbol, TimeSpan.FromSeconds(3)))
            //{
            //    var ts = (q.LastBidUpdate > q.LastAskUpdate) ? q.LastBidUpdate : q.LastAskUpdate;
            //    return new BestBidOffer
            //    {
            //        BestBidPrice = q.Bid,
            //        BestBidSize = q.BidSize,
            //        BestAskPrice = q.Ask,
            //        BestAskSize = q.AskSize,
            //        LastBidUpdate = q.LastBidUpdate,
            //        LastAskUpdate = q.LastAskUpdate,
            //        Timestamp = ts
            //    };
            //}

            // Fallback: L2 position 0
            if (TryGetTopOfBookFromL2(symbol, out var bidPx, out var bidSz, out var askPx, out var askSz, out var tsL2))
            {
                return new BestBidOffer
                {
                    BestBidPrice = bidPx,
                    BestBidSize = bidSz,
                    BestAskPrice = askPx,
                    BestAskSize = askSz,
                    LastBidUpdate = tsL2,   // single-book ts reused for both sides
                    LastAskUpdate = tsL2,
                    Timestamp = tsL2
                };
            }

            logger.Warn($"Missing BBO for {symbol}");
            return null;
        }

        public double? GetSpreadPercent(string symbol)
        {
            var bbo = GetBestBidOffer(symbol);
            if (bbo == null || bbo.BestBidPrice <= 0 || bbo.BestAskPrice <= 0) return null;

            var mid = (bbo.BestAskPrice + bbo.BestBidPrice) / 2.0;
            if (mid <= 0) return null;

            var raw = bbo.BestAskPrice - bbo.BestBidPrice;
            return raw > 0 ? raw / mid : 0.0;
        }

        public decimal? GetTotalBidVolume(string symbol)
        {
            if (!_books.TryGetValue(symbol, out var book)) return null;
            lock (book.BidsLock) return (decimal)book.TotalBidVol;
        }

        public decimal? GetTotalAskVolume(string symbol)
        {
            if (!_books.TryGetValue(symbol, out var book)) return null;
            lock (book.AsksLock) return (decimal)book.TotalAskVol;
        }

        public double? GetTopOfBookSpreadFraction(string symbol)
        {
            var bbo = GetBestBidOffer(symbol);
            return (bbo != null)
                ? _spreadService.GetTopOfBookSpreadFraction(bbo.BestBidPrice, bbo.BestAskPrice)
                : null;
        }

        public double? GetAverageSpreadPercent(string symbol, int avgLevels = 5)
        {
            var snapshotProvider = new Func<string, (List<DepthLevel>, List<DepthLevel>)?>(SnapshotLevels);
            return _spreadService.GetAverageSpreadPercent(symbol, snapshotProvider, levels: avgLevels);
        }

        public double GetObiThreshold(string symbol, double lastPrice, double atr, double rvol)
        {
            var minutesSinceRegularOpen = MarketClock.TimeSinceRegularOpenEt(TimeHelper.EstNow);
            var isExtendedHours = MarketClock.IsOutSideTradingHours();

            var bbo = GetBestBidOffer(symbol);
            double? topSpreadFrac = bbo != null
                ? _spreadService.GetTopOfBookSpreadFraction(bbo.BestBidPrice, bbo.BestAskPrice)
                : null;

            var snapshot = new Func<string, (List<DepthLevel>, List<DepthLevel>)?>(SnapshotLevels);
            var avgSpreadFrac = _spreadService.GetAverageSpreadFraction(symbol, snapshot, levels: 5);

            return (double)ObiPolicy.ComputeThreshold(
                symbol, lastPrice, avgSpreadFrac, topSpreadFrac,
                snapshot, rvol, atr, isExtendedHours, minutesSinceRegularOpen);
        }

        public bool IsGoodSpread(string symbol, double lastPrice, double atr)
        {
            var topOfBookFrac = GetTopOfBookSpreadFraction(symbol);
            var isExtendedHours = MarketClock.IsOutSideTradingHours();
            var cap = SpreadPolicy.GetMaxAllowedSpreadFraction(symbol, lastPrice, atr, isExtendedHours);
            bool goodSpreadPct = topOfBookFrac is double s && s <= cap;

            logger.Info($"IsGoodSpread {symbol} | last: {lastPrice}, atr: {atr}, cap: {cap}, topFrac: {topOfBookFrac}");
            return goodSpreadPct;
        }

        /// <summary>
        /// Returns the OBI to use for entry evaluation (logs source path).
        /// Checks Model.TradedSymbolConfig.UsesL2(symbol))
        /// </summary>
        public OrderBookImbalanceResult? GetObiForEvaluation(TradeAlert alert, bool allowRecomputeIfStale = true, TimeSpan? maxAgeOverride = null)
        {
            string symbol = alert.Symbol;
            if (!Model.TradedSymbolConfig.UsesL2(symbol))
                return null;

            TimeSpan maxAge = maxAgeOverride ?? TimeSpan.FromMilliseconds(800);

            if (alert.ObiSnapshot != null && alert.ObiSnapshotTimestamp.HasValue)
            {
                var age = TimeHelper.EstNow - alert.ObiSnapshotTimestamp.Value;
                if (age <= maxAge)
                {
                    logger.Info($"GetObiForEvaluation {symbol} → SNAPSHOT (age={age.TotalSeconds:F2}s)");
                    return alert.ObiSnapshot;
                }

                if (!allowRecomputeIfStale)
                {
                    logger.Warn($"GetObiForEvaluation {symbol} → SNAPSHOT (STALE, age={age.TotalSeconds:F2}s, recompute disabled)");
                    return alert.ObiSnapshot;
                }

                logger.Warn($"GetObiForEvaluation {symbol} → RECOMPUTE (snapshot stale, age={age.TotalSeconds:F2}s)");
            }
            else
            {
                logger.Info($"GetObiForEvaluation {symbol} → RECOMPUTE (no snapshot)");
            }

            // Recompute (live)
            var recomputed = CalculateOrderBookImbalance(alert, isExtendedHours: MarketClock.IsOutSideTradingHours());
            return recomputed;
        }

        private OrderBookImbalanceResult? CalculateOrderBookImbalance(TradeAlert alert, bool isExtendedHours = false, int avgLevels = 5)
        {
            string symbol = alert.Symbol;
            double lastPrice = alert.Close;
            double rvol = alert.RVOL;
            double atr = alert.ATR;
            var tier = TradedSymbolConfig.GetLiquidityTier(symbol);

            logger.Info($"Start OBI for {symbol}, rvol: {rvol}, lastPrice: {lastPrice}, atr: {atr}, ext: {isExtendedHours}");

            if (!_books.TryGetValue(symbol, out var book)) return null;
            double totalBidVol, totalAskVol;
            lock (book.BidsLock)
                lock (book.AsksLock)
                {
                    totalBidVol = book.TotalBidVol;
                    totalAskVol = book.TotalAskVol;
                }

            // Prefer BBO frozen on alert; fallback to live
            double bidPx, askPx;
            decimal bidSz, askSz;
            DateTime lastBidTs, lastAskTs, topTs;

            if (alert.Bbo != null)
            {
                bidPx = alert.Bbo.Bid;
                askPx = alert.Bbo.Ask;
                bidSz = alert.Bbo.BidSize;
                askSz = alert.Bbo.AskSize;
                lastBidTs = alert.Bbo.LastBidUpdate;
                lastAskTs = alert.Bbo.LastAskUpdate;
                topTs = (lastBidTs > lastAskTs) ? lastBidTs : lastAskTs;
            }
            else
            {
                var live = GetBestBidOffer(symbol);
                if (live == null || live.BestBidPrice <= 0 || live.BestAskPrice <= 0) return null;

                bidPx = live.BestBidPrice;
                askPx = live.BestAskPrice;
                bidSz = live.BestBidSize;
                askSz = live.BestAskSize;
                lastBidTs = live.LastBidUpdate;
                lastAskTs = live.LastAskUpdate;
                topTs = live.Timestamp;
            }

            if ((TimeHelper.EstNow - topTs) > TimeSpan.FromSeconds(3))
                return new OrderBookImbalanceResult { OrderBookBias = Model.Constants.NEUTRAL, Timestamp = topTs };

            var mid = (askPx + bidPx) * 0.5;
            if (mid <= 0) return null;
            var topSpreadFrac = Math.Max(0.0, (askPx - bidPx) / mid);

            var maxSpreadFrac = SpreadPolicy.GetMaxAllowedSpreadFraction(symbol, lastPrice, atr, isExtendedHours);
            if (topSpreadFrac > maxSpreadFrac)
            {
                logger.Warn($"OBI gated by spread {symbol}: topSpread {topSpreadFrac:G6} > maxAllowed {maxSpreadFrac:G6}, tier: {tier}");
                return new OrderBookImbalanceResult
                {
                    Imbalance = 0.0,
                    TotalBidVolume = totalBidVol,
                    TotalAskVolume = totalAskVol,
                    TotalVolume = totalBidVol + totalAskVol,
                    OrderBookBias = Model.Constants.NEUTRAL,
                    Timestamp = topTs,
                    BaseObiThreshold = 0,
                    AdjustedObiThreshold = 0,
                    MaxSpreadFrac = maxSpreadFrac,
                    AvgSpreadFrac = 0.0,
                    LiquidityTier = tier,
                };
            }

            var totalVol = totalBidVol + totalAskVol;
            if (totalVol <= 0) return null;
            var imbalance = (totalBidVol - totalAskVol) / totalVol;

            var baseThresh = ObiPolicy.ComputeThreshold(
                symbol: symbol,
                lastPrice: lastPrice,
                avgSpreadFrac: null,
                topSpreadFrac: topSpreadFrac,
                snapshotProvider: null,
                rvol: rvol,
                atr: atr,
                isExtendedHours: isExtendedHours,
                timeSinceOpen: MarketClock.TimeSinceRegularOpenEt(TimeHelper.EstNow));

            var adjThresh = AdjustObiThresholdFor(rvol, 0.0, (double)baseThresh, tier, maxSpreadFrac);

            var bias =
                imbalance > adjThresh ? Model.Constants.BUY :
                imbalance < -adjThresh ? Model.Constants.SELL :
                                            Model.Constants.NEUTRAL;

            var result = new OrderBookImbalanceResult
            {
                Imbalance = imbalance,
                TotalBidVolume = totalBidVol,
                TotalAskVolume = totalAskVol,
                TotalVolume = totalVol,
                OrderBookBias = bias,
                Timestamp = topTs,
                BaseObiThreshold = (double)baseThresh,
                AdjustedObiThreshold = adjThresh,
                MaxSpreadFrac = maxSpreadFrac,
                AvgSpreadFrac = 0.0,
                LiquidityTier = tier,
            };

            logger.Info(
                $"Complete CalculateOrderBookImbalance for {symbol} | Imbalance: {imbalance:G6}, TotalBidVolume: {totalBidVol}, TotalAskVolume: {totalAskVol}, " +
                $"OrderBookBias: {bias},  TopTs: {topTs}, LiquidityTier: {tier}, BidTs: {lastBidTs:HH:mm:ss.fff}, AskTs: {lastAskTs:HH:mm:ss.fff}, " +
                $"BaseObiThreshold: {baseThresh:G6}, AdjustedObiThreshold: {adjThresh:G6}, RVOL: {rvol}, " +
                $"topSpreadFrac: {(topSpreadFrac.ToString("G6") ?? "null")}, " +
                $"MaxSpreadFrac: {maxSpreadFrac:G6}, TotalVolume: {totalVol:G6}"
            );

            return result;
        }

        private static double AdjustObiThresholdFor(double? rvol, double spreadPct, double baseThr, LiquidityTier tier, double maxAllowedSpreadPct)
        {
            const double MIN_ABS = 0.08;
            const double MAX_ABS = 0.35;
            double thr = baseThr;

            var (rvolFloor, rvolStrong) = GetRvolBandsForTier(tier);
            if (rvol.HasValue)
            {
                if (rvol.Value >= rvolStrong) thr -= 0.03;
                else if (rvol.Value < rvolFloor) thr += 0.04;
            }

            if (spreadPct > 0)
            {
                if (spreadPct <= maxAllowedSpreadPct * 0.5) thr -= 0.02;
                else if (spreadPct >= maxAllowedSpreadPct * 0.85) thr += 0.02;
            }

            thr = Math.Max(MIN_ABS, Math.Min(MAX_ABS, thr));
            return Math.Round(thr, 3);
        }

        public (List<DepthLevel> bids, List<DepthLevel> asks)? SnapshotLevels(string symbol)
        {
            if (!_books.TryGetValue(symbol, out var book)) return null;
            List<DepthLevel> bids, asks;
            lock (book.BidsLock)
                lock (book.AsksLock)
                {
                    bids = book.Bids.Values.Select(v => new DepthLevel { Price = v.Price, Size = v.Size }).ToList();
                    asks = book.Asks.Values.Select(v => new DepthLevel { Price = v.Price, Size = v.Size }).ToList();
                }
            return (bids, asks);
        }


        /// <summary>
        /// Gets OBI Imbalance Details from Alert's OBI and BBO data
        /// Throws exception if alert does not have BBO or OBI detais
        /// </summary>
        public (EvalResult, OrderBookImbalanceResult?) GetObiImbalanceDetails(PositionType posType, TradeAlert alert, bool isExtendedHours)
        {
            var symbol = alert.Symbol;
            var obi = alert.ObiSnapshot;
            //var obi = GetObiForEvaluation(alert, allowRecomputeIfStale: true); // <— fixed call signature
            if (obi == null)
            {
                throw new Exception($"GetObiImbalanceDetails failed - alert.ObiSnapshot is null for {symbol}");
            }

            //if(alert.Bbo  var bbo = alert.Bbo;
            if (alert.Bbo == null)
            {
                throw new Exception($"GetObiImbalanceDetails failed - alert.Bbo is null for {symbol}");
            }

            var bbo = BestBidOffer.FromBboQuote(alert.Bbo);

            bool obiCheck = false;
            string message;

            if (posType is PositionType.Long)
            {
                if (obi.OrderBookBias == Model.Constants.BUY)
                {
                    message = $"[BUY Signal] {symbol} | Imb: {obi.Imbalance:F3}, BidVol: {obi.TotalBidVolume}, AskVol: {obi.TotalAskVolume}, " +
                                $"BBO: {bbo?.BestBidPrice:F2}×{bbo?.BestBidSize} / {bbo?.BestAskPrice:F2}×{bbo?.BestAskSize}";
                    obiCheck = true;
                }
                else
                {
                    message = $"[NO BUY] {symbol} | Imb: {obi.Imbalance:F3}, BidVol: {obi.TotalBidVolume}, AskVol: {obi.TotalAskVolume}, " +
                                $"BBO: {bbo?.BestBidPrice:F2}×{bbo?.BestBidSize} / {bbo?.BestAskPrice:F2}×{bbo?.BestAskSize}";
                }
            }
            else if (posType is PositionType.Short)
            {
                if (obi.OrderBookBias == Model.Constants.SELL)
                {
                    message = $"[SELL Signal] {symbol} | Imb: {obi.Imbalance:F3}, BidVol: {obi.TotalBidVolume}, AskVol: {obi.TotalAskVolume}, " +
                                $"BBO: {bbo?.BestBidPrice:F2}×{bbo?.BestBidSize} / {bbo?.BestAskPrice:F2}×{bbo?.BestAskSize}";
                    obiCheck = true;
                }
                else
                {
                    message = $"[NO SELL] {symbol} | Imb: {obi.Imbalance:F3}, BidVol: {obi.TotalBidVolume}, AskVol: {obi.TotalAskVolume}, " +
                                $"BBO: {bbo?.BestBidPrice:F2}×{bbo?.BestBidSize} / {bbo?.BestAskPrice:F2}×{bbo?.BestAskSize}";
                }
            }
            else
            {
                message = $"[NEUTRAL] {symbol} | Imb: {obi.Imbalance:F3}, BidVol: {obi.TotalBidVolume}, AskVol: {obi.TotalAskVolume}, " +
                            $"BBO: {bbo?.BestBidPrice:F2}×{bbo?.BestBidSize} / {bbo?.BestAskPrice:F2}×{bbo?.BestAskSize}";
            }

            return (new EvalResult(obiCheck, message), obi);
        }
    }
}
