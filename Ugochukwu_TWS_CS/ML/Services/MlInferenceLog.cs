using System;
using System.Collections.Generic;

namespace Ugochukwu_TWS_CS.ML.Services
{
    internal sealed class MlInferenceLog
    {
        // meta
        public string ts_est { get; set; } = "";                 // ISO local EST time
        public string env { get; set; } = "paper-live";
        public string run_id { get; set; } = "";                 // e.g. 2025-10-02-open
        public string correlation_id { get; set; } = "";
        public string source { get; set; } = "MlScorer";

        // context
        public string symbol { get; set; } = "";
        public string rule { get; set; } = "";                   // ruleName
        public bool is_long_context { get; set; }

        public string bar_time_est { get; set; } = "";
        public int interval_sec { get; set; }

        // market state
        public double price { get; set; }
        public double open { get; set; }
        public double high { get; set; }
        public double low { get; set; }
        public double close { get; set; }
        public double vwap { get; set; }
        public double upper_vwap { get; set; }
        public double lower_vwap { get; set; }
        public double ema_short { get; set; }
        public double ema_mid { get; set; }
        public double rsi { get; set; }
        public double rvol { get; set; }
        public double atr { get; set; }
        public double hclov { get; set; }

        // bbo
        public bool bbo_has { get; set; }
        public double? bbo_bid { get; set; }
        public double? bbo_ask { get; set; }
        public decimal? bbo_bid_sz { get; set; }
        public decimal? bbo_ask_sz { get; set; }
        public double? bbo_spread { get; set; }
        public double? bbo_spread_frac { get; set; }

        // obi
        public bool obi_has { get; set; }
        public double? obi_imbalance { get; set; }
        public string? obi_bias { get; set; }
        public double? obi_thr { get; set; }

        // model
        public string model_name { get; set; } = "scalper_lgbm_multiclass";
        public string model_version { get; set; } = "unknown";
        public string feature_version { get; set; } = "v1.0.0";

        public string predicted_class { get; set; } = "";
        public Dictionary<string, float> scores { get; set; } = new();
        public float thr_long { get; set; }
        public float thr_short { get; set; }
        public float margin_vs_opposite { get; set; }

        public string final_decision { get; set; } = "";
        public string final_reason { get; set; } = "";

        // timings
        public int latency_infer_ms { get; set; }
        public int latency_total_ms { get; set; }
    }
}
