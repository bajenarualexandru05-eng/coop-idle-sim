using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GoldenCoop.Core;
using GoldenCoop.Data;
using GoldenCoop.Economy;

namespace GoldenCoop.Progression
{
    public enum PlayerProfile
    {
        Active,   // taps constantly, checks purchases every few seconds
        Mixed,    // engaged first 5 minutes, then checks in every ~20 seconds
        Idle,     // short burst, then checks in every ~45 seconds
        Casual,   // checks in about once a minute and barely taps
    }

    public sealed class PacingReport
    {
        public PlayerProfile Profile;
        public double FirstPrestigeSeconds = -1;
        public BigDouble PreviewTokens;
        public readonly List<string> Timeline = new List<string>();
        public readonly Dictionary<string, double> Firsts = new Dictionary<string, double>();

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== Pacing: {Profile} === first Prestige at {Fmt(FirstPrestigeSeconds)} ({PreviewTokens} tokens)");
            foreach (var line in Timeline) sb.AppendLine(line);
            return sb.ToString();
        }

        public static string Fmt(double t) => t < 0 ? "never" : $"{(int)(t / 60)}m{(int)(t % 60):00}s";
    }

    /// <summary>
    /// Headless bot that plays a fresh farm with real game code and reports when milestones and the
    /// first Prestige happen. Used to calibrate BalanceConfig (Docs/BALANCE.md), by EditMode tests,
    /// and from the editor menu "Golden Coop > Run Pacing Report".
    ///
    /// The bot buys whatever has the best (time-to-afford + payback) score, including composite
    /// "chicken + the stage upgrades needed to move its eggs" moves, and taps the busiest stage.
    /// It plays close to optimally, so real players land a few minutes later than its numbers.
    /// </summary>
    public sealed class PacingSimulator
    {
        private sealed class Move
        {
            public string Name;
            public BigDouble Cost;
            public Action Apply, Revert;
            public Func<bool> Buy;
        }

        private readonly GameDatabase db;

        public PacingSimulator(GameDatabase db) => this.db = db;

        public PacingReport Run(PlayerProfile profile, double maxSeconds = 3600, int seed = 1)
        {
            var clock = new ManualClock();
            var s = GameSession.CreateNew(db, clock, seed);
            var report = new PacingReport { Profile = profile };
            const double dt = 0.1;
            double nextDecision = 0, tapDebt = 0, nextReport = 60;

            while (s.State.Run.RunSeconds < maxSeconds)
            {
                double t = s.State.Run.RunSeconds;
                s.Tick(dt);
                clock.Advance(dt);

                tapDebt += TapsPerSecond(profile, t) * dt;
                while (tapDebt >= 1d)
                {
                    tapDebt -= 1d;
                    var r = s.State.Run;
                    if (r.Cartons.Count > 1) s.Pipeline.TapStage(PipelineStage.Sell);
                    else if (r.Tray.Count > 6) s.Pipeline.TapStage(PipelineStage.Pack);
                    else if (r.Nests.Count > 3) s.Pipeline.TapStage(PipelineStage.Collect);
                    else s.Pipeline.TapCoop();
                }

                if (t >= nextDecision)
                {
                    nextDecision = t + DecisionInterval(profile, t);
                    foreach (var o in s.State.Run.Orders.ToList()) if (o.IsReady) s.Orders.TryDeliver(o);
                    if (s.Purchases.GrainFillCost() < s.State.Wallet.Cash * 0.05) s.Purchases.TryBuyGrain();
                    for (int guard = 0; guard < 60; guard++)
                    {
                        var move = PickMove(s);
                        if (move == null || move.Cost > s.State.Wallet.Cash || !move.Buy()) break;
                        string key = move.Name.Split('#')[0];
                        if (!report.Firsts.ContainsKey(key))
                        {
                            report.Firsts[key] = t;
                            if (!key.StartsWith("chicken") && !key.StartsWith("grow") && !key.StartsWith("stages"))
                                report.Timeline.Add($"[{PacingReport.Fmt(t)}] first {key} ({BigDoubleFormatter.Cash(move.Cost)})");
                        }
                    }
                }

                if (t >= nextReport)
                {
                    nextReport += 120;
                    var sn = s.Snapshot;
                    report.Timeline.Add($"[{PacingReport.Fmt(t)}] income {BigDoubleFormatter.Cash(sn.IncomePerSecond)}/s, run earnings {BigDoubleFormatter.Cash(s.State.Run.CashEarned)} ({s.Progression.PrestigeProgress:P0}), bottleneck {sn.Bottleneck?.ToString() ?? "Laying"}");
                }

                if (s.Progression.CanPrestige)
                {
                    report.FirstPrestigeSeconds = t;
                    report.PreviewTokens = s.Progression.PreviewTokens;
                    report.Timeline.Add($"[{PacingReport.Fmt(t)}] *** Prestige available ({report.PreviewTokens} tokens)");
                    break;
                }
            }
            return report;
        }

        private static double TapsPerSecond(PlayerProfile p, double t)
        {
            switch (p)
            {
                case PlayerProfile.Active: return 2.0;
                case PlayerProfile.Idle: return t < 180 ? 1.0 : 0.05;
                case PlayerProfile.Casual: return t < 120 ? 0.5 : 0.02;
                default: return t < 300 ? 1.5 : (t < 900 ? 0.5 : 0.15);
            }
        }

        private static double DecisionInterval(PlayerProfile p, double t)
        {
            switch (p)
            {
                case PlayerProfile.Active: return 2;
                case PlayerProfile.Idle: return t < 180 ? 3 : 45;
                case PlayerProfile.Casual: return t < 120 ? 5 : 60;
                default: return t < 900 ? 4 : 20;
            }
        }

        // ------------------------------------------------------------------ decision making

        private static Move PickMove(GameSession s)
        {
            var moves = Moves(s);
            BigDouble baseIncome = s.Production.Compute(true, false).IncomePerSecond;
            BigDouble income = BigDouble.Max(baseIncome, 0.5d);
            BigDouble cash = s.State.Wallet.Cash;

            Move best = null, bestAffordable = null;
            double bestScore = double.MaxValue, bestAffordableScore = double.MaxValue;
            foreach (var m in moves)
            {
                m.Apply(); s.Stats.Invalidate();
                BigDouble after = s.Production.Compute(true, false).IncomePerSecond;
                m.Revert(); s.Stats.Invalidate();

                BigDouble delta = after - baseIncome;
                double wait = Math.Max(0d, ((m.Cost - cash) / income).ToDouble());
                double score;
                if (delta.IsPositive) score = wait + (m.Cost / delta).ToDouble();
                else if (m.Cost < cash * 0.03d) score = 1e6; // cheap utility upgrades bought with spare change
                else continue;

                if (score < bestScore) { bestScore = score; best = m; }
                if (m.Cost <= cash && score < bestAffordableScore) { bestAffordableScore = score; bestAffordable = m; }
            }
            s.RefreshSnapshot();

            // Like a player: buy something affordable if it pays back before the "ideal" item is affordable.
            if (best != null && best.Cost > cash && bestAffordable != null)
            {
                double waitForBest = ((best.Cost - cash) / income).ToDouble();
                if (bestAffordableScore < waitForBest * 1.5d) return bestAffordable;
            }
            return best;
        }

        private static List<Move> Moves(GameSession s)
        {
            var db = s.Database;
            var run = s.State.Run;
            var list = new List<Move>();

            foreach (var b in db.breeds)
            {
                var breed = b;
                var bs = run.GetBreed(breed.id);
                if (bs.Unlocked)
                {
                    var plan = PlanStagesFor(s, () => bs.Owned++, () => bs.Owned--, out BigDouble stageCost);
                    BigDouble chickenCost = s.Purchases.QuoteChickens(breed, BuyAmount.One).Cost;
                    if (plan.Sum() > 0)
                        list.Add(new Move
                        {
                            Name = "grow:" + breed.id, Cost = chickenCost + stageCost,
                            Apply = () => { bs.Owned++; for (int i = 0; i < 3; i++) run.StageLevels[i] += plan[i]; },
                            Revert = () => { bs.Owned--; for (int i = 0; i < 3; i++) run.StageLevels[i] -= plan[i]; },
                            Buy = () =>
                            {
                                bool ok = s.Purchases.TryBuyChickens(breed, BuyAmount.One);
                                for (int i = 0; i < 3; i++) for (int k = 0; k < plan[i]; k++) ok &= s.Purchases.TryUpgradeStage((PipelineStage)i);
                                return ok;
                            },
                        });
                    list.Add(new Move
                    {
                        Name = "chicken:" + breed.id + "#" + (bs.Owned + 1), Cost = chickenCost,
                        Apply = () => bs.Owned++, Revert = () => bs.Owned--,
                        Buy = () => s.Purchases.TryBuyChickens(breed, BuyAmount.One),
                    });
                }
                else if (s.Purchases.IsCoopAvailable(breed, out _))
                {
                    list.Add(new Move
                    {
                        Name = "coop:" + breed.id, Cost = breed.coopUnlockCost + breed.chickenBaseCost * s.Stats.Get(StatType.ChickenCost),
                        Apply = () => { bs.Unlocked = true; bs.Owned = 1; },
                        Revert = () => { bs.Unlocked = false; bs.Owned = 0; },
                        Buy = () => s.Purchases.TryUnlockCoop(breed) && s.Purchases.TryBuyChickens(breed, BuyAmount.One),
                    });
                }
            }

            BigDouble allStages = BigDouble.Zero;
            foreach (PipelineStage st in Enum.GetValues(typeof(PipelineStage)))
            {
                var stage = st;
                int i = (int)stage;
                allStages += s.Purchases.StageUpgradeCost(stage);
                list.Add(new Move
                {
                    Name = "stage:" + stage + "#" + (run.StageLevels[i] + 1), Cost = s.Purchases.StageUpgradeCost(stage),
                    Apply = () => run.StageLevels[i]++, Revert = () => run.StageLevels[i]--,
                    Buy = () => s.Purchases.TryUpgradeStage(stage),
                });
                if (!s.Production.HasManager(stage))
                    list.Add(new Move
                    {
                        Name = "manager:" + stage, Cost = s.Purchases.ManagerCost(stage),
                        Apply = () => run.Managers[i] = true, Revert = () => run.Managers[i] = false,
                        Buy = () => s.Purchases.TryHireManager(stage),
                    });
            }
            list.Add(new Move
            {
                Name = "stages:all", Cost = allStages,
                Apply = () => { for (int i = 0; i < 3; i++) run.StageLevels[i]++; },
                Revert = () => { for (int i = 0; i < 3; i++) run.StageLevels[i]--; },
                Buy = () => s.Purchases.TryUpgradeStage(PipelineStage.Collect) & s.Purchases.TryUpgradeStage(PipelineStage.Pack) & s.Purchases.TryUpgradeStage(PipelineStage.Sell),
            });

            foreach (var c in db.cartons)
            {
                var carton = c;
                if (s.Purchases.IsCartonUnlocked(carton)) continue;
                list.Add(new Move
                {
                    Name = "carton:" + carton.id, Cost = carton.unlockCost,
                    Apply = () => run.UnlockedCartons.Add(carton.id), Revert = () => run.UnlockedCartons.Remove(carton.id),
                    Buy = () => s.Purchases.TryUnlockCarton(carton),
                });
            }

            foreach (var u in db.upgrades)
            {
                var upgrade = u;
                int lvl = run.GetUpgradeLevel(upgrade.id);
                if (lvl >= upgrade.maxLevel || !s.Purchases.IsUpgradeVisible(upgrade)) continue;
                list.Add(new Move
                {
                    Name = "upgrade:" + upgrade.id + "#" + (lvl + 1), Cost = s.Purchases.UpgradeCost(upgrade),
                    Apply = () => run.UpgradeLevels[upgrade.id] = lvl + 1, Revert = () => run.UpgradeLevels[upgrade.id] = lvl,
                    Buy = () => s.Purchases.TryBuyUpgrade(upgrade),
                });
            }
            return list;
        }

        /// <summary>Stage levels needed so the extra chicken's eggs actually reach the stall.</summary>
        private static int[] PlanStagesFor(GameSession s, Action apply, Action revert, out BigDouble cost)
        {
            var run = s.State.Run;
            var plan = new int[3];
            cost = BigDouble.Zero;
            apply();
            for (int guard = 0; guard < 12; guard++)
            {
                var snap = s.Production.Compute(true, false);
                if (snap.Bottleneck == null) break;
                var stage = snap.Bottleneck.Value;
                cost += s.Purchases.StageUpgradeCost(stage);
                run.StageLevels[(int)stage]++;
                plan[(int)stage]++;
            }
            for (int i = 0; i < 3; i++) run.StageLevels[i] -= plan[i];
            revert();
            return plan;
        }
    }
}
