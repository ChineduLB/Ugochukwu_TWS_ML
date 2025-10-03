using System.Data;
using Microsoft.Data.SqlClient;
using Ugochukwu_TWS_CS.Model;        // TradeAlert, constants, etc.
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;
using Ugochukwu_TWS_CS.Services;     // CombinedSignalResult, EvalResult, OrderBookImbalanceResult, BboValidationDetail


namespace Ugochukwu_TWS_CS.Tests.Console.DbTests
{

    // SignalDbRehydrator.cs (Test project)
    // Requires: Microsoft.Data.SqlClient (NuGet)
    public static class SignalDbRehydrator
    {
        public sealed class Rehydrated
        {
            public string Symbol { get; init; } = "";
            public TradeAlert Alert { get; init; } = default!;
            public CombinedSignalResult Result { get; init; } = default!;
        }

        /// <summary>
        /// Streams ALL rows from dbo.StockTradeEntryDetails, oldest to newest.
        /// </summary>
        public static IEnumerable<Rehydrated> LoadAll(string connectionString)
        {
            const string sql = DbStrings.StockTradeEntryDetailSql_All;

            using var con = new SqlConnection(connectionString);
            using var cmd = new SqlCommand(sql, con);
            con.Open();

            using var r = cmd.ExecuteReader();
            while (r.Read())
                yield return MapRow(r);
        }

        /// <summary>
        /// Loads the most recent row for a given symbol from dbo.StockTradeEntryDetails.
        /// </summary>
        public static Rehydrated LoadLatest(string connectionString, string symbol)
        {

            const string sql = DbStrings.StockTradeEntryDetailSql_Latest;
            using var con = new SqlConnection(connectionString);
            using var cmd = new SqlCommand(sql, con);
            cmd.Parameters.Add(new SqlParameter("@sym", SqlDbType.NVarChar, 64) { Value = symbol });

            con.Open();
            using var r = cmd.ExecuteReader(CommandBehavior.SingleRow);
            if (!r.Read())
                throw new InvalidOperationException($"No rows found in dbo.StockTradeEntryDetails for symbol '{symbol}'.");

            return MapRow(r);
        }

        // ----------------- Internal mapping & helpers -----------------

        private static Rehydrated MapRow(IDataRecord r)
        {
            var alert = new TradeAlert();
            alert.Ticker = GetString(r, "Symbol");
            alert.Symbol = alert.Ticker;
            alert.Time = GetString(r, "AlertTime");

            alert.LastTradedPrice = GetDouble(r, "LastTradePrice");
            alert.Close = GetDouble(r, "Close");
            alert.Open = GetDouble(r, "Open");
            alert.High = GetDouble(r, "High");
            alert.Low = GetDouble(r, "Low");
            alert.Volume = GetDouble(r, "Volume");
            alert.VWAP = GetDouble(r, "VWAP");
            alert.LowerVWAP = GetDouble(r, "LowerVWAP");
            alert.UpperVWAP = GetDouble(r, "UpperVWAP");
            alert.RSI = GetDouble(r, "RSI");
            alert.RVOL = GetDouble(r, "RVOL");
            alert.ATR = GetDouble(r, "ATR");
            alert.EmaShort = GetDouble(r, "EmaShort");
            alert.EmaMid = GetDouble(r, "EmaMid");


            // OBI
            var obiDetail = new OrderBookImbalanceResult();
            obiDetail.Imbalance = GetDouble(r, "ObiImbalance");
            obiDetail.BaseObiThreshold = GetDouble(r, "ObiBaseThreshold");
            obiDetail.AdjustedObiThreshold = GetDouble(r, "ObiAdjThreshold");
            obiDetail.TotalBidVolume = GetDouble(r, "TotalBidVolume");
            obiDetail.TotalAskVolume = GetDouble(r, "TotalAskVolume");
            obiDetail.TotalVolume = GetDouble(r, "TotalBidVolume") + GetDouble(r, "TotalAskVolume");
            obiDetail.Timestamp = TimeHelper.ParseEastern(alert.Time);
            obiDetail.OrderBookBias = GetString(r, "OrderBookBias");
            obiDetail.LiquidityTier = ParseLiquidityTier(GetString(r, "LiquidityTier"));
            var obiMsg = (GetString(r, "ObiMessage") ?? "").Trim();
            var obiEval = new EvalResult(!obiMsg.Equals("none", StringComparison.OrdinalIgnoreCase),
                                         string.IsNullOrWhiteSpace(obiMsg) ? "OBI" : obiMsg);

            // BBO
            var bboMsg = (GetString(r, "BboMessage") ?? "").Trim();
            var bboDetail = new BboValidationDetail();
            bboDetail.LiquidityTier = obiDetail.LiquidityTier;
            bboDetail.BestBidSize = (decimal)GetDouble(r, "BestBidSize");
            bboDetail.BestAskSize = (decimal)GetDouble(r, "BestAskSize");
            bboDetail.Bid = GetDouble(r, "BestBidPrice");
            bboDetail.Ask = GetDouble(r, "BestAskPrice");
            bboDetail.Tick = GetDouble(r, "Tick");
            bboDetail.SpreadPct = GetDouble(r, "SpreadPct");
            bboDetail.GoodSpread = GetBool(r, "GoodSpread");
            bboDetail.LiftingAsk = GetBool(r, "LiftingAsk");
            bboDetail.HittingBid = GetBool(r, "HittingBid");
            bboDetail.Symbol = alert.Symbol;
            bboDetail.EvalPassed = !bboMsg.Equals("none", StringComparison.OrdinalIgnoreCase);

            var bboEval = new EvalResult(bboDetail.EvalPassed, string.IsNullOrWhiteSpace(bboMsg) ? "BBO" : bboMsg);

            var res = new CombinedSignalResult(alert.Symbol);
            res.Passed = true;                      // persisted rows exist only when writer passed
            res.Message = "Rehydrated from DB";
            res.ObiDetail = obiDetail;
            res.ObiEval = obiEval;
            res.BboDetail = bboDetail;
            res.BboEval = bboEval;

            return new Rehydrated { Symbol = alert.Symbol, Alert = alert, Result = res };
        }

        private static LiquidityTier ParseLiquidityTier(string s)
            => Enum.TryParse<LiquidityTier>(s, true, out var v) ? v : LiquidityTier.Medium;

        private static string GetString(IDataRecord r, string name)
        {
            var i = r.GetOrdinal(name);
            return r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i)) ?? "";
        }

        private static DateTime GetDateTime(IDataRecord r, string name)
        {
            var i = r.GetOrdinal(name);
            return r.IsDBNull(i) ? DateTime.MinValue : r.GetDateTime(i);
        }

        private static double GetDouble(IDataRecord r, string name)
        {
            var i = r.GetOrdinal(name);
            if (r.IsDBNull(i)) return 0d;
            var t = r.GetFieldType(i);

            if (t == typeof(double)) return r.GetDouble(i);
            if (t == typeof(float)) return r.GetFloat(i);
            if (t == typeof(decimal)) return Convert.ToDouble(r.GetDecimal(i));
            if (t == typeof(long)) return r.GetInt64(i);
            if (t == typeof(int)) return r.GetInt32(i);
            if (t == typeof(short)) return r.GetInt16(i);

            if (double.TryParse(Convert.ToString(r.GetValue(i)), out var d)) return d;
            return 0d;
        }

        private static bool GetBool(IDataRecord r, string name)
        {
            var s = GetString(r, name);
            if (bool.TryParse(s, out var b)) return b;
            if (int.TryParse(s, out var i)) return i != 0;
            return false;
        }
    }



}
