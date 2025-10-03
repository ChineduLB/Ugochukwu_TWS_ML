using Microsoft.Extensions.Configuration;
using Ugochukwu_TWS_CS.ML.Training.Training;

var cfg = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: false)
    .AddEnvironmentVariables()
    .Build();

var connStr = cfg.GetConnectionString("TradingDb")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:TradingDb");

var tc = new Trainer.TrainConfig
{
    SqlView = cfg["Training:SqlView"] ?? "dbo.vw_ML_Train",
    OutputModelPath = cfg["Training:OutputModelPath"] ?? "../ml_artifacts/models/scalper_lgbm_multiclass.zip",
    Seed = int.TryParse(cfg["Training:Seed"], out var s) ? s : 2025,
    UseSplitColumns = bool.TryParse(cfg["Training:UseSplitColumns"], out var us) ? us : true,
    TrainSplit = cfg["Training:TrainSplit"] ?? "train",
    ValSplit = cfg["Training:ValSplit"] ?? "val",
    TestSplit = cfg["Training:TestSplit"] ?? "test",
    Iterations = int.TryParse(cfg["Training:Iterations"], out var it) ? it : 500,
    LearningRate = double.TryParse(cfg["Training:LearningRate"], out var lr) ? lr : 0.05
};

void Log(string m) => Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {m}");
Trainer.Run(connStr, tc, Log);
