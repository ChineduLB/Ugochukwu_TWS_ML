using log4net;
using System.Collections.Concurrent;
using System.Globalization;
using Ugochukwu_TWS_CS.ibkr;
using Ugochukwu_TWS_CS.ibkr.L2MktDepth;
using static System.Runtime.InteropServices.JavaScript.JSType;
//using Ugochukwu_TWS_CS.TradeHandler;
//using Ugochukwu_TWS_CS.ibkr;

namespace Ugochukwu_TWS_CS.Model
{
    public enum PlaceOrderType
    {
        OpenShort,
        OpenLong,
        CloseShort,
        CloseLong,
        None
    }

    public enum VwapBand
    {
        Upper,
        Lower,
        VWap
    }

    public enum CandleType
    {
        Bullish,
        Bearish,
        None
    }
    public enum PositionType
    {
        Short,
        Long
    }

    public enum StopLossStrategy
    {
        StaticPercentage,
        ATRBased,
        HybridAtrWithCap
    }

    public enum TakeProfitStrategy
    {
        StaticPercentage,
        ATRBased,
        HybridAtrWithFloor
    }

    public enum TakeProfitExecutionStrategy
    {
        VWAP,
        ATR,
        Hybrid
    }

    public class EntryCrossingResult
    {
        public EntryCrossingResult(bool iscrossing, double level, string crossingdirection)
        {
            Iscrossing = iscrossing;
            Level = level;
            CrossingDirection = crossingdirection;


        }

        public bool Iscrossing { get; }
        public double Level { get; }

        public string CrossingDirection { get; }

    }

    public class State
    {
        public double EntryPrice;
        public double BestPrice;
        public double TrailPercent;
        public bool IsLong;
    }

    public enum StopOrderAction
    {
        None,
        PlaceStaticStopLoss,
        PlaceTrailingStop
    }

    public class StopLossDecision
    {
        public StopOrderAction Action { get; set; } = StopOrderAction.None;
        public double? StopPrice { get; set; }
        public double? TrailPercent { get; set; }
    }


    public static class Constants
    {
        private static ILog logger = LogManager.GetLogger(typeof(Constants));
        public static double MaxUnfilledOrderWaitTime = 3.0;

        public static double TakeProfitTrailPctg = 0.8;         // 0.8% Percentage for Trailing Once in Profit
        public static double TakeProfitTrailDecimal = 0.003;     // Decimal value for 0.3% Trailing Once in Profit

        //1:2 ratio 10% profit, 5% stoploss
        public static double StartTakeProfitDecimal = 0.02;      // 2% increase means trade is profitable
        public static double TakeProfitThresholdPctg = 2.0;      // 2% increase means trade is profitable
        public static double TradeEntryStopLossTrailPctg = 5;   // 5% initial Stop Loss Trail percentage for all new stock trades. 
        public static double TradeEntryStopLossDecimal = 0.05;  // Decimal Value for 5% initial Stop Loss Trail percentage
        public static double StopLimitOffset = 0.0005;          //.05% offset betweent Stop Price and Limit price
        public static double ModifyTrailPctForProfit = 0.4; // Once in profit, Modify Trail Pctg from 5% to 0.4%

        public static double MarketMovedAwayPctgDecimal = 0.02; // If Order is not filled and market moved away by 2%

        public static double Entry_ATR_Multiplier = 4.0;        // ATR Multiplier used for calculating EntryOrder Trail Prcentge 
        public static double Profit_ATR_Multiplier = 1.5;       // ATR Multiplier used for calculating Take Profit 

        public static double OrdersAndPositionsSyncInterval = 15; // Sync Open Orders and Held Positions every 15secons

        public const double ScalpTakeProfit = 4.0;

        public static double RsiOversoldThreshold = 30;
        public static double RsiOverboughtThreshold = 70;
        public static double RvolThreshold = 1.2;
        public static double HighRvolThreshold = 2.5;
        public static double VwapBufferPercent = 0.002;
        public static double BandTolerance = 0.01;
        public static double MinBodyRatio = 0.6;

        public const double TickThrottlerTimeSpan = 400;
        public const double ATR_ScalpingTreshold = 0.02;  // Only scalp if ATR(7) ≥ 0.02
        public const double OrdersAndPosThrottleTimeSpan = 10; // 10seconds

        public static double IbkrCommision = 2.5;
        public const string SELL = "SELL";
        public const string BUY = "BUY";
        public static string NEUTRAL = "NEUTRAL";
        public static string Bid = "Bid";
        public static string Ask = "Ask";
        public static string GTC = "GTC";
        public static string Filled = "Filled";
        public static string Submitted = "Submitted";
        public static string Cancelled = "Cancelled";
        public static string FOREX = "FOREX";
        public static string STK = "STK";
        public static string CRYPTO = "CRYPTO";
        public static string CASH = "CASH";
        public static string SMART = "SMART";
        public static string USD = "USD";
        public static string MKT_DATA = "MKTDATA";
        public const string LimitOrderType = "LMT";
        public const string StopLimitOrderType = "STP LMT";
        public const string TrailStopOrderType = "TRAIL";
        public const string MarketOrderType = "MKT";
        public const string AwaitingAcknowledgement = "AwaitingAcknowledgement";
        public const string PreSubmitted = "PreSubmitted";
        public static string BB_KELTNER_UPDATE = "BB-KELTNER UPDATE";
        public static string ATR_UPDATE = "ATR UPDATE";
        public static string ADX_UPDATE = "ADX UPDATE";
        public static string StopPrice = "StopPrice";
        public static string TrailAuxPrice = "TrailAuxPrice";
        public static string BearishCandle = "BearishCandle";
        public static string BullishCandle = "BullishCandle";
        public static string CROSSING_UP = "UP";
        public static string CROSSING_DOWN = "DOWN";

        public const string IBKR_LIVE = "IBKR_LIVE";
        public const string IBKR_PAPER = "IBKR_PAPER";
        public static List<string> IBKR_EXCHANGES = new List<string> { IBKR_PAPER, IBKR_LIVE };
        public static List<string> ACTIVE_STATUSES = new List<string> { "PendingSubmit", "PreSubmitted", "Submitted" };
        public static List<string> IN_ACTIVE_STATUSES = new List<string> { "PendingCancel", "Cancelled", "Filled" };
        public static List<string> CANCELLED_STATUSES = new List<string> { "PendingCancel", "Cancelled" };
        public static List<string> SUBMIT_STATUSES = new List<string> { "PendingSubmit", "PreSubmitted", "Submitted" };

        public static string CloseShort = "CloseShortPosition";
        public static string StartLongPosition = "StartLongPosition";
        public static string CloseLong = "CloseLongPosition";
        public static string StartShortPosition = "StartShortPosition";
        public static bool OutSideRegularTradingHours = false;

        // PersistentCounter File Path
        public static string MktDepthIdGenPath = @"C:\logs\MktDataIds\mkt_depth_id_gen.txt";
        public static string MktDataIdGenPath = @"C:\logs\MktDataIds\mkt_data_id_gen.txt";
        public static string RealTimeBarsIdGenPath = @"C:\logs\MktDataIds\realtime_bars_id_gen.txt";
        public static string BidAskMktDataIdGenPath = @"C:\logs\MktDataIds\bid_ask_id_gen.txt";
        public static string OneTimeHistoricalDataBarsIdGenPath = @"C:\logs\MktDataIds\one_time_hist_data_id_gen.txt";


        public static string ReqMarketDepth = "reqMarketDepth";
        public static string ReqMarketData = "reqMktData";
        public static string ReqRealTimeBars = "public static string";

        public static string MktDeptDataWriterPath = @"C:\logs\test\L2Depth.xlsx";

        public static string DbConnectionString = "Server=LBLENOVOLEGION;Database=TradingDb;Trusted_Connection=True;TrustServerCertificate=True";

        public static List<string> ShortTermInstruments
            = new List<string> { "RIOT", "MARA", "CVNA", "IQ", "LCID", "TFC", "FHN", "AI", "AFRM" };



        static IDictionary<string, string> IbkrForexTickerMap = new Dictionary<string, string>()
        {
            {"NZDUSD",    "NZD.USD" },
            {"EURUSD",    "EUR.USD" },
            {"NZDCAD",    "NZD.CAD" },
            {"EURCAD",    "EUR.CAD" },
            {"USDEUR",    "USD.EUR" },
            {"USDCAD",    "USD.CAD" },
            {"USDJPY",    "USD.JPY" },
            {"USDCHF",    "USD.CHF" },
            {"AUDUSD",    "AUD.USD" },
            {"GBPUSD",    "GBP.USD" },
            {"EURGBP",    "EUR.GBP" }
        };

        public static string GetIbkrForexTicker(string symbol)
        {
            if (IbkrForexTickerMap.ContainsKey(symbol))
                return IbkrForexTickerMap[symbol];

            throw new Exception($" ================ Unregistered Ibkr Forex _ticker Lookup ==> {symbol} ==============");
        }

        static IDictionary<string, double> IbkrForexQuantityMap = new Dictionary<string, double>()
        {
            {"NZDUSD",    150},
            {"EURUSD",    500 },
            {"GBPUSD",    500 },
            {"NZDCAD",    150 },
            {"EURCAD",    100 },
            {"USDEUR",    100 },
            {"USDCAD",    100 },
            {"USDJPY",    100 },
            {"USDCHF",    100 },
            {"AUDUSD",   140 },
        };

        public static double GetForexQty(string symbol)
        {
            if (IbkrForexQuantityMap.ContainsKey(symbol))
                return IbkrForexQuantityMap[symbol];

            throw new Exception($" ================ Unregistered Ibkr Forex Quantity Lookup ==> {symbol} ==============");
        }

        public static double GetNewForexOrderTrailPctg(TradeAlert tradeAlert)
        {
            if (ForexTrailPctgMap.ContainsKey(tradeAlert.ForexSymbol))
                return ForexTrailPctgMap[tradeAlert.ForexSymbol];

            throw new Exception($" ================ Unregistered Ibkr Forex Trail Pctg Lookup  ==> {tradeAlert.Ticker} ==============");
        }

        static IDictionary<string, double> ForexTrailPctgMap = new Dictionary<string, double>()
        {
            {"NZD.USD",    0.14 },
            {"EUR.USD",    0.51 },
            {"NZD.CAD",    0.14 },
            {"EUR.CAD",    0.14 },
            {"USD.EUR",    0.14 },
            {"USD.CAD",    0.75 },
            {"USD.JPY",    0.32 },
            {"USD.CHF",    0.90 },
            {"AUD.USD",    0.14},
            {"GBP.USD",    0.96 },
            {"EUR.GBP",    0.09 }
        };


        public static double GetTakeProfitTrailPctg(TradeAlert tradeAlert)
        {
            if (ForexTakeProfitTrailPctgMap.ContainsKey(tradeAlert.ForexSymbol))
                return ForexTakeProfitTrailPctgMap[tradeAlert.ForexSymbol];

            throw new Exception($" ================ Unregistered Ibkr Forex Trail Pctg Lookup  ==> {tradeAlert.Ticker} ==============");
        }

        static IDictionary<string, double> ForexTakeProfitTrailPctgMap = new Dictionary<string, double>()
        {
            {"NZD.USD",    0.5 },
            {"EUR.USD",    0.5 },
            {"NZD.CAD",    0.5 },
            {"EUR.CAD",    0.5 },
            {"USD.EUR",    0.5 },
            {"USD.CAD",    0.5 },
            {"USD.JPY",    0.25 },
            {"USD.CHF",    0.5 },
            {"AUD.USD",    0.5},
            {"GBP.USD",    0.5 },
            {"EUR.GBP",    0.04 }
        };

        public static string BidAskMktData { get; internal set; }
        public static string OneTimeHistoricalDataBars { get; internal set; }

        public static double GetIbkrFee(double positionQty)
        {
            double ibkrFee = 1.3;
            if (positionQty < 200)
                ibkrFee = 1.5;
            else if (positionQty <= 400)
                ibkrFee = 2.5;
            else if (positionQty <= 600)
                ibkrFee = 3.5;

            return ibkrFee;
        }
    }

    public class TradedSymbolConfig
    {

        public class SymbolConfig
        {
            public double RvolThreshold { get; set; } = 1.2;
            public double AtrMinimum { get; set; } = 0.04;
            public double AtrBuffer { get; set; } = 0.8;
            public double MinRSI { get; set; } = 50;
            public double MaxRSI { get; set; } = 50;
            public double AtrMultiplier { get; set; } = 1.5;
            public double RequiredProfitLock { get; set; } = 0.75;
            public double MaxRecTakeProfitPctg { get; set; } = 1.0; // Recommended Take Profit Pctg
            public double StaticMinTPPct { get; set; } = 0.35;     // floor (in %)
            public double MinTakeProfitPctFloor { get; set; } = 2.8;
            //public double StopLossPercentage { get; set; } = 1.24;
            public double TrailingDistancePct { get; set; } = 0.8;
            public double ObiThreshold { get; set; } = 0.8;
            //public double MaxAllowedSpreadPct { get; set; } = 0.0040;
            public double MinimumTrailPctg { get; set; } = 0.05;
            public double AtrSLMult { get; set; } = 1.3;           // SL ≈ 1.3×ATR
            public double AtrTPMult { get; set; } = 2.0;           // TP ≈ 2.0×ATR
            public double StaticMinSLPct { get; set; } = 1.00;     // floor (in %)
            public double StaticMaxSLPct { get; set; } = 1.24;      // ceiling (in %)
            public double BaseAtrTP { get; set; } = 2.4;     // TP ≈ ATR * BaseAtrTP (then adapted)
            public double BaseAtrSL { get; set; } = 2.0;     // SL ≈ ATR * BaseAtrSL (then adapted)

            public double SymbolMinTicks { get; set; } = 0.01;

            public double MinRvol { get; set; } = 1.20;        // demand some participation
            public double RsiLongMin { get; set; } = 45;
            public double RsiLongMax { get; set; } = 72;
            public double RsiShortMin { get; set; } = 28;
            public double RsiShortMax { get; set; } = 55;
            public double AtrPctMin { get; set; } = 0.0025;    // 0.25% < ATR% < 8%
            public double AtrPctMax { get; set; } = 0.08;
            public double MaxVwapDistancePct { get; set; } = 0.006;   // entry should be <0.6% from VWAP
            public double MinBodyToAtr { get; set; } = 0.12;          // candle body >= 0.12 * ATR
            public bool RequireEmaAlignment { get; set; } = true;

            // ===== NEW: TP2 (runner) gating thresholds, per symbol =====
            /// <summary>TP2 requires slope ≥ max(T2SlopeFloorPctPerMin, T2SlopeAtrFrac × ATR%/min).</summary>
            public double T2SlopeAtrFrac { get; set; } = 0.25;      // portion of ATR% per minute
            public double T2SlopeFloorPctPerMin { get; set; } = 0.15; // absolute floor in %/min

            /// <summary>Trend quality gates.</summary>
            public double T2MinR2 { get; set; } = 0.40;
            public double T2MinT { get; set; } = 2.2;

            /// <summary>Monotonicity gates.</summary>
            public double T2MinMonoFrac { get; set; } = 0.60;        // 0..1
            public int T2MinRun { get; set; } = 3;                // longest same-dir run

            /// <summary>Loosen quality thresholds a bit when RVOL is high.</summary>
            public double T2RvolBoost { get; set; } = 2.0;           // if RVOL ≥ this …
            public double T2R2DeltaOnBoost { get; set; } = -0.10;    // … R2 requirement change
            public double T2TDeltaOnBoost { get; set; } = -0.40;    // … |t| requirement change
                                                                    // NEW: gates for your normalized trend metrics (0..1)
            /// <summary>Minimum normalized trend strength (0..1) required to allow TP2.</summary>
            public double T2MinStrength { get; set; } = 0.50;

            /// <summary>Minimum normalized monotonicity (0..1) required to allow TP2.</summary>
            public double T2MinMonoScore { get; set; } = 0.60;

            public bool UseStaticSlPct { get; set; } = false; // APLD doesnt work with Calculated ATR based SL

            public double IndicatorEvalScoreThreshold { get; set; } = 0.50;

            /// <summary>
            /// New ML Related config
            /// </summary>
            // BBO size dominance (who’s leaning harder at L1)
            public bool EnableBboSizeDominance { get; init; } = true;
            public decimal DominanceRatio { get; init; } = 1.20m; // 1.2x

            // Min L1 size floors by liquidity tier
            public bool EnableMinSizeFloors { get; init; } = true;

            public Dictionary<LiquidityTier, decimal> MinSizeByTier { get; init; } =
                new()
                {
                    { LiquidityTier.VeryHigh,  500m  },
                    { LiquidityTier.High,      300m  },
                    { LiquidityTier.Medium,    150m  },
                    { LiquidityTier.Low,        50m  },
                };

            // Require signal to persist across consecutive evaluations
            public bool RequireConsecutivePasses { get; init; } = true;
            public int ConsecutivePassesRequired { get; init; } = 2; // e.g., need 2 consecutive passes

            // Price-action alignment
            public bool EnablePriceActionAlignment { get; init; } = true;
            public bool UseVwap { get; init; } = true;
            public bool UseEmaShort { get; init; } = true;

            /// <summary>
            /// Set this to True when generating ML Labeled DataSet
            /// </summary>
            public bool LaxModeForMl { get; init; } = false;

        }

        public static readonly Dictionary<string, SymbolConfig> SymbolOverrides = new()
        {
            ["QBTS"] = new SymbolConfig
            {
                RvolThreshold = 1.3,
                AtrMinimum = 0.04,
                MinRSI = 52,
                MaxRSI = 48,
                AtrBuffer = 0.8,
                AtrMultiplier = 2.0,
                RequiredProfitLock = 0.75,
                MaxRecTakeProfitPctg = 1.0,
                ObiThreshold = 0.20,
                AtrSLMult = 1.4,
                AtrTPMult = 2.2,
                BaseAtrTP = 2.2,
                BaseAtrSL = 2.0,
                MinRvol = 1.30,
                RsiLongMin = 52,
                RsiLongMax = 72,
                RsiShortMin = 28,
                RsiShortMax = 48,
                AtrPctMin = 0.004,
                AtrPctMax = 0.12,
                MaxVwapDistancePct = 0.007,
                MinBodyToAtr = 0.14,
                RequireEmaAlignment = true,

                // TP2 gating
                T2SlopeAtrFrac = 0.30,
                T2SlopeFloorPctPerMin = 0.22,
                T2MinR2 = 0.45,
                T2MinT = 2.5,
                T2MinMonoFrac = 0.65,
                T2MinRun = 3,
                T2RvolBoost = 2.0,
                T2R2DeltaOnBoost = -0.10,
                T2TDeltaOnBoost = -0.40,
                T2MinStrength = 0.65,
                T2MinMonoScore = 0.68,
            },

            ["QUBT"] = new SymbolConfig
            {
                RvolThreshold = 1.3,
                AtrMinimum = 0.04,
                MinRSI = 52,
                MaxRSI = 48,
                AtrBuffer = 0.8,
                AtrMultiplier = 2.0,
                RequiredProfitLock = 0.75,
                MaxRecTakeProfitPctg = 1.0,
                ObiThreshold = 0.20,
                AtrSLMult = 1.4,
                AtrTPMult = 2.2,
                BaseAtrTP = 2.2,
                BaseAtrSL = 2.4,
                MinRvol = 1.30,
                RsiLongMin = 52,
                RsiLongMax = 72,
                RsiShortMin = 28,
                RsiShortMax = 48,
                AtrPctMin = 0.004,
                AtrPctMax = 0.12,
                MaxVwapDistancePct = 0.007,
                MinBodyToAtr = 0.14,
                RequireEmaAlignment = true,

                // TP2 gating
                T2SlopeAtrFrac = 0.30,
                T2SlopeFloorPctPerMin = 0.22,
                T2MinR2 = 0.45,
                T2MinT = 2.5,
                T2MinMonoFrac = 0.65,
                T2MinRun = 3,
                T2RvolBoost = 2.0,
                T2R2DeltaOnBoost = -0.10,
                T2TDeltaOnBoost = -0.40,
                T2MinStrength = 0.65,
                T2MinMonoScore = 0.68,
            },

            ["RIOT"] = new SymbolConfig
            {
                RvolThreshold = 1.2,
                AtrMinimum = 0.04,
                MinRSI = 50,
                MaxRSI = 50,
                AtrBuffer = 0.8,
                AtrMultiplier = 1.4,
                RequiredProfitLock = 0.75,
                MaxRecTakeProfitPctg = 0.6,
                ObiThreshold = 0.15,
                AtrSLMult = 1.3,
                AtrTPMult = 2.0,
                BaseAtrSL = 2.0,
                AtrPctMax = 0.12,
                MaxVwapDistancePct = 0.008,
                MinBodyToAtr = 0.15,
                MinRvol = 1.30,
                RsiLongMin = 50,
                RsiLongMax = 72,
                RsiShortMin = 28,
                RsiShortMax = 55,
                AtrPctMin = 0.003,
                RequireEmaAlignment = true,

                // TP2 gating
                T2SlopeAtrFrac = 0.28,
                T2SlopeFloorPctPerMin = 0.18,
                T2MinR2 = 0.38,
                T2MinT = 2.0,
                T2MinMonoFrac = 0.60,
                T2MinRun = 3,
                T2RvolBoost = 2.2,
                T2R2DeltaOnBoost = -0.12,
                T2TDeltaOnBoost = -0.45,
                T2MinStrength = 0.60,
                T2MinMonoScore = 0.64,
            },

            ["MARA"] = new SymbolConfig
            {
                RvolThreshold = 1.2,
                AtrMinimum = 0.06,
                MinRSI = 50,
                MaxRSI = 50,
                AtrBuffer = 0.8,
                AtrMultiplier = 1.4,
                RequiredProfitLock = 0.75,
                MaxRecTakeProfitPctg = 0.8,
                ObiThreshold = 0.15,
                AtrSLMult = 2.5,
                AtrTPMult = 2.0,
                BaseAtrTP = 2.0,
                BaseAtrSL = 2.0,
                MinRvol = 1.30,
                RsiLongMin = 50,
                RsiLongMax = 72,
                RsiShortMin = 28,
                RsiShortMax = 55,
                AtrPctMin = 0.003,
                AtrPctMax = 0.12,
                MaxVwapDistancePct = 0.008,
                MinBodyToAtr = 0.15,
                RequireEmaAlignment = true,

                // TP2 gating (allow stronger runners; modest quality loosening on high RVOL)
                T2SlopeAtrFrac = 0.30,
                T2SlopeFloorPctPerMin = 0.20,
                T2MinR2 = 0.38,
                T2MinT = 2.0,
                T2MinMonoFrac = 0.60,
                T2MinRun = 3,
                T2RvolBoost = 2.2,
                T2R2DeltaOnBoost = -0.12,
                T2TDeltaOnBoost = -0.45,
                T2MinStrength = 0.60,
                T2MinMonoScore = 0.64
            },

            ["BBAI"] = new SymbolConfig
            {
                RvolThreshold = 1.4,
                AtrMinimum = 0.04,
                MinRSI = 52,
                MaxRSI = 48,
                AtrBuffer = 1.2,
                AtrMultiplier = 1.6,
                RequiredProfitLock = 0.75,
                MaxRecTakeProfitPctg = 1.0,
                ObiThreshold = 0.18,
                AtrSLMult = 1.4,
                AtrTPMult = 2.2,
                BaseAtrTP = 2.2,
                BaseAtrSL = 2.0,
                MinRvol = 1.25,
                RsiLongMin = 52,
                RsiLongMax = 72,
                RsiShortMin = 28,
                RsiShortMax = 55,
                AtrPctMin = 0.003,
                AtrPctMax = 0.10,
                MaxVwapDistancePct = 0.007,
                MinBodyToAtr = 0.14,
                RequireEmaAlignment = true,

                // TP2 gating
                T2SlopeAtrFrac = 0.28,
                T2SlopeFloorPctPerMin = 0.18,
                T2MinR2 = 0.40,
                T2MinT = 2.1,
                T2MinMonoFrac = 0.60,
                T2MinRun = 3,
                T2RvolBoost = 2.0,
                T2R2DeltaOnBoost = -0.10,
                T2TDeltaOnBoost = -0.40,
                T2MinStrength = 0.58,
                T2MinMonoScore = 0.62,
            },

            ["CLF"] = new SymbolConfig
            {
                RvolThreshold = 1.1,
                AtrMinimum = 0.03,
                MinRSI = 48,
                MaxRSI = 52,
                AtrBuffer = 0.8,
                AtrMultiplier = 1.5,
                RequiredProfitLock = 0.75,
                MaxRecTakeProfitPctg = 0.8,
                ObiThreshold = 0.10,
                AtrSLMult = 1.2,
                AtrTPMult = 1.8,
                BaseAtrTP = 1.8,
                BaseAtrSL = 2.4,
                MinRvol = 1.15,
                RsiLongMin = 48,
                RsiLongMax = 72,
                RsiShortMin = 28,
                RsiShortMax = 52,
                AtrPctMin = 0.002,
                AtrPctMax = 0.06,
                MaxVwapDistancePct = 0.004,
                MinBodyToAtr = 0.12,
                RequireEmaAlignment = true,

                // TP2 gating (steadier tape; allow smaller slope but keep quality)
                T2SlopeAtrFrac = 0.20,
                T2SlopeFloorPctPerMin = 0.12,
                T2MinR2 = 0.42,
                T2MinT = 2.2,
                T2MinMonoFrac = 0.60,
                T2MinRun = 3,
                T2RvolBoost = 1.8,
                T2R2DeltaOnBoost = -0.08,
                T2TDeltaOnBoost = -0.30,
                T2MinStrength = 0.52,
                T2MinMonoScore = 0.58,
            },

            ["RGTI"] = new SymbolConfig
            {
                RvolThreshold = 1.2,
                AtrMinimum = 0.08,
                MinRSI = 50,
                MaxRSI = 50,
                AtrBuffer = 0.8,
                AtrMultiplier = 1.1,
                RequiredProfitLock = 0.75,
                MaxRecTakeProfitPctg = 1.4,
                ObiThreshold = 0.22,
                BaseAtrTP = 2.2,
                BaseAtrSL = 1.5,
                MinRvol = 1.20,
                RsiLongMin = 50,
                RsiLongMax = 72,
                RsiShortMin = 28,
                RsiShortMax = 55,
                AtrPctMin = 0.004,
                AtrPctMax = 0.12,
                MaxVwapDistancePct = 0.007,
                MinBodyToAtr = 0.14,
                RequireEmaAlignment = true,

                // TP2 gating
                T2SlopeAtrFrac = 0.28,
                T2SlopeFloorPctPerMin = 0.20,
                T2MinR2 = 0.42,
                T2MinT = 2.4,
                T2MinMonoFrac = 0.62,
                T2MinRun = 3,
                T2RvolBoost = 2.0,
                T2R2DeltaOnBoost = -0.10,
                T2TDeltaOnBoost = -0.40,
                T2MinStrength = 0.62,
                T2MinMonoScore = 0.66,
            },

            ["APLD"] = new SymbolConfig
            {
                RvolThreshold = 1.2,
                AtrMinimum = 0.05,
                MinRSI = 50,
                MaxRSI = 50,
                AtrBuffer = 0.8,
                AtrMultiplier = 1.1,
                RequiredProfitLock = 0.75,
                MaxRecTakeProfitPctg = 0.9,
                ObiThreshold = 0.18,
                AtrSLMult = 1.35,
                AtrTPMult = 2.0,
                BaseAtrTP = 2.0,
                BaseAtrSL = 2.2,
                MinRvol = 1.25,
                RsiLongMin = 50,
                RsiLongMax = 72,
                RsiShortMin = 28,
                RsiShortMax = 55,
                AtrPctMin = 0.003,
                AtrPctMax = 0.10,
                MaxVwapDistancePct = 0.007,
                MinBodyToAtr = 0.14,
                RequireEmaAlignment = true,
                UseStaticSlPct = true,

                // TP2 gating
                T2SlopeAtrFrac = 0.26,
                T2SlopeFloorPctPerMin = 0.17,
                T2MinR2 = 0.40,
                T2MinT = 2.1,
                T2MinMonoFrac = 0.60,
                T2MinRun = 3,
                T2RvolBoost = 2.0,
                T2R2DeltaOnBoost = -0.10,
                T2TDeltaOnBoost = -0.40,
                T2MinStrength = 0.58,
                T2MinMonoScore = 0.62,
            },

            ["INTC"] = new SymbolConfig
            {
                RvolThreshold = 1.0,
                AtrMinimum = 0.02,
                MinRSI = 48,
                MaxRSI = 52,
                AtrBuffer = 0.8,
                AtrMultiplier = 1.1,
                RequiredProfitLock = 0.75,
                MaxRecTakeProfitPctg = 0.5,
                ObiThreshold = 0.08,
                AtrSLMult = 1.2,
                AtrTPMult = 1.6,
                BaseAtrTP = 1.6,
                BaseAtrSL = 1.2,
                MinRvol = 1.00,
                RsiLongMin = 48,
                RsiLongMax = 70,
                RsiShortMin = 30,
                RsiShortMax = 55,
                AtrPctMin = 0.0015,
                AtrPctMax = 0.05,
                MaxVwapDistancePct = 0.004,
                MinBodyToAtr = 0.10,
                RequireEmaAlignment = true,

                // TP2 gating (very liquid; slope %/min smaller; require good quality)
                T2SlopeAtrFrac = 0.18,
                T2SlopeFloorPctPerMin = 0.10,
                T2MinR2 = 0.45,
                T2MinT = 2.3,
                T2MinMonoFrac = 0.60,
                T2MinRun = 3,
                T2RvolBoost = 1.6,
                T2R2DeltaOnBoost = -0.06,
                T2TDeltaOnBoost = -0.25,
                T2MinStrength = 0.55,
                T2MinMonoScore = 0.60,

            },

            ["NVDA"] = new SymbolConfig
            {
                RvolThreshold = 1.0,
                AtrMinimum = 0.10,
                MinRSI = 50,
                MaxRSI = 50,
                AtrBuffer = 0.8,
                AtrMultiplier = 1.1,
                RequiredProfitLock = 0.75,
                MaxRecTakeProfitPctg = 0.5,
                ObiThreshold = 0.08,
                AtrSLMult = 1.2,
                AtrTPMult = 1.7,
                BaseAtrTP = 1.7,
                BaseAtrSL = 1.2,
                MinRvol = 1.00,
                RsiLongMin = 50,
                RsiLongMax = 70,
                RsiShortMin = 30,
                RsiShortMax = 55,
                AtrPctMin = 0.0025,
                AtrPctMax = 0.08,
                MaxVwapDistancePct = 0.006,
                MinBodyToAtr = 0.12,
                RequireEmaAlignment = true,

                // TP2 gating (mega-cap; keep quality; moderate slope floor)
                T2SlopeAtrFrac = 0.20,
                T2SlopeFloorPctPerMin = 0.12,
                T2MinR2 = 0.45,
                T2MinT = 2.3,
                T2MinMonoFrac = 0.60,
                T2MinRun = 3,
                T2RvolBoost = 1.7,
                T2R2DeltaOnBoost = -0.07,
                T2TDeltaOnBoost = -0.30,
                T2MinStrength = 0.56,
                T2MinMonoScore = 0.60,
            },

        };

        /// <summary>
        /// L2 subscribed Symbols
        /// Very illiquid tickers (QBTS, QUBT, RGTI) where spreads widen suddenly
        /// detect Fake breakouts — imbalance can filter them out
        /// </summary>
        public static List<string> L2Symbols = new List<string>
        {
            "QBTS", "QUBT", "RGTI"
        };

        /// <summary>
        /// Symbols not subscribed to L2
        /// the spreads are usually tight, and L2 imbalance doesn’t add as much value.
        /// holding time is minutes, not seconds — price/volume signals dominate over microstructure.
        /// confirm signals with multiple indicators (VWAP + RSI trend + RVOL)
        /// </summary>
        public static List<string> IndicatorSymbols = new List<string>
        {
            "MARA", "RIOT", "CLF", "BBAI", "APLD"
        };

        public static List<string> ML_TradedSymbols = new List<string>
        {
            "QBTS", "QUBT", "RGTI", "RIOT"
        };

        /// <summary>
        /// L2Symbols and IndicatorSymbols
        /// </summary>
        public static List<string> AllTradedSymbols = L2Symbols.Union(IndicatorSymbols).ToList();




        public static bool UsesL2(string symbol)
            => L2Symbols.Any(s => s.Equals(symbol, StringComparison.OrdinalIgnoreCase));

        public static bool UsesIndicatorsOnly(string symbol)
            => IndicatorSymbols.Any(s => s.Equals(symbol, StringComparison.OrdinalIgnoreCase));

        public enum LiquidityTier
        {
            High,
            Medium,
            Low,
            VeryHigh
        }

        public static LiquidityTier GetLiquidityTier(string symbol)
        {
            return symbol switch
            {
                // Very tight spreads, mega-cap
                "NVDA" or "INTC" => LiquidityTier.VeryHigh,

                // Actively traded with decent liquidity, but not mega-cap tight
                "RIOT" or "MARA" => LiquidityTier.High,

                // CLF trades a lot but spread isn’t as tight as RIOT/MARA
                "CLF" => LiquidityTier.Medium,

                // Mid liquidity / medium risk of wide spreads
                "RGTI" or "BBAI" => LiquidityTier.Medium,

                // Thin order books, wide relative spreads
                "QBTS" or "APLD" or "QUBT" => LiquidityTier.Low,

                _ => LiquidityTier.Low
            };
        }

        //public static double GetMaxAllowedSpreadPct(LiquidityTier tier) => tier switch
        //{
        //    LiquidityTier.VeryHigh => 0.0010,
        //    LiquidityTier.High => 0.0045, // 0.40%
        //    LiquidityTier.Medium => 0.0060, // 0.5%
        //    LiquidityTier.Low => 0.0070 // 1%
        //};

        //public static decimal GetObiThreshold(LiquidityTier tier) => tier switch
        //{
        //    LiquidityTier.VeryHigh => 0.20m, // 20%
        //    LiquidityTier.High => 0.18m, // 18%
        //    LiquidityTier.Medium => 0.15m, // 15%
        //    LiquidityTier.Low => 0.12m, // 12%
        //    _ => 0.18m,
        //};


        //#region ============= GetObiThreshold Old =============
        //public static decimal GetObiThreshold_old(LiquidityTier tier) => tier switch
        //{
        //    LiquidityTier.High => 0.4m,
        //    LiquidityTier.Medium => 0.3m,
        //    LiquidityTier.Low => 0.2m,
        //    LiquidityTier.VeryHigh => 0.4m,
        //    _ => 0.4m,
        //}; 
        //#endregion



        public static (double rvolFloor, double rvolStrong) GetRvolBandsForTier(LiquidityTier tier) =>
            tier switch
            {
                LiquidityTier.VeryHigh => (1.05, 1.6),
                LiquidityTier.High => (1.10, 1.8),
                LiquidityTier.Medium => (1.20, 2.0),
                LiquidityTier.Low => (1.25, 2.1),
                _ => (1.20, 2.0),
            };

        public static SymbolConfig GetSymbolProfile(string symbol)
        {
            if (!SymbolOverrides.TryGetValue(symbol, out var profile))
                profile = new SymbolConfig();
            return profile;
        }


        public static double EstimateIbkrFixedCommission(double shares)
        {
            const double perShareRate = 0.005;
            const double minCommission = 1.00;

            double oneSide = Math.Max(shares * perShareRate, minCommission);
            return oneSide * 2; // round-trip (buy + sell)
        }


        public class BboValidationDetail
        {
            public double ObiImbalance { get; set; }
            public double Spread { get; set; }
            public double MaxAllowedSpreadPct { get; set; }
            public bool UsedBookObi { get; set; }
            public double Tick { get; set; }
            public double SpreadPct { get; set; }
            public bool GoodSpread { get; set; }
            public bool LiftingAsk { get; set; }
            public bool HittingBid { get; set; }
            public double ObiThreshold { get; set; }
            public LiquidityTier LiquidityTier { get; set; }
            public decimal BestBidSize { get; set; }
            public decimal BestAskSize { get; set; }
            public double Bid { get; set; }
            public double Ask { get; set; }
            public bool EvalPassed { get; set; }
            public string Symbol { get; set; }
        }
    }

    public static class TimeHelper
    {
        private static ILog logger = LogManager.GetLogger(typeof(Constants));
        public static DateTime UtcNow => DateTime.UtcNow;
        public static DateTime EstNow => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"));

        public static TimeZoneInfo EasternTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

        public static (DateTime alertTime, DateTime alertTimenow, DateTime localEstTime) GetTimeDetails(TradeAlert alert)
        {
            if (alert.Timenow == null || alert.Time == null)
            {
                logger.Warn($"_tradeAlert Missing some time value: TimeNow: {alert.Timenow}, Time: {alert.Time}");

                if (alert.Time != null && alert.Timenow == null)
                    alert.Timenow = alert.Time;
                else if (alert.Timenow != null && alert.Time == null)
                    alert.Time = alert.Timenow;
            }

            try
            {
                // get times
                DateTime timeNow = DateTime.Parse(alert.Timenow, null);
                DateTime time = DateTime.Parse(alert.Time, null);
                DateTime localTime = EstNow;

                return (time, timeNow, localTime);
            }
            catch (Exception ex)
            {
                logger.Error($"GetTimeDetails failed \n {ex}");
                return (UtcNow, UtcNow, EstNow);
            }

        }


        /// <summary>
        /// Convert TradingView Time string Format to Est DateTime object - 
        /// Ex: "2025-07-09T09:15:01Z" --> 2025-07-09 09:15:01
        /// </summary>
        /// <param name="utcIso"></param>
        /// <returns>DateTime</returns>
        public static DateTime ConvertUtcIsoStringToEasternTime(string utcIso)
        {
            // Parse the input UTC string (assumes Z suffix)
            var utcTime = DateTime.ParseExact(utcIso, "yyyy-MM-ddTHH:mm:ssZ", null, System.Globalization.DateTimeStyles.AdjustToUniversal);

            // Eastern Standard Time (automatically adjusts for daylight savings)
            var easternZone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

            // Convert to Eastern
            var easternTime = TimeZoneInfo.ConvertTimeFromUtc(utcTime, easternZone);

            return easternTime;
        }


        /// <summary>
        /// Convert UTC string to Est Local Datetime
        /// </summary>
        /// <param name="isoUtc"></param>
        /// <returns>DateTime</returns>
        public static DateTime ConvertUtcToEastern(string isoUtc)
        {
            var utc = DateTime.ParseExact(
                isoUtc,
                "yyyy-MM-dd'T'HH:mm:ss'Z'", //"yyyy-MM-dd'T'HHmm:ss'Z'",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal
            );

            // Define Eastern Time Zone
            TimeZoneInfo easternZone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

            // Convert UTC to Eastern Time
            DateTime easternTime = TimeZoneInfo.ConvertTimeFromUtc(utc, easternZone);
            return easternTime;
        }


        /// <summary>
        /// Convert UTC String to DateTime object
        /// ex: "2025-07-14T1044:00Z"; TradingView Format
        /// </summary>
        /// <param name="isoTimestamp"></param>
        /// <returns></returns>
        public static DateTime ToUtcDateTime(string isoTimestamp)
        {
            if (string.IsNullOrWhiteSpace(isoTimestamp))
            {
                logger.Error($"Failed to parse timestamp: {isoTimestamp}");
                return EstNow;
            }
            try
            {
                return DateTime.ParseExact(
                    isoTimestamp,
                    "yyyy-MM-dd'T'HH:mm:ss'Z'", //"yyyy-MM-dd'T'HHmm:ss'Z'",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal
                );
            }
            catch (FormatException ex)
            {
                logger.Error($"Failed to parse timestamp: {isoTimestamp}. Error: {ex.Message}");
                return UtcNow;
            }
        }

        /// <summary>
        /// Returns date in format "yyyy-MM-ddTHH:mm:ss"
        /// accepts long date from realtimebar call back
        /// </summary>
        /// <param name="date"></param>
        /// <returns></returns>
        public static (string, DateTime) ConvertRealTimeDateToTvFormat(long date)
        {
            DateTime utcTime = DateTimeOffset.FromUnixTimeSeconds(date).UtcDateTime;
            TimeZoneInfo easternZone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
            DateTime estTime = TimeZoneInfo.ConvertTimeFromUtc(utcTime, easternZone);
            return (estTime.ToString("yyyy-MM-dd HH:mm:ss"), estTime);
        }


        /// <summary>
        /// Convert TradingView Time string Format to Est string - 
        /// Ex: "2025-07-09T09:15:01Z" --> 2025-07-09 09:15:01 
        /// </summary>
        /// <param name="utcIso"></param>
        /// <returns> String</returns>
        public static string ConvertUtcIsoToEasternTimeString(string utcIso)
        {
            var utcTime = DateTime.ParseExact(utcIso, "yyyy-MM-ddTHH:mm:ssZ", null, System.Globalization.DateTimeStyles.AdjustToUniversal);
            var easternZone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
            var easternTime = TimeZoneInfo.ConvertTimeFromUtc(utcTime, easternZone);

            return easternTime.ToString("yyyy-MM-dd HH:mm:ss");
        }


        /// <summary>
        /// Convert EST ISO string to Tradingview UTC formated string
        /// </summary>
        /// <param name="estIso"></param>
        /// <returns></returns>
        public static string ConverEasternTimeTotUtcString(string estIso)
        {
            var easternTime = DateTime.Parse(estIso); // "2025-07-09 09:15:01.8644438");

            var easternZone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

            DateTime utcTime = TimeZoneInfo.ConvertTimeToUtc(easternTime, easternZone);

            // Format as ISO 8601 without fractional seconds
            string utcIsoString = utcTime.ToString("yyyy-MM-ddTHH:mm:ssZ");

            return utcIsoString;
        }

        /// <summary>
        /// Takes an Eastern Time DateTime object and converts it to a 
        /// UTC string in the "yyyy-MM-ddTHH:mm:ssZ" ISO 8601 format
        /// i.e. TradingView Time format
        /// </summary>
        /// <param name="easternTime"></param>
        /// <returns></returns>
        public static string ConvertEasternToUtcString(DateTime easternTime)
        {
            var easternZone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

            // Ensure input is treated as Eastern Time
            var utcTime = TimeZoneInfo.ConvertTimeToUtc(easternTime, easternZone);

            // Return in UTC ISO 8601 format without sub-seconds
            return utcTime.ToString("yyyy-MM-ddTHH:mm:ssZ");
        }


        /// <summary>
        /// Takes an EST time in format "8/21/2025 11:27:00 AM" 
        /// and returns a Datetime Object
        /// </summary>
        /// <param name="estTime"></param>
        /// <returns></returns>
        public static DateTime ParseEastern(string estTime)
        {
            // Parse as "unspecified"
            DateTime dt = DateTime.Parse(estTime);

            // Tag it as Eastern explicitly
            TimeZoneInfo eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
            return DateTime.SpecifyKind(dt, DateTimeKind.Unspecified);
        }
    }


}
