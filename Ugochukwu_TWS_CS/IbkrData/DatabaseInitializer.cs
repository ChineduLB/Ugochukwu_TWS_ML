using Microsoft.Data.SqlClient;

namespace Ugochukwu_TWS_CS.IbkrData
{
    public class DatabaseInitializer
    {
        //private readonly string _connectionString = "Server=LBLENOVOLEGION;Database=master;Trusted_Connection=True;TrustServerCertificate=True";

        public void EnsureDatabaseAndTable()
        {
            using var connection = new SqlConnection(Model.Constants.DbConnectionString);
            connection.Open();

            // Check and create TradingDb if not exists
            var createDbCommand = new SqlCommand(@"
            IF DB_ID('TradingDb') IS NULL
                CREATE DATABASE TradingDb;", connection);
            createDbCommand.ExecuteNonQuery();

            // Now switch to TradingDb
            connection.ChangeDatabase("TradingDb");

            // Check and create ClosedTrades table if not exists
            var createTableCommand = new SqlCommand(@"
            IF NOT EXISTS (
                SELECT * FROM INFORMATION_SCHEMA.TABLES 
                WHERE TABLE_NAME = 'ClosedTrades'
            )
            CREATE TABLE ClosedTrades (
                Id INT IDENTITY(1,1) PRIMARY KEY,
                Timestamp DATETIME NOT NULL,
                Symbol NVARCHAR(50) NOT NULL,
                Side NVARCHAR(10) NOT NULL,
                Quantity FLOAT NOT NULL,
                Price FLOAT NOT NULL,
                RealizedPnL FLOAT NOT NULL,
                IbkrRealizedPnL FLOAT NOT NULL,
                ExecId NVARCHAR(50) NOT NULL,
                Commission FLOAT NOT NULL
            );", connection);
            createTableCommand.ExecuteNonQuery();
        }
    }
}
