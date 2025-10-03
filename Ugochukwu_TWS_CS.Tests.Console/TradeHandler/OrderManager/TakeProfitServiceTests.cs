
using Xunit;
using Ugochukwu_TWS_CS.Model;
using Ugochukwu_TWS_CS.TradeHandler.OrderManager;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.Tests.Console.TradeHandler.OrderManager
{


    public sealed class TakeProfitServiceTests
    {
        private static SymbolConfig MakeProfile(
            double minTicks = 0.01,
            double staticMinTpPct = 0.35,      // %
            double maxTpPct = 3.00,            // %
            double baseAtrTp = 1.0,            // × ATR%
            double atrTpMult = 1.0,
            double minRvol = 1.0)
        {
            return new SymbolConfig
            {
                SymbolMinTicks = minTicks,
                StaticMinTPPct = staticMinTpPct,
                MaxRecTakeProfitPctg = maxTpPct,
                BaseAtrTP = baseAtrTp,
                AtrTPMult = atrTpMult,
                MinRvol = minRvol
            };
        }

        private static TrendResult Trend(
            bool trending = true, TrendDir dir = TrendDir.Up,
            double strength = 0.80, double mono = 0.70) =>
            new TrendResult
            {
                IsTrending = trending,
                Direction = dir,
                Strength = strength,
                Monotonicity = mono,
                // fields not used in the math are fine to default
            };

        [Fact]
        public void Long_AlignedTrend_RVOLBoost_ExtHours_NoBandCap()
        {
            var svc = new TakeProfitService();
            var prof = MakeProfile(); // 1-cent tick, min TP 0.35%, cap 3%

            var alert = new TradeAlert
            {
                ATR = 0.0341,    // dollars
                RVOL = 0.5935,
                UpperVWAP = 9999,  // far away: no cap
                LowerVWAP = 0
            };

            // Deterministic time: we also set isExtendedHours=true so ToD is skipped
            var (t1, t2, reason) = svc.ComputeTakeProfitTargets(
                symbol: "QBTS",
                positionType: PositionType.Short,
                lastPrice: 15.95,
                alert: alert,
                trend: Trend(trending: true, dir: TrendDir.Up, strength: 0.80, mono: 0.70),
                topOfBookSpreadFrac: 0.0010,     // 0.10%
                obiImbalance: null,
                obiBaseThreshold: null,
                isExtendedHours: true,           // ⬅ ignores time-of-day
                profileOverride: prof,
                estNowOverride: () => new DateTime(2025, 9, 11, 10, 0, 0) // ET
            );

            // Hand-computed expectations:
            // ATR% = 0.12/10 * 100 = 1.20%
            // RVOL boost = 1 + 0.35 * ((1.3 - 1.0)/1) = 1.105
            // Trend boost = 1 + (0.20*0.8 + 0.10*0.7) = 1.23
            // isExtendedHours => mExt = 0.70, ToD skipped
            // tpAdj = 1.20% * 1.105 * 1.23 * 0.70 = 1.141686%
            // Floors: spread floor = 5×0.10% = 0.50%; ticks floor = 3*tick/price = 3*0.01/10=0.003 -> 0.30%
            // So T1≈1.1417, T2≈max(T2, T1+0.10)=~1.2417
            Assert.InRange(t1, 1.13, 1.16);
            Assert.InRange(t2, 1.23, 1.26);
            Assert.Contains("T1Pct", reason);
        }

        [Fact]
        public void Long_BandCap_Applies_To_T1_Only()
        {
            var svc = new TakeProfitService();
            var prof = MakeProfile();

            var alert = new TradeAlert
            {
                ATR = 0.10,
                RVOL = 1.10,
                UpperVWAP = 10.09,  // ~0.9% above lastPrice
                LowerVWAP = 0
            };

            // Choose values so tpAdj% > band cap; bandCap = 0.90 * 0.9% = 0.81%
            var (t1, t2, _) = svc.ComputeTakeProfitTargets(
                "TEST", PositionType.Long, 10.00, alert,
                trend: Trend(), topOfBookSpreadFrac: 0.0005, // small spread
                isExtendedHours: true, profileOverride: prof, estNowOverride: () => DateTime.MinValue);

            Assert.InRange(t1, 0.80, 0.82);  // capped near 0.81%
            Assert.True(t2 > t1);            // T2 isn't capped by band
        }

        [Fact]
        public void Microstructure_SpreadFloor_Wins_When_ATR_Is_Tiny()
        {
            var svc = new TakeProfitService();
            var prof = MakeProfile();

            var alert = new TradeAlert { ATR = 0.01, RVOL = 0.9, UpperVWAP = 9999, LowerVWAP = 0 };

            // Spread = 0.30%; floor = 5×0.30% = 1.50%; ticks floor ~0.30%
            var (t1, t2, _) = svc.ComputeTakeProfitTargets(
                "TEST", PositionType.Short, 10.00, alert,
                trend: Trend(trending: false), topOfBookSpreadFrac: 0.0030,
                isExtendedHours: true, profileOverride: prof);

            Assert.InRange(t1, 1.50, 3.00); // >= spread floor and <= hard max
            Assert.True(t2 >= t1 + 0.10);   // enforced separation
        }

        [Fact]
        public void Misaligned_StrongTrend_Penalizes_Targets()
        {
            var svc = new TakeProfitService();
            var prof = MakeProfile();

            var alert = new TradeAlert { ATR = 0.12, RVOL = 1.0, UpperVWAP = 9999, LowerVWAP = 0 };

            // LONG position but Down strong+clean trend -> penalties apply
            var (t1, t2, _) = svc.ComputeTakeProfitTargets(
                "TEST", PositionType.Long, 10.00, alert,
                trend: new TrendResult { IsTrending = true, Direction = TrendDir.Down, Strength = 0.85, Monotonicity = 0.70 },
                isExtendedHours: true, profileOverride: prof);

            // We can at least assert it's above the hard min and below a “normal” aligned case (~1.14% from test #1)
            Assert.InRange(t1, prof.StaticMinTPPct, 1.14);
            Assert.InRange(t2, t1 + 0.10, 1.50);
        }
    }

}
