using log4net;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr
{
    public static class SignalFileLogger
    {
        private static readonly ConcurrentDictionary<string, object> _fileLocks = new();
        private static readonly ILog logger = LogManager.GetLogger(typeof(SignalFileLogger));

        /// <summary>
        /// Appends a CSV row to a per-day (EST) file ONLY if res.Passed == true.
        /// Spreads are logged as FRACTIONS (e.g., 0.003 = 0.30%).
        /// </summary>
        public static void AppendCombinedSignalIfPassed(
            string side,                // "LONG" or "SHORT"
            string symbol,
            TradeAlert alert,
            CombinedSignalResult res)       // e.g., "C:\\Logs\\Signals"
        {
            // write only when passing
            if (res is null || !res.Passed)
                return;

            logger.Info($"Start Log Entry Eval for: {symbol}, Side: {side}, Detail: \n{res}");
            

            logger.Info($"SignalFileLogger - Start Log Entry Signal for {symbol}, Side: {side.ToUpper()}");
            string baseDirectory = $"C:\\logs\\passedsignals\\";

            var nowEst = TimeHelper.EstNow;
            Directory.CreateDirectory(baseDirectory);

            var filePath = Path.Combine(baseDirectory, $"{nowEst:yyyy-MM-dd}_signals.csv");
            var gate = _fileLocks.GetOrAdd(filePath, _ => new object());
            var ci = CultureInfo.InvariantCulture;

            // --- Pull details safely ---
            var obi = alert.ObiSnapshot?.Imbalance ?? res.BboDetail?.ObiImbalance ?? 0.0;
            var thrAdj = alert.ObiSnapshot?.AdjustedObiThreshold ?? res.BboDetail?.ObiThreshold ?? 0.0;
            var thrBase = alert.ObiSnapshot?.BaseObiThreshold ?? 0.0;

            var topSpreadFrac = alert.Bbo?.SpreadFraction ?? 0.0; // FRACTION
            var maxAllowedFrac = alert.ObiSnapshot?.MaxSpreadFrac ?? res.BboDetail?.MaxAllowedSpreadPct ?? 0.0; // FRACTION
            var avgSpreadFrac = alert.ObiSnapshot?.AvgSpreadFrac ?? 0.0; // FRACTION

            var totalBid = alert.ObiSnapshot?.TotalBidVolume;
            var totalAsk = alert.ObiSnapshot?.TotalAskVolume;
            var totalVol = alert.ObiSnapshot?.TotalVolume;

            var bboBid = alert.Bbo?.Bid;
            var bboAsk = alert.Bbo?.Ask;
            var bidSz = alert.Bbo?.BidSize;
            var askSz = alert.Bbo?.AskSize;

            var tierStr = res.ObiDetail?.LiquidityTier.ToString()
                           ?? res.BboDetail?.LiquidityTier.ToString()
                           ?? string.Empty;

            var obBias = alert.ObiSnapshot?.OrderBookBias ?? "NEUTRAL";
            var usedBook = res.BboDetail?.UsedBookObi ?? (res.ObiDetail != null);
            var goodSpr = res.BboDetail?.GoodSpread ?? (topSpreadFrac <= maxAllowedFrac);
            var liftAsk = res.BboDetail?.LiftingAsk ?? false;
            var hitBid = res.BboDetail?.HittingBid ?? false;

            var msg = (res.Message ?? string.Empty).Replace("\"", "\"\""); // CSV-escape quotes

            // --- TradeAlert fields requested ---
            // Note: TimeNow = current EST (first column). We also log alert.Time (raw) for provenance.
            string alertTimeRaw = alert.Time ?? string.Empty;

            const string Header =
                "TimeNowEst,AlertTimeRaw,Symbol,Side,Passed,OrderBookBias," +
                "ObiImbalance,AdjThreshold,BaseThreshold," +
                "TopSpreadFrac,MaxAllowedSpreadFrac,AvgSpreadFrac," +
                "TotalBidVol,TotalAskVol,TotalVol," +
                "UsedBookObi,GoodSpread,LiftingAsk,HittingBid," +
                "Bid,Ask,BestBidSize,BestAskSize,LiquidityTier," +
                // TradeAlert snapshot:
                "Open,High,Low,Close,Volume,RSI,ATR,RVOL,EmaMid,EmaShort,UpperVWAP,LowerVWAP,VWAP," +
                "Message";

            string line = string.Format(ci,
                "{0},{1},{2},{3},{4},{5}," +
                "{6:0.####},{7:0.####},{8:0.####}," +
                "{9:0.####},{10:0.####},{11:0.####}," +
                "{12},{13},{14}," +
                "{15},{16},{17},{18}," +
                "{19},{20},{21},{22},{23}," +
                // TradeAlert fields:
                "{24:0.####},{25:0.####},{26:0.####},{27:0.####},{28},{29:0.####},{30:0.####},{31:0.####},{32:0.####},{33:0.####},{34:0.####},{35:0.####},{36}," +
                "\"{37}\"",
                nowEst.ToString("O"),          // 0  TimeNowEst (ISO)
                alertTimeRaw,                  // 1  AlertTimeRaw (as received)
                symbol,                        // 2
                side,                          // 3
                res.Passed,                    // 4
                obBias,                        // 5
                obi,                           // 6
                thrAdj,                        // 7
                thrBase,                       // 8
                topSpreadFrac,                 // 9  FRACTION
                maxAllowedFrac,                // 10 FRACTION
                avgSpreadFrac,                 // 11 FRACTION
                totalBid?.ToString(ci) ?? "",  // 12
                totalAsk?.ToString(ci) ?? "",  // 13
                totalVol?.ToString(ci) ?? "",  // 14
                usedBook,                      // 15
                goodSpr,                       // 16
                liftAsk,                       // 17
                hitBid,                        // 18
                bboBid?.ToString(ci) ?? "",    // 19
                bboAsk?.ToString(ci) ?? "",    // 20
                bidSz?.ToString(ci) ?? "",     // 21
                askSz?.ToString(ci) ?? "",     // 22
                tierStr,                       // 23
                                               // TradeAlert snapshot (floats with invariant culture)
                alert.Open,                    // 24
                alert.High,                    // 25
                alert.Low,                     // 26
                alert.Close,                   // 27
                alert.Volume,                  // 28
                alert.RSI,                     // 29
                alert.ATR,                     // 30
                alert.RVOL,                    // 31
                alert.EmaMid,                  // 32
                alert.EmaShort,                // 33
                alert.UpperVWAP,               // 34
                alert.LowerVWAP,               // 35
                alert.VWAP.ToString(ci) ?? "",// 36 (nullable)
                msg                            // 37
            );

            lock (gate)
            {
                bool writeHeader = !File.Exists(filePath);
                using var fs = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.Read);
                using var sw = new StreamWriter(fs, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

                if (writeHeader) sw.WriteLine(Header);
                sw.WriteLine(line);
            }

            logger.Info($"Complete Log Entry Eval for: {symbol}, Side: {side}, " +
                $"Close: {alert.Close}, Open:{alert.Open}, High: {alert.High}, Low: {alert.Low}, " +
                $"EmaShort: {alert.EmaShort}, EmaMid: {alert.EmaMid}, HCLOV: {alert.HCLOV}, VWAP: {alert.VWAP}, " +
                $"LowerVWAP: {alert.LowerVWAP}, UpperVWAP: {alert.UpperVWAP}, " +
                $"Detail: \n{res}");
        }
    }
}
