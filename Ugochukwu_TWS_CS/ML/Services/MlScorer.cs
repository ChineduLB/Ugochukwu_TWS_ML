using log4net;
using Microsoft.Extensions.ML;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using System.Diagnostics;
using Ugochukwu_TWS_CS.ML.Options;
using Ugochukwu_TWS_CS.ML.Training.Models;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.TradeHandler.EntryExitOrderMgr;

namespace Ugochukwu_TWS_CS.ML.Services
{
    public sealed class MlScorer : IMlScorer
    {
        private readonly PredictionEnginePool<LabelRow, Prediction> _pool;
        private readonly ModelScoringOptions _opt;
        private static readonly ILog logger = LogManager.GetLogger(typeof(MlScorer));

        // optional: capture model file hash once (if you want version stamping)
        private readonly string _modelVersionHash = "unknown";

        public MlScorer(PredictionEnginePool<LabelRow, Prediction> pool, IOptions<ModelScoringOptions> opt)
        {
            _pool = pool;
            _opt = opt.Value;

            try
            {
                var path = _opt.ModelPath ?? "ml_artifacts/models/scalper_lgbm_multiclass.zip";
                if (File.Exists(path))
                {
                    using var sha = System.Security.Cryptography.SHA256.Create();
                    using var fs = File.OpenRead(path);
                    var hash = sha.ComputeHash(fs);
                    _modelVersionHash = "sha256:" + BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
                }
            }
            catch { /* leave unknown */ }
        }

        public MlDecision Score(TradeAlert alert, string ruleName, bool isLongContext)
        {
            if (!_opt.EnableMlGate)
                return new MlDecision(true, 0, 0, 0, "ML disabled (pass-through)");

            var swTotal = Stopwatch.StartNew();
            var tInfer = Stopwatch.StartNew();

            // --- map features + predict
            var features = MlFeatureMapper.FromAlert(alert, ruleName);
            var pred = _pool.Predict("ScalperModel", features);

            tInfer.Stop();

            // --- read class probs in the same order the training emitted labels
            // Assumption (from earlier messages): index 0=Short, 1=NoTrade, 2=Long
            float pShort = pred.Score.Length > 0 ? pred.Score[0] : 0f;
            float pFlat = pred.Score.Length > 1 ? pred.Score[1] : 0f;
            float pLong = pred.Score.Length > 2 ? pred.Score[2] : 0f;

            // --- thresholds (from options)
            float minProb = isLongContext ? _opt.MinProbLong : _opt.MinProbShort;
            float margin = _opt.MarginVsOpposite;

            // --- final gating logic (kept identical to your previous code)
            bool pass = isLongContext
                ? (pLong >= minProb) && ((pLong - pShort) >= margin)
                : (pShort >= minProb) && ((pShort - pLong) >= margin);

            var detail = $"ML [{ruleName}] {alert.Symbol} | pShort={pShort:F2} pFlat={pFlat:F2} pLong={pLong:F2} " +
                         $"| min={minProb:F2} margin={margin:F2} | pass={pass} | CorrId={alert.CorrelationId}";

            // --- build structured JSON log (EST only)
            var nowEst = TimeHelper.EstNow;
            var runId = nowEst.ToString("yyyy-MM-dd-open");
            var chosenClass = (pLong >= pShort && pLong >= pFlat) ? "EnterLong"
                              : (pShort >= pLong && pShort >= pFlat) ? "EnterShort"
                              : "NoTrade";

            var bbo = alert.Bbo;
            var obi = alert.ObiSnapshot;

            var log = new MlInferenceLog
            {
                ts_est = nowEst.ToString("s"),
                env = "paper-live",
                run_id = runId,
                correlation_id = alert.CorrelationId, // fill in controller if you propagate one
                source = "MlScorer",

                symbol = alert.Symbol,
                rule = ruleName,
                is_long_context = isLongContext,

                bar_time_est = alert.BarTimeEt == default ? nowEst.ToString("s") : alert.BarTimeEt.ToString("s"),
                interval_sec = alert.Interval,

                price = alert.Price,
                open = alert.Open,
                high = alert.High,
                low = alert.Low,
                close = alert.Close,
                vwap = alert.VWAP,
                upper_vwap = alert.UpperVWAP,
                lower_vwap = alert.LowerVWAP,
                ema_short = alert.EmaShort,
                ema_mid = alert.EmaMid,
                rsi = alert.RSI,
                rvol = alert.RVOL,
                atr = alert.ATR,
                hclov = alert.HCLOV,

                bbo_has = bbo is not null && bbo.HasBid && bbo.HasAsk,
                bbo_bid = bbo?.Bid,
                bbo_ask = bbo?.Ask,
                bbo_bid_sz = bbo?.BidSize,
                bbo_ask_sz = bbo?.AskSize,
                bbo_spread = bbo?.Spread,
                bbo_spread_frac = bbo?.SpreadFraction,

                obi_has = obi is not null,
                obi_imbalance = obi?.Imbalance,
                obi_bias = obi?.OrderBookBias,
                obi_thr = obi?.AdjustedObiThreshold,

                model_name = "scalper_lgbm_multiclass",
                model_version = _modelVersionHash,
                feature_version = "v1.0.0",

                predicted_class = chosenClass,
                scores = new Dictionary<string, float>
                {
                    ["EnterShort"] = pShort,
                    ["NoTrade"] = pFlat,
                    ["EnterLong"] = pLong
                },
                thr_long = _opt.MinProbLong,
                thr_short = _opt.MinProbShort,
                margin_vs_opposite = _opt.MarginVsOpposite,

                final_decision = pass
                    ? (isLongContext ? "EnterLong" : "EnterShort")
                    : "NoTrade",
                final_reason = detail,

                latency_infer_ms = (int)tInfer.Elapsed.TotalMilliseconds,
                latency_total_ms = (int)swTotal.Elapsed.TotalMilliseconds
            };

            // emit as JSON line so it’s grep/SQL/ELK friendly
            logger.Info(JsonConvert.SerializeObject(log));

            return new MlDecision(pass, pShort, pFlat, pLong, detail);
        }
    }
}
