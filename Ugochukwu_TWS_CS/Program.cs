using DocumentFormat.OpenXml.Office2016.Drawing.ChartDrawing;
using log4net;
using log4net.Config;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.ML;
using Microsoft.Win32;
using ScalpingMlLabeler.Data;
using System.Configuration;
using System.Reflection;
using Ugochukwu_TWS_CS.BackTest;
using Ugochukwu_TWS_CS.BackTest.Ugochukwu_TWS_CS.BackTest;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using Ugochukwu_TWS_CS.IbkrData;
using Ugochukwu_TWS_CS.ML.Options;
using Ugochukwu_TWS_CS.ML.Services;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.Services;
using Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr;
using Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr.VwapEval;
using Ugochukwu_TWS_CS.TradeHandler.OrderManager;

// log4net
[assembly: XmlConfigurator(ConfigFile = "log4net.config", Watch = true)]

var builder = WebApplication.CreateBuilder(args);

// ---- Logging & Swagger ----
var logRepository = LogManager.GetRepository(Assembly.GetEntryAssembly());
XmlConfigurator.Configure(logRepository, new FileInfo("log4net.config"));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

//builder.Services.AddMemoryCache();

// ---- EF Core ----
var dbConnectionString = builder.Configuration.GetConnectionString("TradingDb")
    ?? "Server=.;Database=TradingDb;Trusted_Connection=True;TrustServerCertificate=True";
builder.Services.AddDbContext<TradingDbContext>(opt => opt.UseSqlServer(dbConnectionString));

// ---- Core Stores/Trackers ----
builder.Services.AddSingleton<OrderStore>();
builder.Services.AddSingleton<PositionStore>();
builder.Services.AddSingleton<PnLTracker>();
builder.Services.AddSingleton<DatabaseInitializer>();
builder.Services.AddSingleton<ExecutionTracker>();

// ---- Market/VWAP/Depth infra ----
builder.Services.AddSingleton<VwapTracker>();
builder.Services.AddSingleton<IBboCache, BboCache>();
builder.Services.AddSingleton<L2UpdateCache>();
builder.Services.AddSingleton<IL2TopOfBook>(sp => sp.GetRequiredService<L2UpdateCache>());
builder.Services.AddSingleton<BboResolver>();
builder.Services.AddSingleton<TrendStateCache>();
builder.Services.AddSingleton<MarketDataIdGen>();



// ---- Spread calculators ----
builder.Services.AddSingleton<TopOfBookSpreadCalculator>();
builder.Services.AddSingleton<AverageSpreadCalculator>();
builder.Services.AddSingleton<SpreadService>();

// ---- Background writers (queues + hosted workers) ----
builder.Services.AddSingleton<IHistoricalDataQueue, HistoricalDataQueue>();
builder.Services.AddHostedService<HistoricalDataWriterService>();

builder.Services.AddSingleton<ITickPriceQueue, TickPriceQueue>();
builder.Services.AddHostedService<TickPriceWriterService>();

builder.Services.AddSingleton<ITrailAuditQueue>(_ => new TrailAuditQueue(capacity: 10000));
builder.Services.AddHostedService<TrailAuditWorker>();

// ---- Signal writer (shared instance for producer + hosted consumer) ----
builder.Services.AddSingleton<SignalDbWriter>();
builder.Services.AddSingleton<ISignalDbWriter>(sp => sp.GetRequiredService<SignalDbWriter>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<SignalDbWriter>());

// ---- Order Id provider ----
builder.Services.AddSingleton<IOrderIdProvider>(_ => new OrderIdProvider(0));

// ---- Exit pipeline (scoped runtime state) ----
builder.Services.AddScoped<ExitOrderPlacementManager>();
builder.Services.AddScoped<UnfilledExitOrderHandler>();  // scoped per work item
builder.Services.AddScoped<UnfilledEntryOrderHandler>();
builder.Services.AddScoped<ExitOrderManager>();

// ---- Exit helpers ----
builder.Services.AddSingleton<ExitTrendAnalyzer>();
builder.Services.AddSingleton<StopLossManager>();
builder.Services.AddSingleton<TrailingTakeProfitManager>(sp =>
{
    var sl = sp.GetRequiredService<StopLossManager>();
    return new TrailingTakeProfitManager(sl);
});
builder.Services.AddSingleton<TakeProfitService>();

// ---- IBKR service as hosted singleton ----
builder.Services.AddSingleton<IbkrService>();
builder.Services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<IbkrService>());

// ---- VWAP pattern evaluators ----
builder.Services.AddSingleton<ILongVwapPatternEvaluator, LongVwapPatternEvaluator>();
builder.Services.AddSingleton<IShortVwapPatternEvaluator, ShortVwapPatternEvaluator>();

// ---- Entry signal stack ----
//builder.Services.AddSingleton<L2_EntrySignalConfig>();
builder.Services.AddSingleton<EntrySignalEvaluator>();
builder.Services.AddSingleton<EntrySignalManager>();

// ---- L2 subscription rotation + periodic sync (hosted) ----
builder.Services.AddHostedService<L2MarketDataSubscriptionService>();
builder.Services.AddHostedService<PeriodicRunnerService>();

// ---- Work queue + handler ----
builder.Services.AddSingleton<ISymbolWorkQueueManager, SymbolWorkQueueManager>();
builder.Services.AddScoped<ISymbolEvaluator, IbkrWorkItemHandler>();

// ---- Alert pipeline (building TradeAlert from realtime bars) ----
builder.Services.AddSingleton<EtClock>();
builder.Services.AddSingleton<AlertPipeline>();
builder.Services.AddSingleton<AnchoredVwapCalculator>();
builder.Services.AddSingleton<IndicatorEngine>();
builder.Services.AddSingleton<BarAggregator>();
builder.Services.AddSingleton<MinuteAlertOrchestrator>();

// On every restart, this service runs once, warms, and exits.
// Next BuildAlert runs with correct VWAP/EMA/RSI/ATR/RVOL.
builder.Services.AddHostedService<IndicatorWarmupService>();




/// Get history bars from IBKR -- ML Labeller Run Services
#region ================= Get history bars from IBKR -- One time Run Services ====================================================

// config
builder.Services.Configure<BarSourceOptions>(builder.Configuration.GetSection("BarSource"));
builder.Services.Configure<LabelingOptions>(builder.Configuration.GetSection("Labeling"));

// data source
builder.Services.AddSingleton<ISqlBarSource, SqlBarSource>(); // your Dapper view reader

// L2 evaluator (choose ONE)
builder.Services.AddSingleton<IEntryL2Evaluator, EntryL2EvaluatorAdapter>();
// OR: builder.Services.AddSingleton<IEntryL2Evaluator, MinimalL2EvaluatorOffline>();


// rule facade & job
builder.Services.AddSingleton<IOfflineRuleFacade, OfflineRuleFacade>();
builder.Services.AddScoped<LabelingJob>();

// Configuration used for VWap Patterns Evaluation
builder.Services.Configure<PatternQualityOptions>(builder.Configuration.GetSection("PatternQuality"));

//// ML Model -- Register PredictionEnginePool + options
//builder.Services.Configure<ModelScoringOptions>(builder.Configuration.GetSection("ModelScoring"));

//var modelPath = builder.Configuration["ModelScoring:ModelPath"] 
//    ?? "ml_artifacts/models/scalper_lgbm_multiclass.zip";

//builder.Services
//    .AddPredictionEnginePool<Ugochukwu_TWS_CS.ML.Training.Models.LabelRow,
//                              Ugochukwu_TWS_CS.ML.Training.Models.Prediction>()
//    .FromFile(modelName: "ScalperModel", filePath: modelPath, watchForChanges: true);

//// ML scorer service (DI)
//builder.Services.AddSingleton<IMlScorer, MlScorer>();

// ---- ML Model path resolution ----
builder.Services.Configure<ModelScoringOptions>(builder.Configuration.GetSection("ModelScoring"));

var relModelPath = builder.Configuration["ModelScoring:ModelPath"] ?? "ml_artifacts/models/scalper_lgbm_multiclass.zip";

// 1) Primary: under the web app's content root (copied on build)
var primary = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, relModelPath));

// 2) Fallback: solution-level shared artifact (..\ml_artifacts\models\...)
var fallback = Path.GetFullPath(Path.Combine(
    builder.Environment.ContentRootPath, "..", "ml_artifacts", "models",
    Path.GetFileName(relModelPath)));

string modelPathToUse = File.Exists(primary) ? primary
                    : File.Exists(fallback) ? fallback
                    : throw new FileNotFoundException(
                        $"ML model not found. Looked for:\n  {primary}\n  {fallback}\n" +
                        $"Set 'ModelScoring:ModelPath' or ensure the file is copied to the web output."
                     );

// ---- PredictionEnginePool registration ----
builder.Services
    .AddPredictionEnginePool<
        Ugochukwu_TWS_CS.ML.Training.Models.LabelRow,
        Ugochukwu_TWS_CS.ML.Training.Models.Prediction>()
    .FromFile(
        modelName: "ScalperModel",
        filePath: modelPathToUse,
        watchForChanges: true);

// ---- ML scorer service ----
builder.Services.AddSingleton<IMlScorer, MlScorer>();


// Add the new one-shot ingest service: get history bars from IBKR
//builder.Services.AddHostedService<IbkrHistoryIngestService>();


// One Time Service to write HLOVC downloaded from IBKR to Stating table 
//builder.Services.Configure<IbkrHistoryOptions>(builder.Configuration.GetSection("IbkrHistory"));
//builder.Services.Configure<SqlIngestOptions>(builder.Configuration.GetSection("SqlIngest"));
//builder.Services.Configure<SqlIngestOptions>(o =>
//{
//    o.ConnectionString = builder.Configuration.GetConnectionString("TradingDb");
//    o.DestinationTable = "dbo.IBKR_HistoricalBars_Staging";
//});

//// register one - shot backfill
//builder.Services.Configure<HistoricalIndicatorOptions>(builder.Configuration.GetSection("HistoricalIndicatorOptions"));
//builder.Services.AddHostedService<HistoricalIndicatorBackfillService>(); 

#endregion =======================================================================================================================



// ---- Build app ----
var app = builder.Build();

// Basic health
app.MapGet("/ping", () => "pong");

// Swagger in Dev
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();