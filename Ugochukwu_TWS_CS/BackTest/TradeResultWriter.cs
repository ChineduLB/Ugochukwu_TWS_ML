using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ugochukwu_TWS_CS.IbkrData; // for TradingDbContext
using Ugochukwu_TWS_CS.Model;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.Extensions.DependencyInjection;
using log4net;

namespace Ugochukwu_TWS_CS.BackTest
{

    

    public static class TradeResultWriter
    {
        private static readonly ILog logger = LogManager.GetLogger(typeof(TradeResultWriter));

        // -----------------------
        // Public API (DbContext) 
        // -----------------------

        public static async Task StampEntryFillAsync(
            TradingDbContext db,
            string symbol, bool isLong,
            int permId, int orderId,
            DateTime fillTimeEst, decimal fillPrice, int fillQty)
        {

            logger.Info($"StampEntryFillAsync - Start Write Entry Detail to DB for {symbol}");
            try
            {
                var row = await db.StockTradeEntryDetails
                    .Where(x => !x.IsClosed && x.EntryPermId == permId)
                    .OrderByDescending(x => x.Id)
                    .FirstOrDefaultAsync();

                row ??= await db.StockTradeEntryDetails
                    .Where(x => !x.IsClosed && x.Symbol == symbol && x.IsLong == isLong)
                    .OrderByDescending(x => x.Id)
                    .FirstOrDefaultAsync();

                if (row is null)
                {
                    logger.Warn($"StampEntryFill: open row not found. Symbol={symbol}, PermId={permId}, IsLong={isLong}");
                    return;
                }

                logger.Info($"StampEntryFill: open row found. Symbol={symbol}, PermId={permId}, IsLong={isLong}");

                row.IsLong = isLong;
                row.EntryPermId ??= permId;
                row.EntryOrderId ??= orderId;
                row.EntryTimeEst ??= fillTimeEst;

                var (avg, qty) = Wavg(row.EntryAvgFillPrice ?? 0m, row.EntryFillQty ?? 0, fillPrice, fillQty);
                row.EntryAvgFillPrice = avg;
                row.EntryFillQty = qty;

                row.LastUpdatedEst = fillTimeEst;
                await db.SaveChangesAsync();
                logger.Info($"StampEntryFillAsync - Complete Write Entry Detail to DB for {symbol}");
            }
            catch (Exception ex)
            {
                logger.Error($"StampEntryFillAsync failed: {ex}");
                //throw;
            }
            
        }

        public static async Task _recordExitAsync(
            TradingDbContext db,
            string symbol, bool isLong,
            int exitOrderId, int exitPermId,
            DateTime exitTimeEst, decimal exitAvgPrice, int exitQty,
            string exitReason,
            decimal? commission = null, decimal? fees = null,
            decimal? mfePct = null, decimal? maePct = null)
        {
            try
            {
                var row = await db.StockTradeEntryDetails
                    .Where(x => !x.IsClosed && x.Symbol == symbol && x.IsLong == isLong)
                    .OrderByDescending(x => x.Id)
                    .FirstOrDefaultAsync();

                if (row is null)
                {
                    logger.Warn($"RecordExit: open row not found. Symbol={symbol}, IsLong={isLong}");
                    return;
                }

                logger.Info($"Start RecordExit: open row found for Symbol={symbol}, IsLong={isLong}");


                row.ExitOrderId = exitOrderId;
                row.ExitPermId = exitPermId;
                row.ExitTimeEst = exitTimeEst;
                row.ExitAvgFillPrice = exitAvgPrice;
                row.ExitFillQty = exitQty;
                row.ExitReason = exitReason;
                row.IsClosed = true;

                if (commission.HasValue) row.Commission = (row.Commission ?? 0) + commission.Value;
                if (fees.HasValue) row.Fees = (row.Fees ?? 0) + fees.Value;

                if (row.EntryAvgFillPrice.HasValue && row.EntryFillQty.HasValue &&
                    row.ExitAvgFillPrice.HasValue && row.ExitFillQty.HasValue)
                {
                    var qty = Math.Min(row.EntryFillQty.Value, row.ExitFillQty.Value);
                    var pnlPerShare = isLong
                        ? (row.ExitAvgFillPrice.Value - row.EntryAvgFillPrice.Value)
                        : (row.EntryAvgFillPrice.Value - row.ExitAvgFillPrice.Value);

                    var gross = pnlPerShare * qty;
                    var costs = (row.Commission ?? 0m) + (row.Fees ?? 0m);
                    row.RealizedPnL = gross - costs;
                }

                if (row.EntryTimeEst.HasValue)
                    row.HoldTimeSeconds = (int)(exitTimeEst - row.EntryTimeEst.Value).TotalSeconds;

                row.MFE_Pct = mfePct;
                row.MAE_Pct = maePct;
                row.LastUpdatedEst = exitTimeEst;

                await db.SaveChangesAsync();

                logger.Info($"Complete RecordExit for Symbol={symbol}, IsLong={isLong}");
            }
            catch (Exception ex)
            {
                logger.Error($"_recordExitAsync failed: {ex}");
                //throw;
            }
        }

        // ---------------------------------
        // Public API (IServiceProvider) 
        // (convenience for singletons)
        // ---------------------------------

        public static async Task StampEntryFillAsync(IServiceProvider sp, string symbol, bool isLong,
            int permId, int orderId, DateTime fillTimeEst, decimal fillPrice, int fillQty)
        {
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TradingDbContext>();
            await StampEntryFillAsync(db, symbol, isLong, permId, orderId, fillTimeEst, fillPrice, fillQty);
        }

        public static async Task RecordExitAsync(
            IServiceProvider sp,
            string symbol, bool isLong,
            int exitOrderId, int exitPermId,
            DateTime exitTimeEst, decimal exitAvgPrice, int exitQty,
            string exitReason,
            decimal? commission = null, decimal? fees = null,
            decimal? mfePct = null, decimal? maePct = null)
        {
            logger.Info($"Start _recordExitAsync for {symbol}, exitQty: {exitQty}, exitAvgPrice: {exitAvgPrice}, " +
                            $"exitOrderId: {exitOrderId}, exitPermId: {exitPermId}, exitTimeEst: {exitTimeEst}, " +
                            $"exitReason: {exitReason}, commission: {commission}, mfePct: {mfePct}, maePct: {maePct} ");

            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TradingDbContext>();
            await _recordExitAsync(db, symbol, isLong, exitOrderId, exitPermId, exitTimeEst, exitAvgPrice, exitQty, exitReason, commission, fees, mfePct, maePct);

            logger.Info($"Complete _recordExitAsync for {symbol}, exitQty: {exitQty}, exitAvgPrice: {exitAvgPrice}, " +
                            $"exitOrderId: {exitOrderId}, exitPermId: {exitPermId}, exitTimeEst: {exitTimeEst}, " +
                            $"exitReason: {exitReason}, commission: {commission}, mfePct: {mfePct}, maePct: {maePct} ");
        }

        // -------------
        // Helpers
        // -------------

        private static (decimal avg, int qty) Wavg(decimal oldAvg, int oldQty, decimal px, int qty)
        {
            var n = oldQty + qty;
            if (n <= 0) return (oldAvg, oldQty);
            return (((oldAvg * oldQty) + (px * qty)) / n, n);
        }
    }


}
