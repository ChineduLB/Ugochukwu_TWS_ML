using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Ugochukwu_TWS_CS.ML.Training.Models;

namespace Ugochukwu_TWS_CS.ML.Training.Data
{
    public static class SqlLoader
    {
        public static List<LabelRow> LoadRows(string connStr, string viewName, string? split)
        {
            const string sql = @"
SELECT *
FROM   {0}
WHERE  (@split IS NULL OR Split = @split);";

            var query = string.Format(sql, viewName);

            using var conn = new SqlConnection(connStr);
            return conn.Query<LabelRow>(query, new { split }).ToList();
        }
    }
}
