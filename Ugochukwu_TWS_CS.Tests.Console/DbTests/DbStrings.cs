using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Ugochukwu_TWS_CS.Tests.Console.DbTests
{
    public class DbStrings
    {
        public const string StockTradeEntryDetailSql_All = @"
SELECT
    Symbol, AlertTime,
    -- OBI
    ObiImbalance, ObiBaseThreshold, ObiAdjThreshold, TotalBidVolume, TotalAskVolume, OrderBookBias, ObiMessage,
    -- BBO
    BestBidSize, BestAskSize, BestBidPrice, BestAskPrice, BboMessage,
    LiquidityTier, Bid, Ask, Tick, SpreadPct, GoodSpread, LiftingAsk, HittingBid,
    -- Indicators
    LastTradePrice, [Close], [Open], [High], [Low], [Volume], VWAP, LowerVWAP, UpperVWAP, RSI, RVOL, ATR, EmaShort, EmaMid
FROM TradingDb.dbo.StockTradeEntryDetails WITH (NOLOCK)
ORDER BY AlertTime;";



        public const string StockTradeEntryDetailSql_Latest = @"
SELECT TOP (1)
    Symbol, AlertTime,
    -- OBI
    ObiImbalance, ObiBaseThreshold, ObiAdjThreshold, TotalBidVolume, TotalAskVolume, OrderBookBias, ObiMessage,
    -- BBO
    BestBidSize, BestAskSize, BestBidPrice, BestAskPrice, BboMessage,
    LiquidityTier, Bid, Ask, Tick, SpreadPct, GoodSpread, LiftingAsk, HittingBid,
    -- Indicators
    LastTradePrice, [Close], [Open], [High], [Low], [Volume], VWAP, LowerVWAP, UpperVWAP, RSI, RVOL, ATR, EmaShort, EmaMid
FROM dbo.StockTradeEntryDetails WITH (NOLOCK)
WHERE Symbol = @sym
ORDER BY AlertTime DESC;";
    }
}
