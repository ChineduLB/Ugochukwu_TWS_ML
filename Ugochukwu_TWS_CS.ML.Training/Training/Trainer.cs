using Microsoft.ML;
using Microsoft.ML.Trainers.LightGbm;
using Ugochukwu_TWS_CS.ML.Training.Models;

namespace Ugochukwu_TWS_CS.ML.Training.Training
{
    public static class Trainer
    {
        public sealed class TrainConfig
        {
            public string SqlView { get; init; } = "dbo.vw_ML_Train";
            public string OutputModelPath { get; init; } = "../ml_artifacts/models/scalper_lgbm_multiclass.zip";
            public int Seed { get; init; } = 2025;
            public bool UseSplitColumns { get; init; } = true;
            public string TrainSplit { get; init; } = "train";
            public string ValSplit { get; init; } = "val";
            public string TestSplit { get; init; } = "test";
            public int Iterations { get; init; } = 500;
            public double LearningRate { get; init; } = 0.05;
        }

        public static void Run(string connStr, TrainConfig cfg, Action<string> log)
        {
            var ml = new MLContext(seed: cfg.Seed);

            // --- Load data ---
            log("Loading data…");

            List<LabelRow> trainRows, valRows, testRows;

            if (cfg.UseSplitColumns)
            {
                trainRows = Data.SqlLoader.LoadRows(connStr, cfg.SqlView, cfg.TrainSplit);
                valRows = Data.SqlLoader.LoadRows(connStr, cfg.SqlView, cfg.ValSplit);
                testRows = Data.SqlLoader.LoadRows(connStr, cfg.SqlView, cfg.TestSplit);
            }
            else
            {
                // No explicit splits: use all rows; ML.NET can split internally if desired.
                trainRows = Data.SqlLoader.LoadRows(connStr, cfg.SqlView, null);
                valRows = new();
                testRows = new();
            }

            var trainDv = ml.Data.LoadFromEnumerable(trainRows);
            var testDv = testRows.Count > 0 ? ml.Data.LoadFromEnumerable(testRows) : null;

            // --- Pipeline ---
            var cat = ml.Transforms.Categorical.OneHotEncoding(new[]
            {
                new Microsoft.ML.InputOutputColumnPair("RuleNameOneHot", "RuleName"),
                new Microsoft.ML.InputOutputColumnPair("SymbolOneHot", "Symbol")
            });

            var features = ml.Transforms.Concatenate("Features",
                "RuleNameOneHot", "SymbolOneHot",
                "VWAP", "UpperVwap", "LowerVwap", "EmaShort", "EmaMid", "RSI", "ATR", "RVOL",
                "HasBbo", "RealSpreadFraction", "SpreadFraction_Final", "ObiBias1", "ObiImbalance",
                "LastTradedPrice", "MinutesSinceOpen")
                .Append(ml.Transforms.ReplaceMissingValues("Features",
                        replacementMode: Microsoft.ML.Transforms.MissingValueReplacingEstimator.ReplacementMode.Mean));

            // Map numeric label (0/1/2) -> Key (required by LightGBM multiclass)
            var labelKey = ml.Transforms.Conversion.MapValueToKey("Label", nameof(LabelRow.Label3));

            var lgbm = ml.MulticlassClassification.Trainers.LightGbm(
                new LightGbmMulticlassTrainer.Options
                {
                    FeatureColumnName = "Features",
                    LabelColumnName = "Label",
                    NumberOfIterations = cfg.Iterations,
                    LearningRate = cfg.LearningRate,
                })
                .Append(ml.Transforms.Conversion.MapKeyToValue("PredictedLabel"));

            var pipeline = cat.Append(features).Append(labelKey).Append(lgbm);

            // --- Train ---
            log("Training…");
            var model = pipeline.Fit(trainDv);

            // --- Evaluate ---
            if (testDv is not null)
            {
                var pred = model.Transform(testDv);
                var metrics = ml.MulticlassClassification.Evaluate(
                    pred,
                    labelColumnName: "Label",
                    scoreColumnName: "Score",
                    predictedLabelColumnName: "PredictedLabel");

                log($"Test: MicroAcc={metrics.MicroAccuracy:F4} MacroAcc={metrics.MacroAccuracy:F4} LogLoss={metrics.LogLoss:F4}");
            }
            else
            {
                log("No explicit test split — skipped evaluation.");
            }

            // --- Save ---
            //var outPath = cfg.OutputModelPath;
            //Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
            //ml.Model.Save(model, trainDv.Schema, outPath);
            //log($"Saved model → {outPath}");

            // Ugochukwu_TWS_CS.ML.Training: where you Save the model
            var solutionRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"..\..\..\.."));
            // ^ from training bin -> back to solution root

            var modelDir = Path.Combine(solutionRoot, "ml_artifacts", "models");
            Directory.CreateDirectory(modelDir);

            var modelPath = Path.Combine(modelDir, "scalper_lgbm_multiclass.zip");
            ml.Model.Save(model, trainDv.Schema, modelPath);
            Console.WriteLine($"Saved model -> {modelPath}");
        }
    }
}
