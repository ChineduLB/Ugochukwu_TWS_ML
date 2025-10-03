using log4net;
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Ugochukwu_TWS_CS.Model;
using static Ugochukwu_TWS_CS.Model.TradedSymbolConfig;

namespace Ugochukwu_TWS_CS.TradeHandler.OrderManager
{
    public class StopLossManager
    {
        private static ILog logger = LogManager.GetLogger(typeof(StopLossManager));

        public StopLossManager()
        {
        }

        private static double DollarsToPct(double dollars, double price) => price <= 0 ? 0 : dollars / price * 100.0;
        private static double Round2(double v) => Math.Round(v, 2);
        private static double SafeDiv(double a, double b) => b <= 0 ? 0 : a / b;


        /// <summary>
        /// For placing New Entry Orders
        /// Returns calculated stop loss pctg
        /// </summary>
        public double CalculateEntryStopLossPercentage(TradeAlert alert, PositionType side)
        {

            const double RvolBoostSL = 0.10; // each +1 RVOL widens SL slightly (bounded)
            double entryPrice = alert.Price;
            SymbolConfig config = GetSymbolProfile(alert.Symbol);
            if (config.UseStaticSlPct)
            {
                logger.Warn($"[CalculateEntryStopLossPercentage] {alert.Symbol} is condigured to use Static SL @{config.StaticMinSLPct}");
                return config.StaticMinSLPct;
            }
            double mult = config.BaseAtrSL;

            // High RVOL → give alert little more room (cap +20%)
            var widen = Math.Min(0.2, Math.Max(0, (alert.RVOL - 1.0) * RvolBoostSL));
            mult *= 1.0 + widen;

            // RSI: countertrend pressure → wider; aligned momentum → tighter
            if (side == PositionType.Long)
            {
                if (alert.RSI < 45) mult *= 1.10;   // weaker → slightly wider
                if (alert.RSI > 60) mult *= 0.95;   // strong → slightly tighter
            }
            else
            {
                if (alert.RSI > 55) mult *= 1.10;
                if (alert.RSI < 40) mult *= 0.95;
            }

            // EMA/VWAP confluence → can tighten alert touch
            bool trendUp = alert.EmaShort > alert.EmaMid && alert.Close > alert.VWAP;
            bool trendDn = alert.EmaShort < alert.EmaMid && alert.Close < alert.VWAP;
            if (side == PositionType.Long && trendUp || side == PositionType.Short && trendDn)
                mult *= 0.96;

            double slDollar = alert.ATR * mult;

            // Convert to %
            var calcSlPct = DollarsToPct(slDollar, alert.Close);
            double slPct = DollarsToPct(slDollar, alert.Close);
            //slPct = Math.Max(config.StaticMinSLPct, Math.Min(config.StaticMaxSLPct, slPct));
            slPct = Math.Clamp(slPct, 0.5, 1.0); // clamp to floor/ceiling
            slPct = Round2(slPct);

            // Price
            double slPrice = side == PositionType.Long ? alert.Close * (1 - slPct / 100.0)
                                               : alert.Close * (1 + slPct / 100.0);
            slPrice = Round2(slPrice);

            var why = $"SL: ATR*{mult:F2}, RVOL {alert.RVOL:F2}, RSI {alert.RSI:F1}, Mult: {mult}, ATR: {alert.ATR}" +
                      $"{(trendUp || trendDn ? "trend-ok" : "trend-mixed")}, clamped {config.StaticMinSLPct:F2}%–{config.StaticMaxSLPct:F2}%, ";


            logger.Info($"Complete CalculateEntryStopLossPercentage. result: {slPct}, Symbol: {alert.Symbol}, entryPrice: {alert.Price}, " +
                $"avgATR: {alert.ATR}, StaticMaxSLPct: {config.StaticMaxSLPct}, BaseAtrSL: {config.BaseAtrSL}, " +
                $"slPrice: {slPrice}, slDollar: {slDollar}, slPct: {slPct}, calcSlPct: {calcSlPct}, " + why +
                $"config.AtrMultiplier: {config.AtrMultiplier}, StaticStopPercentage: {config.StaticMaxSLPct}, ");

            return slPct;
        }


        // <summary>
        ///  Assumes No Existing Orders === Trailing/Limit order if in profit otherwise null
        /// This checks an active position whether the current price has hit the take-profit trigger 
        /// </summary>
        /// <returns>Trailing/Limit order if in profit otherwise null</returns>
        public OrderDetail? CheckTakeProfit(string symbol, double entryPrice, double currentPrice, bool isSell, Position position)
        {
            OrderDetail? result = null;
            string action = position.IsShort ? "BUY" : "SELL";
            var recentBars = position.RecentBars;
            var latestBar = recentBars[^1];
            var orderType = string.Empty;

            var decision = CalculateDynamicTighterTrailPct(entryPrice, currentPrice, position, latestBar, null);
            if (decision.IsUpdated)
            {
                orderType = Constants.TrailStopOrderType;
                result = OrderFactory.CreateTrailingStopOrder(action, Math.Abs(position.Quantity), decision.NewTrailingStopPercent, symbol, currentPrice);

            }
            else
            {
                // Place limit order at current price
                orderType = Constants.LimitOrderType;
                result = OrderFactory.CreateLimitOrder(action, Math.Abs(position.Quantity), symbol, currentPrice);
            }



            logger.Info($"Complete CheckTakeProfit. Result: {orderType}, symbol: {symbol}, entryPrice: {entryPrice}, currentPrice: {currentPrice}, isSell: {isSell}, " +
                $"IsProfitable: {position.IsProfitable}, UnrealizedPnl: {position.UnrealizedPnL}, \nDecision Reason: {decision.Reason} ");

            return result;
        }

        /// <summary>
        /// Only tightens the trail when the position is in profit.
        /// Holding Long position (isShort == false): 
        /// Uses ATR-based existingStop only if it locks at least 60% of unrealized profit.
        /// ✅ Behavior:
        /// 1. If we have an existing unfilled order with a TrailPercentage, the function returns a tighter trail only if it's less than the current one.
        /// 2. If no order exists, return the dynamically calculated trail, but clamp to max 1.24%.
        /// 3. Always return null if the position is not profitable.
        /// </summary>
        /// <param name="entryPrice"></param>
        /// <param name="currentPrice"></param>
        /// <param name="isShort"></param>
        /// <param name="existingOrder"></param>
        /// <returns></returns>
        public StopUpdateDecision CalculateDynamicTighterTrailPct(double entryPrice, double currentPrice, Position position, RealTimeBar latestBar, OrderDetail? existingOrder)
        {
            // Only tighten when profitable
            if (!position.IsProfitable)
            {
                var msg =
                    $"Skipped CalculateDynamicTighterTrailPct – Position not profitable. PositionType: {position.PositionType}, EntryPrice: {entryPrice}, " +
                    $"CurrentPrice: {currentPrice}, UnRealizedPnl: {position.UnrealizedPnL}, TakeProfitPrice: {position.TakeProfitPrice}, " +
                    $"TakeProfitPctg: {position.TakeProfitPctg}, ";
                logger.Info(msg);
                return new StopUpdateDecision() { Reason = msg };
            }

            logger.Info($"Start CalculateDynamicTighterTrailPct for {existingOrder?.Ticker ?? "Null"}, entryPrice: {entryPrice}, " +
                        $"currentPrice: {currentPrice}, PositionDetails: \n{position}, " +
                        $"TrailPctg: {existingOrder?.TrailPercentage.ToString() ?? "Null"}, ");

            var finalDecision = new StopUpdateDecision();

            var atr = latestBar.ATR;
            double? lowerVWAP = latestBar.LowerVwapBand;
            double? upperVWAP = latestBar.UpperVwapBand;
            var symbolSetting = GetSymbolProfile(position.Symbol);

            // Existing or static max stop (percent -> decimal)
            double existingStop = existingOrder != null && existingOrder.TrailPercentage <= symbolSetting.StaticMaxSLPct
                ? existingOrder.TrailPercentage / 100.0
                : symbolSetting.StaticMaxSLPct / 100.0;

            double existingStopPctg = existingStop * 100.0;

            double currentStopPrice = position.IsLong
                ? Math.Round(entryPrice * (1 - existingStop), 2)
                : Math.Round(entryPrice * (1 + existingStop), 2);

            finalDecision.Reason += $"[Default existingStop applied at {currentStopPrice:F2} ({existingStopPctg:F2}%)], ";

            // ---- Try ATR path first (now uses currentPrice denominator and enforces 70% lock) ----
            StopUpdateDecision atrDecision =
                _calculateAtrTrailPercentage(position.EntryPrice, currentPrice, position, latestBar, existingStopPctg);

            if (atrDecision.IsUpdated)
            {
                logger.Info($"CalculateDynamicTighterTrailPct Using ATR Decision. Details: \n{atrDecision}");
                return atrDecision;
            }

            // ---- Fallback: ATR didn't update; use ATR buffer + VWAP clamp + 70% lock line ----
            if (atr <= 0 || currentPrice <= 0 || entryPrice <= 0)
            {
                logger.Info($"CalculateDynamicTighterTrailPct: invalid atr: {atr}, or currentPrice: {currentPrice} or entryPrice: {entryPrice}. FinalDecision: {finalDecision}");
                return finalDecision;
            }

            // Base ATR buffer
            double atrBuffer = Math.Round(atr * symbolSetting.AtrBuffer, 3);
            double rawStopPrice = position.IsLong ? currentPrice - atrBuffer : currentPrice + atrBuffer;
            finalDecision.Reason += $"[ATR buffer applied: {Math.Round(atrBuffer / currentPrice * 100, 2)}%], atrBuffer: {atrBuffer}, ";

            // Clamp to VWAP band if available
            if (position.IsLong && lowerVWAP.HasValue)
            {
                rawStopPrice = Math.Max(rawStopPrice, lowerVWAP.Value);
                finalDecision.Reason += "[Clamped to LowerVWAP], ";
            }
            else if (!position.IsLong && upperVWAP.HasValue)
            {
                rawStopPrice = Math.Min(rawStopPrice, upperVWAP.Value);
                finalDecision.Reason += "[Clamped to UpperVWAP], ";
            }

            // ---- Enforce 70% (settings.RequiredProfitLock) lock line in the fallback as well ----
            double lockFrac = symbolSetting.RequiredProfitLock; // set to 0.70 for 70%
            double profitPerShare = position.IsLong ? currentPrice - entryPrice : entryPrice - currentPrice;
            if (profitPerShare > 0)
            {
                double lockLine = position.IsLong
                    ? entryPrice + profitPerShare * lockFrac
                    : entryPrice - profitPerShare * lockFrac;

                rawStopPrice = position.IsLong
                    ? Math.Max(rawStopPrice, lockLine)
                    : Math.Min(rawStopPrice, lockLine);

                finalDecision.Reason += $"[Enforced {lockFrac:P0} lock line at {lockLine:F2}], ";
            }

            // ---- Never widen stop: raw stop must be tighter than currentStopPrice ----
            bool tighter =
                position.IsLong && rawStopPrice > currentStopPrice ||
                !position.IsLong && rawStopPrice < currentStopPrice;

            if (tighter)
            {
                double newTrailPct = Math.Round(
                    position.IsLong
                        ? (currentPrice - rawStopPrice) / currentPrice * 100.0
                        : (rawStopPrice - currentPrice) / currentPrice * 100.0,
                    2);

                newTrailPct = Math.Round(Math.Max(symbolSetting.MinimumTrailPctg, newTrailPct), 2);

                if (newTrailPct >= existingStopPctg)
                {
                    finalDecision.Reason += $"[Rejected: new trail pct {newTrailPct:F2}% ≥ existing {existingStopPctg:F2}%], ";
                    return finalDecision;
                }

                finalDecision.NewStopPrice = Math.Round(rawStopPrice, 2);
                finalDecision.NewTrailingStopPercent = newTrailPct;
                finalDecision.LockedProfitPercent = Math.Round(
                    position.IsLong
                        ? (rawStopPrice - entryPrice) / entryPrice * 100.0
                        : (entryPrice - rawStopPrice) / entryPrice * 100.0,
                    2);
                finalDecision.IsUpdated = true;
            }

            logger.Info($"Complete CalculateDynamicTighterTrailPct for {existingOrder?.Ticker ?? "Null"}, IsUpdated: {finalDecision.IsUpdated} entryPrice: {entryPrice}, " +
                        $"currentPrice: {currentPrice}, Qty: {position}, ExitingTrailPctg: {existingOrder?.TrailPercentage.ToString() ?? "Null"}, " +
                        $"NewTrailingStopPercent: {finalDecision.NewTrailingStopPercent}, NewStopPrice: {finalDecision.NewStopPrice}, LockedProfitPercent: {finalDecision.LockedProfitPercent}. " +
                        $"rawStopPrice: {rawStopPrice}, currentStopPrice: {currentStopPrice}, atrBuffer: {atrBuffer}, \nDecision Message: {finalDecision.Reason}");

            return finalDecision;
        }

        /// <summary>
        /// Returns ATR-based existingStop only if it locks at least 60% of unrealized profit.
        /// Else returns IsUpdated = false
        /// Only called for profitable Positions
        /// </summary>
        /// <param name="entryPrice"></param>
        /// <param name="currentPrice"></param>
        /// <param name="position"></param>
        /// <param name="latestBar"></param>
        /// <returns></returns>
        private StopUpdateDecision _calculateAtrTrailPercentage(double entryPrice, double currentPrice, Position position, RealTimeBar latestBar, double existingStopPctg)
        {
            var decision = new StopUpdateDecision { IsUpdated = false };

            if (latestBar?.ATR == null || entryPrice <= 0 || position?.Quantity == 0 || currentPrice <= 0)
            {
                decision.Reason = "Invalid input for ATR trail calculation.";
                return decision;
            }

            var settings = GetSymbolProfile(position.Symbol);
            double lockFrac = settings.RequiredProfitLock; // <-- set this to 0.70 for 70%

            // Profit per share (>= 0 if profitable)
            double profitPerShare = position.IsLong ? currentPrice - entryPrice : entryPrice - currentPrice;
            if (profitPerShare <= 0)
            {
                decision.Reason = "No profit to lock yet.";
                return decision;
            }

            // ----- Lock line: price that guarantees 'lockFrac' (e.g., 70%) of profit -----
            double stopPriceFromLock = position.IsLong
                ? entryPrice + profitPerShare * lockFrac
                : entryPrice - profitPerShare * lockFrac;

            // ----- ATR buffer stop (per-share dollars) -----
            double atrBuffer = latestBar.ATR * settings.AtrMultiplier;
            double stopPriceFromATR = position.IsLong
                ? currentPrice - atrBuffer
                : currentPrice + atrBuffer;

            // (Optional) Early-return shortcut: if ATR-derived $ lock is clearly insufficient vs desired lock,
            // skip ATR-based tightening. We keep your original intent but don't *block* the lock line enforcement.
            double requiredLockTotal = profitPerShare * lockFrac * Math.Abs((double)position.Quantity);
            double atrLockTotal = atrBuffer * Math.Abs((double)position.Quantity);
            if (atrLockTotal < requiredLockTotal)
            {
                // We won't return yet; we will still enforce the lock line below.
                // This just records context.
                decision.Reason = $"ATR lock ${atrLockTotal:F2} < required ${requiredLockTotal:F2} ({lockFrac:P0} of profit). ";
            }

            // ----- Choose a candidate stop and then ENFORCE the lock line -----
            double candidateStop = position.IsLong
                ? Math.Max(stopPriceFromATR, stopPriceFromLock)   // long: stop cannot fall below the lock line
                : Math.Min(stopPriceFromATR, stopPriceFromLock);  // short: stop cannot rise above the lock line

            // ----- Recalculate trailing percent vs CURRENT PRICE (IBKR style) -----
            double newTrailingPct = position.IsLong
                ? Math.Round((currentPrice - candidateStop) / currentPrice * 100.0, 2)
                : Math.Round((candidateStop - currentPrice) / currentPrice * 100.0, 2);

            // Clamp to avoid negative values and respect your min trail
            newTrailingPct = Math.Round(Math.Max(settings.MinimumTrailPctg, newTrailingPct), 2);

            // ----- Never widen stop -----
            if (newTrailingPct >= existingStopPctg)
            {
                decision.Reason += $"Rejected: ATR trail {newTrailingPct:F2}% ≥ existing {existingStopPctg:F2}% (would widen).";
                return decision;
            }

            // Locked profit % for logging
            double lockedProfitPct = position.IsLong
                ? Math.Round((candidateStop - entryPrice) / entryPrice * 100.0, 2)
                : Math.Round((entryPrice - candidateStop) / entryPrice * 100.0, 2);

            decision.NewTrailingStopPercent = newTrailingPct;
            decision.NewStopPrice = Math.Round(candidateStop, 2);
            decision.LockedProfitPercent = lockedProfitPct;
            decision.IsUpdated = true;

            decision.Reason += $"ATR+Lock used. StopPrice: {candidateStop:F2}. Locks ≥ {lockFrac:P0} of profit. " +
                               $"ATR Buffer: {atrBuffer:F4}, Entry: {entryPrice}, Current: {currentPrice}, Qty: {position.Quantity}, " +
                               $"Trailing %: {newTrailingPct:F2}%, stopPriceFromATR: {stopPriceFromATR:F2}, stopPriceFromLock: {stopPriceFromLock:F2}.";
            logger.Info(decision.Reason);
            return decision;
        }


        /// <summary>
        /// ✅ When a trailing existingStop order is already active for an open position and the price continues to move in our favor, We want to
        /// 🧠 Dynamically tighten the trailing percentage,
        /// 🔐 Still protect a portion of open profits,
        /// </summary>
        /// <param name="existingOrder"></param>
        /// <param name="entryPrice"></param>
        /// <param name="currentPrice"></param>
        /// <param name="isShort"></param>
        /// <returns></returns>
        public double? TryTightenTrailingStop(OrderDetail existingOrder, double entryPrice, double currentPrice, Position position, RealTimeBar latestBar)
        {

            var decision = new StopUpdateDecision();
            var settings = GetSymbolProfile(position.Symbol);
            //double? newTrailPct = null;
            if (existingOrder.OrderType != Constants.TrailStopOrderType)
            {
                var msg = $"[TryTightenTrailingStop] invalid existingStop loss config for {existingOrder}";
                logger.Error(msg);
                decision.Reason = msg;
                return null;
            }

            double currentTrailPct = existingOrder.TrailPercentage;
            // CalculateDynamicTighterTrailPct(double entryPrice, double currentPrice, OrderDetail existingOrder,  Position position, RealTimeBar latestBar)
            decision = CalculateDynamicTighterTrailPct(entryPrice, currentPrice, position, latestBar, existingOrder);

            if (decision.IsUpdated)
            {
                // Log or track intention
                logger.Info($"Tightening trailing existingStop for {existingOrder.Ticker} from {currentTrailPct}% to {decision.NewTrailingStopPercent}%, " +
                    $"\n{decision.Reason}");

                // Update the order (implementation will depend on how you're managing the IBKR Order API)
                existingOrder.TrailPercentage = decision.NewTrailingStopPercent;

                return decision.NewTrailingStopPercent;
            }
            else
            {
                logger.Info($"No Tightening trailing existingStop for {existingOrder.Ticker} CurrentTrail: {currentTrailPct}%, Decision Message: {decision.Reason}");
                return null;
            }
        }


        /// <summary>
        /// You’re holding a position and no active orders are present,
        /// ✅ Logic Goals:
        /// 1. If the price moved against your entry → place a static limit order as a existingStop-loss.
        /// 2. If the price moved in your favor → place a trailing existingStop order that protects some of the open profit.
        /// ✅ isShort == true means your held position is a short position (you sold high and want to buy back
        /// </summary>
        /// <param name="symbol"></param>
        /// <param name="entryPrice"></param>
        /// <param name="currentPrice"></param>
        /// <param name="staticStopLossPct"></param>
        /// <param name="trailingStopPct"></param>
        /// <param name="isShort"></param> 
        /// <returns></returns>
        public StopLossDecision CheckStopLossBreachedOrInProfitForExistingPosition(string symbol, double entryPrice, double currentPrice, Position position)
        {
            var settings = GetSymbolProfile(position.Symbol);
            double slPct = settings.StaticMaxSLPct;
            double stopLossMove = slPct / 100.0 * entryPrice;
            var recentBars = position.RecentBars;
            var latestBar = recentBars[^1];
            bool priceMovedAgainst = !position.IsShort && currentPrice <= entryPrice - stopLossMove
                                   || position.IsShort && currentPrice >= entryPrice + stopLossMove;

            if (priceMovedAgainst)
            {
                double stopPrice = position.IsShort
                    ? entryPrice + stopLossMove
                    : entryPrice - stopLossMove;

                return new StopLossDecision
                {
                    Action = StopOrderAction.PlaceStaticStopLoss,
                    StopPrice = Math.Round(stopPrice, 2)
                };
            }
            else
            {
                // Price moved in favor — compute a dynamic trail
                StopUpdateDecision decision = CalculateDynamicTighterTrailPct(entryPrice, currentPrice, position, latestBar, null);
                if (decision.IsUpdated)
                {
                    return new StopLossDecision
                    {
                        Action = StopOrderAction.PlaceTrailingStop,
                        TrailPercent = decision.NewTrailingStopPercent
                    };
                }
                else
                {
                    return new StopLossDecision();
                }
            }
        }


        /// <summary>
        /// Evaluates whether the existingStop loss threshold has been breached for a given position.
        /// Only used for Limit Orders
        /// </summary>
        /// <returns>Stop loss trigger price, or null if not triggered</returns>
        public double? EvaluateStopLoss(string symbol, double entryPrice, double currentPrice, bool isSell)
        {
            logger.Info($"Start EvaluateStopLoss. symbol: {symbol}, entryPrice: {entryPrice}, currentPrice: {currentPrice}, isSell: {isSell}");
            var settings = GetSymbolProfile(symbol);
            double slPct = settings.StaticMaxSLPct;

            double trailMove = entryPrice * (slPct / 100.0);

            double? result = null;
            if (!isSell && currentPrice <= entryPrice - trailMove // long existingStop hit
                || isSell && currentPrice >= entryPrice + trailMove) // short existingStop hit
            {
                result = currentPrice;
            }


            logger.Info($"Complete EvaluateStopLoss. result: {result}, slPct: {slPct},  trailMove: {trailMove}, " +
                $"symbol: {symbol}, entryPrice: {entryPrice}, currentPrice: {currentPrice}, isSell: {isSell}");

            return result;
        }

        private bool IsSignificantChange(double oldPrice, double newPrice, double thresholdPercent)
        {
            double diff = Math.Abs(newPrice - oldPrice);
            double threshold = oldPrice * (thresholdPercent / 100.0);
            return diff >= threshold;
        }


        /// <summary>
        /// Calculates a take-profit limit price if the position is currently profitable (non-trailing).
        /// Returns null if not profitable yet.
        /// </summary>
        /// <param name="symbol">Trading symbol</param>
        /// <param name="entryPrice">Entry price of the position</param>
        /// <param name="currentPrice">Current market price</param>
        /// <param name="isSell">True for short positions</param>
        /// <returns>Static take profit price if profitable, otherwise null</returns>
        public double? GetStaticTakeProfitPriceIfProfitable(string symbol, double entryPrice, double currentPrice, bool isSell)
        {

            var config = GetSymbolProfile(symbol);
            double profitPct = config.MaxRecTakeProfitPctg; // 2.0%
            double requiredMove = entryPrice * (profitPct / 100.0);

            logger.Info($"Start GetStaticTakeProfitPriceIfProfitable. symbol: {symbol}, entryPrice: {entryPrice}, currentPrice: {currentPrice}, " +
                $"isSell: {isSell}, profitPct: {profitPct}, requiredMove: {requiredMove}, ");

            double? result = null;
            if (isSell && currentPrice < entryPrice - requiredMove)
                result = currentPrice;
            else if (!isSell && currentPrice > entryPrice + requiredMove)
                result = currentPrice;

            logger.Info($"Complete GetStaticTakeProfitPriceIfProfitable. Result: {result}, symbol: {symbol}, entryPrice: {entryPrice}, currentPrice: {currentPrice}, " +
                $"isSell: {isSell}, profitPct: {profitPct}, requiredMove: {requiredMove}, ");

            return result;
        }


        /// <summary>
        /// Initial TakeProfit Percentage Calculation 
        /// used for open positions with no outstanding SL or TP orders
        /// or TP child order for a new position entry
        /// </summary>
        /// <param name="bar"></param>
        /// <param name="closePrice"></param>
        /// <param name="isLongPosition"></param>
        /// <returns></returns>
        public (double price, double pct, string why) CalculateInitialTakeProfitPercentage(TradeAlert alert, PositionType side)
        {
            const double MinRR = 1.2;       // minimum risk:reward
            const double BandPad = 0.95;    // keep TP within 95% to band
            const double RvolBoostTP = 0.25; // each +1 RVOL adds up to 25% multiplier to TP (bounded)
            const double RvolBoostSL = 0.10; // each +1 RVOL widens SL slightly (bounded)

            SymbolConfig p = GetSymbolProfile(alert.Symbol);

            // Base ATR multiple
            double mult = p.BaseAtrTP;

            // Adaptive boost by RVOL (cap boost to +50%)
            var rvolBoost = Math.Min(0.5, Math.Max(0, (alert.RVOL - 1.0) * RvolBoostTP));
            mult *= 1.0 + rvolBoost;

            // RSI shaping (strong momentum → slightly larger TP, extreme → tighten)
            if (side == PositionType.Long)
            {
                if (alert.RSI >= 55 && alert.RSI <= 68) mult *= 1.10;
                if (alert.RSI > 70) mult *= 0.90;
            }
            else // Short
            {
                if (alert.RSI <= 45 && alert.RSI >= 32) mult *= 1.10;
                if (alert.RSI < 30) mult *= 0.90;
            }

            // EMA/VWAP confluence bonus
            bool trendUp = alert.EmaShort > alert.EmaMid && alert.Close > alert.VWAP;
            bool trendDn = alert.EmaShort < alert.EmaMid && alert.Close < alert.VWAP;
            if (side == PositionType.Long && trendUp || side == PositionType.Short && trendDn)
                mult *= 1.08;

            // Raw TP dollars from ATR
            double tpDollar = alert.ATR * mult;

            // Convert to %
            double tpPct = DollarsToPct(tpDollar, alert.Close);
            tpPct = Math.Max(0, tpPct);
            tpPct = Math.Min(tpPct, p.MaxRecTakeProfitPctg); // hard cap per symbol

            // Price
            double tpPrice = side == PositionType.Long ? alert.Close * (1 + tpPct / 100.0)
                                               : alert.Close * (1 - tpPct / 100.0);

            // Round
            tpPct = Round2(tpPct);
            tpPrice = Round2(tpPrice);

            var why = $"TP: ATR*{mult:F2}, RVOL {alert.RVOL:F2}, RSI {alert.RSI:F1}, " +
                      $"{(trendUp || trendDn ? "trend-ok" : "trend-mixed")}, capped≤{p.MaxRecTakeProfitPctg:F2}%";
            return (tpPrice, tpPct, why);

            //return 0.0;
        }
    }
}
