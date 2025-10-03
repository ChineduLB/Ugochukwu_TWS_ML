// See https://aka.ms/new-console-template for more information


using Ugochukwu_TWS_CS.BackTest;
using Ugochukwu_TWS_CS.Tests.Console.DbTests;

//Console.WriteLine("Hello, World!");
//using System;
//using Ugochukwu_TWS_CS.Services; // SignalDbWriter
//using static Ugochukwu_TWS_CS.Tests.Console.DbTests.SignalDbRehydrator;

//const string DbConn = "Server=LBLENOVOLEGION;Database=TradingDb;Trusted_Connection=True;TrustServerCertificate=True";

//var writer = new SignalDbWriter(new DummyScopeFactory()); // ctor satisfied; background not running

//int count = 0;
//foreach (var row in SignalDbRehydrator.LoadAll(DbConn))
//{
//    // choose side arbitrarily or from your own heuristics (e.g., row.Result.BboEval.Passed -> LONG)
//    var side = "LONG";
//    // BREAKPOINT HERE to step into WriteIfPassed/MapToEntity
//    var ok = writer.WriteIfPassed(side, row.Symbol, row.Alert, row.Result);
//    count++;
//    if (count % 1000 == 0) Console.WriteLine($"Processed {count} rows...");
//}

dummySignalDbWriter.TestSignalDbWriter();

Console.ReadLine();

