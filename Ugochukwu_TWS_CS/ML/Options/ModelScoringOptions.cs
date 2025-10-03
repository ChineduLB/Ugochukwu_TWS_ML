namespace Ugochukwu_TWS_CS.ML.Options
{
    public sealed class ModelScoringOptions
    {
        public string ModelPath { get; set; } = "ml_artifacts/models/scalper_lgbm_multiclass.zip";
        public float MinProbLong { get; set; } = 0.55f;
        public float MinProbShort { get; set; } = 0.55f;
        public float MarginVsOpposite { get; set; } = 0.08f;
        public bool EnableMlGate { get; set; } = true;
    }

}
