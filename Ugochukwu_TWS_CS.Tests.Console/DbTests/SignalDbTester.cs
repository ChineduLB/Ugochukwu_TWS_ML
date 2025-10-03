using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ugochukwu_TWS_CS.IbkrData; // TradingDbContext
using Ugochukwu_TWS_CS.BackTest;

namespace Ugochukwu_TWS_CS.Tests.Console.DbTests
{

    /// <summary>
    /// This lets you debug the enqueuing path only. 
    /// Since the background loop isn’t running (and the scope is dummy), 
    /// nothing is written back to the DB—safe for prod data.
    /// </summary>
    internal class dummySignalDbWriter
    {
        public static void TestSignalDbWriter()
        {
            const string DbConn = "Server=LBLENOVOLEGION;Database=TradingDb;Trusted_Connection=True;TrustServerCertificate=True";

            var writer = new SignalDbWriter(new DummyScopeFactory()); // ctor satisfied; background not running

            int count = 0;
            foreach (var row in SignalDbRehydrator.LoadAll(DbConn))
            {
                // choose side arbitrarily or from your own heuristics (e.g., row.Result.BboEval.Passed -> LONG)
                var side = "LONG";
                // BREAKPOINT HERE to step into WriteIfPassed/MapToEntity
                var ok = writer.WriteIfPassed(side, row.Symbol, row.Alert, row.Result);
                count++;
                if (count % 1000 == 0) 
                    System.Console.WriteLine($"Processed {count} rows...");
            }

            System.Console.WriteLine($"Processed total: {count} rows. (No DB flush in hot-path mode.)");

        }
    }


    /// <summary>
    /// Use a Host in your test to wire EF + logging + hosted service:
    /// This will write duplicates into StockTradeEntryDetail db
    /// Consider running against a scratch DB or add a WHERE clause to limit rows in LoadAll
    /// </summary>
    public class FullIntegrationWriter
    {
        public static async void TestSignalDbWriter()
        {
            const string DbConn = "Server=LBLENOVOLEGION;Database=TradingDb;Trusted_Connection=True;TrustServerCertificate=True";

            using IHost host = Host.CreateDefaultBuilder()
                .ConfigureLogging(b => b.ClearProviders().AddConsole())
                .ConfigureServices(services =>
                {
                    // EF DbContext used by SignalDbWriter flush
                    services.AddDbContext<TradingDbContext>(opt => opt.UseSqlServer(DbConn));

                    // SignalDbWriter as hosted service so its ExecuteAsync runs
                    services.AddSingleton<SignalDbWriter>();
                    services.AddSingleton<ISignalDbWriter>(sp => sp.GetRequiredService<SignalDbWriter>());
                    services.AddHostedService(sp => sp.GetRequiredService<SignalDbWriter>());

                    // If SignalDbWriter depends on anything else via scope factory,
                    // register those services here as well so CreateScope() resolves them.
                })
                .Build();

            // Start background writer
            await host.StartAsync();

            var writer = host.Services.GetRequiredService<SignalDbWriter>();

            int count = 0;
            foreach (var row in SignalDbRehydrator.LoadAll(DbConn))
            {
                var side = "LONG"; // or infer your own way
                                   // BREAKPOINT HERE to step into WriteIfPassed/MapToEntity
                var ok = writer.WriteIfPassed(side, row.Symbol, row.Alert, row.Result);
                count++;
                if (count % 1000 == 0) System.Console.WriteLine($"Enqueued {count} rows...");
            }

            // give the writer time to flush the channel
            await Task.Delay(1500);

            // Stop background writer (it will do a final flush in finally{})
            await host.StopAsync();

            System.Console.WriteLine($"Completed enqueue: {count} rows.");
        }
    }
}
