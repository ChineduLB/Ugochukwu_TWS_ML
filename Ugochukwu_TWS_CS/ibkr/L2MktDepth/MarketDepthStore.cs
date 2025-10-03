using log4net;
using System.Collections.Concurrent;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.ibkr.L2MktDepth
{
    //public class MarketDepthStore
    //{
    //    private static ILog logger = LogManager.GetLogger(typeof(MarketDepthStore));
    //    private readonly ConcurrentDictionary<string, ConcurrentQueue<MarketDepthSnapshot>> _store = new();

    //    public void AddSnapshot(string symbol, MarketDepthSnapshot snapshot)
    //    {
    //        var queue = _store.GetOrAdd(symbol, _ => new ConcurrentQueue<MarketDepthSnapshot>());
    //        queue.Enqueue(snapshot);

    //        while (queue.Count > 10)
    //            queue.TryDequeue(out _);
    //    }

    //    public List<MarketDepthSnapshot> GetSnapshots(string symbol)
    //    {
    //        if (_store.TryGetValue(symbol, out var queue))
    //            return queue.ToList();

    //        return new List<MarketDepthSnapshot>();
    //    }

    //    public MarketDepthSnapshot? GetLatestSnapshot(string symbol)
    //    {
    //        if (_store.TryGetValue(symbol, out var queue) && queue.TryPeek(out var snapshot))
    //            return snapshot;

    //        return null;
    //    }

    //    public bool IsStale(string symbol, TimeSpan maxAge)
    //    {
    //        var snapshot = GetLatestSnapshot(symbol);
    //        if (snapshot != null)
    //            logger.Info($"Snapshot TimeStamp for {symbol}, is {TimeHelper.EstNow - snapshot.Timestamp}");
    //        return snapshot == null || (TimeHelper.EstNow - snapshot.Timestamp) > maxAge;
    //    }

    //    public double? GetAverageSpread(string symbol)
    //    {
    //        if (_store.TryGetValue(symbol, out var queue))
    //        {
    //            var spreads = queue
    //                .Select(s =>
    //                {
    //                    var bestBid = s.Bids.OrderByDescending(b => b.Price).FirstOrDefault();
    //                    var bestAsk = s.Asks.OrderBy(a => a.Price).FirstOrDefault();
    //                    return (bestBid != null && bestAsk != null)
    //                        ? bestAsk.Price - bestBid.Price
    //                        : (double?)null;
    //                })
    //                .Where(spread => spread.HasValue)
    //                .Select(spread => spread.Value)
    //                .ToList();

    //            return spreads.Any() ? spreads.Average() : null;
    //        }

    //        return null;
    //    }

    //    public BestBidOffer? GetBestBidOffer(string symbol)
    //    {
    //        if (_store.TryGetValue(symbol, out var queue) && queue.TryPeek(out var snapshot))
    //        {
    //            var bestBid = snapshot.Bids.OrderByDescending(b => b.Price).FirstOrDefault();
    //            var bestAsk = snapshot.Asks.OrderBy(a => a.Price).FirstOrDefault();

    //            if (bestBid != null && bestAsk != null)
    //            {
    //                return new BestBidOffer
    //                {
    //                    BestBidPrice = bestBid.Price,
    //                    BestBidSize = bestBid.Size,
    //                    BestAskPrice = bestAsk.Price,
    //                    BestAskSize = bestAsk.Size,
    //                    Timestamp = snapshot.Timestamp
    //                };
    //            }
    //        }

    //        return null;
    //    }

    //    public BestBidOffer? GetBestBidOfferSize(string symbol)
    //    {
    //        if (_store.TryGetValue(symbol, out var queue) && queue.TryPeek(out var snapshot))
    //        {
    //            var bestBidSize = snapshot.Bids.OrderByDescending(b => b.Size).FirstOrDefault();
    //            var bestAskSize = snapshot.Asks.OrderBy(a => a.Size).FirstOrDefault();

    //            if (bestBidSize != null && bestAskSize != null)
    //            {
    //                return new BestBidOffer
    //                {
    //                    BestBidSize = bestBidSize.Size,
    //                    BestAskSize = bestAskSize.Size,
    //                    Timestamp = snapshot.Timestamp
    //                };
    //            }
    //        }
    //        logger.Warn($"Get Best BidAsk Size for {symbol} returned null");
    //        return null;
    //    }

    //    public OrderBookImbalanceResult? CalculateOrderBookImbalance(string symbol)
    //    {
    //        if (_store.TryGetValue(symbol, out var snapshots) && snapshots.TryPeek(out var latestSnapshot))
    //        {
    //            double totalBidVolume = latestSnapshot.Bids.Sum(bid => (double)bid.Size);
    //            double totalAskVolume = latestSnapshot.Asks.Sum(ask => (double)ask.Size);

    //            double imbalance = 0;
    //            double totalVolume = totalBidVolume + totalAskVolume;

    //            if (totalVolume > 0)
    //            {
    //                imbalance = (totalBidVolume - totalAskVolume) / totalVolume;
    //            }

    //            return new OrderBookImbalanceResult
    //            {
    //                Imbalance = imbalance,
    //                TotalBidVolume = totalBidVolume,
    //                TotalAskVolume = totalAskVolume,
    //                OrderBookBias = imbalance > 0.1 ? Model.Constants.BUY : imbalance < -0.1 ? Model.Constants.SELL : Model.Constants.NEUTRAL,
    //                Timestamp = latestSnapshot.Timestamp
    //            };
    //        }

    //        return null;
    //    }



    //    public double? GetSpreadPercentage(string symbol)
    //    {
    //        var bestBidOffer = GetBestBidOffer(symbol);
    //        if (bestBidOffer != null)
    //        {
    //            double spread = bestBidOffer.BestAskPrice - bestBidOffer.BestBidPrice;
    //            double spreadPercent = (spread / bestBidOffer.BestBidPrice) * 100;
    //            return spreadPercent;
    //        }
    //        return null;  // Return null if there's no bid/ask data
    //    }
    //}



}
