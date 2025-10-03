// DbLabelSink.cs  (drop-in)
using System.Data;
using System.Text;
using Microsoft.Data.SqlClient;

namespace Ugochukwu_TWS_CS.ML.Services
{
    public interface ILabelSink : IAsyncDisposable, IDisposable
    {
        Task WriteRowAsync(string symbol, DateTime barTime, string ruleName, bool isLong, bool didFire,
            double? vwap, double? upperVwap, double? lowerVwap, double? emaShort, double? emaMid, double? rsi, double? atr, double? rvol,
            bool hasBbo, double? realSpreadFrac, double spreadFinal, string? orderBookBias, double? obiImb,
            double? lastTradedPrice, short label, CancellationToken ct);

        Task FlushAsync(CancellationToken ct);
    }

    public sealed class DbLabelSink : ILabelSink
    {
        private readonly string _connStr;
        private readonly string _tableName;
        private readonly int _batchSize;
        private readonly DataTable _buffer;

        // Track keys in the current buffer to avoid duplicates before hitting SQL
        private readonly HashSet<(string Sym, DateTime T, string Rule)> _keysInBuffer =   new();

        public DbLabelSink(string connStr, string tableName = "dbo.ML_Labels", int batchSize = 10_000)
        {
            _connStr = connStr;
            _tableName = tableName;
            _batchSize = Math.Max(1000, batchSize);
            _buffer = BuildSchema();
        }

        private static DataTable BuildSchema()
        {
            var t = new DataTable();
            t.Columns.Add("Symbol", typeof(string));
            t.Columns.Add("BarTime", typeof(DateTime));
            t.Columns.Add("RuleName", typeof(string));
            t.Columns.Add("IsLong", typeof(bool));
            t.Columns.Add("DidFire", typeof(bool));
            t.Columns.Add("VWAP", typeof(double));
            t.Columns.Add("UpperVwap", typeof(double));
            t.Columns.Add("LowerVwap", typeof(double));
            t.Columns.Add("EmaShort", typeof(double));
            t.Columns.Add("EmaMid", typeof(double));
            t.Columns.Add("RSI", typeof(double));
            t.Columns.Add("ATR", typeof(double));
            t.Columns.Add("RVOL", typeof(double));
            t.Columns.Add("HasBbo", typeof(bool));
            t.Columns.Add("RealSpreadFraction", typeof(double));
            t.Columns.Add("SpreadFraction_Final", typeof(double));
            t.Columns.Add("OrderBookBias", typeof(string));
            t.Columns.Add("ObiImbalance", typeof(double));
            t.Columns.Add("LastTradedPrice", typeof(double));
            t.Columns.Add("Label", typeof(short));
            return t;
        }

        public async Task WriteRowAsync(
            string symbol, DateTime barTime, string ruleName, bool isLong, bool didFire,
            double? vwap, double? upperVwap, double? lowerVwap, double? emaShort, double? emaMid, double? rsi, double? atr, double? rvol,
            bool hasBbo, double? realSpreadFrac, double spreadFinal, string? orderBookBias, double? obiImb,
            double? lastTradedPrice, short label, CancellationToken ct)
        {
            // Dedup in memory
            var key = (symbol, barTime, ruleName);
            if (!_keysInBuffer.Add(key))
                return; // skip duplicate in the same batch

            var r = _buffer.NewRow();
            r["Symbol"] = symbol;
            r["BarTime"] = barTime;
            r["RuleName"] = ruleName;
            r["IsLong"] = isLong;
            r["DidFire"] = didFire;
            r["VWAP"] = (object?)vwap ?? DBNull.Value;
            r["UpperVwap"] = (object?)upperVwap ?? DBNull.Value;
            r["LowerVwap"] = (object?)lowerVwap ?? DBNull.Value;
            r["EmaShort"] = (object?)emaShort ?? DBNull.Value;
            r["EmaMid"] = (object?)emaMid ?? DBNull.Value;
            r["RSI"] = (object?)rsi ?? DBNull.Value;
            r["ATR"] = (object?)atr ?? DBNull.Value;
            r["RVOL"] = (object?)rvol ?? DBNull.Value;
            r["HasBbo"] = hasBbo;
            r["RealSpreadFraction"] = (object?)realSpreadFrac ?? DBNull.Value;
            r["SpreadFraction_Final"] = spreadFinal;
            r["OrderBookBias"] = (object?)orderBookBias ?? DBNull.Value;
            r["ObiImbalance"] = (object?)obiImb ?? DBNull.Value;
            r["LastTradedPrice"] = (object?)lastTradedPrice ?? DBNull.Value;
            r["Label"] = label;

            _buffer.Rows.Add(r);

            if (_buffer.Rows.Count >= _batchSize)
                await FlushAsync(ct);
        }

        public async Task FlushAsync(CancellationToken ct)
        {
            if (_buffer.Rows.Count == 0) return;

            await using var conn = new SqlConnection(_connStr);
            await conn.OpenAsync(ct);
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

            // 1) Staging table
            var createTempSql = @"
CREATE TABLE #ML_Labels_Staging
(
    Symbol               NVARCHAR(128)  NOT NULL,
    BarTime              DATETIME2(0)   NOT NULL,
    RuleName             NVARCHAR(128)  NOT NULL,
    IsLong               BIT            NOT NULL,
    DidFire              BIT            NOT NULL,
    VWAP                 FLOAT          NULL,
    UpperVwap            FLOAT          NULL,
    LowerVwap            FLOAT          NULL,
    EmaShort             FLOAT          NULL,
    EmaMid               FLOAT          NULL,
    RSI                  FLOAT          NULL,
    ATR                  FLOAT          NULL,
    RVOL                 FLOAT          NULL,
    HasBbo               BIT            NOT NULL,
    RealSpreadFraction   FLOAT          NULL,
    SpreadFraction_Final FLOAT          NOT NULL,
    OrderBookBias        NVARCHAR(64)   NULL,
    ObiImbalance         FLOAT          NULL,
    LastTradedPrice      FLOAT          NULL,
    Label                SMALLINT       NOT NULL
);
";
            using (var cmd = new SqlCommand(createTempSql, conn, tx))
            {
                cmd.CommandTimeout = 0;
                await cmd.ExecuteNonQueryAsync(ct);
            }

            // 2) Bulk copy buffer into staging
            using (var bulk = new SqlBulkCopy(conn, SqlBulkCopyOptions.CheckConstraints, tx))
            {
                bulk.DestinationTableName = "#ML_Labels_Staging";
                bulk.BatchSize = _batchSize;
                bulk.BulkCopyTimeout = 0;
                foreach (DataColumn c in _buffer.Columns)
                    bulk.ColumnMappings.Add(c.ColumnName, c.ColumnName);
                await bulk.WriteToServerAsync(_buffer, ct);
            }

            // 3) De-duplicate staging on PK
            var dedupSql = @"
;WITH d AS (
    SELECT *, ROW_NUMBER() OVER (
        PARTITION BY Symbol, BarTime, RuleName
        ORDER BY (SELECT 0)
    ) AS rn
    FROM #ML_Labels_Staging
)
DELETE FROM d WHERE rn > 1;
";
            using (var cmd = new SqlCommand(dedupSql, conn, tx))
            {
                cmd.CommandTimeout = 0;
                await cmd.ExecuteNonQueryAsync(ct);
            }

            // 4) Two-step UPSERT: UPDATE first, then INSERT WHERE NOT EXISTS (with HOLDLOCK)
            var updateSql = $@"
UPDATE T
SET
    T.IsLong = S.IsLong,
    T.DidFire = S.DidFire,
    T.VWAP = S.VWAP,
    T.UpperVwap = S.UpperVwap,
    T.LowerVwap = S.LowerVwap,
    T.EmaShort = S.EmaShort,
    T.EmaMid = S.EmaMid,
    T.RSI = S.RSI,
    T.ATR = S.ATR,
    T.RVOL = S.RVOL,
    T.HasBbo = S.HasBbo,
    T.RealSpreadFraction = S.RealSpreadFraction,
    T.SpreadFraction_Final = S.SpreadFraction_Final,
    T.OrderBookBias = S.OrderBookBias,
    T.ObiImbalance = S.ObiImbalance,
    T.LastTradedPrice = S.LastTradedPrice,
    T.Label = S.Label
FROM {_tableName} AS T
JOIN #ML_Labels_Staging AS S
  ON T.Symbol = S.Symbol AND T.BarTime = S.BarTime AND T.RuleName = S.RuleName;
";
            using (var cmd = new SqlCommand(updateSql, conn, tx))
            {
                cmd.CommandTimeout = 0;
                await cmd.ExecuteNonQueryAsync(ct);
            }

            var insertSql = $@"
INSERT INTO {_tableName}
(
    Symbol, BarTime, RuleName, IsLong, DidFire,
    VWAP, UpperVwap, LowerVwap, EmaShort, EmaMid, RSI, ATR, RVOL,
    HasBbo, RealSpreadFraction, SpreadFraction_Final, OrderBookBias, ObiImbalance,
    LastTradedPrice, Label
)
SELECT
    S.Symbol, S.BarTime, S.RuleName, S.IsLong, S.DidFire,
    S.VWAP, S.UpperVwap, S.LowerVwap, S.EmaShort, S.EmaMid, S.RSI, S.ATR, S.RVOL,
    S.HasBbo, S.RealSpreadFraction, S.SpreadFraction_Final, S.OrderBookBias, S.ObiImbalance,
    S.LastTradedPrice, S.Label
FROM #ML_Labels_Staging S WITH (HOLDLOCK)
WHERE NOT EXISTS (
    SELECT 1 FROM {_tableName} T WITH (HOLDLOCK)
    WHERE T.Symbol = S.Symbol AND T.BarTime = S.BarTime AND T.RuleName = S.RuleName
);
";
            using (var cmd = new SqlCommand(insertSql, conn, tx))
            {
                cmd.CommandTimeout = 0;
                await cmd.ExecuteNonQueryAsync(ct);
            }

            await tx.CommitAsync(ct);

            // Clear memory state
            _buffer.Clear();
            _keysInBuffer.Clear();
        }

        public async ValueTask DisposeAsync() { await Task.CompletedTask; }
        public void Dispose() { }
    }
}
