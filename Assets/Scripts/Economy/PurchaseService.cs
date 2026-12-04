using GoldenCoop.Core;
using GoldenCoop.Data;

namespace GoldenCoop.Economy
{
    public enum BuyAmount { One = 1, Ten = 10, Hundred = 100, Max = -1 }

    /// <summary>Quote for buying chickens: how many and for how much.</summary>
    public readonly struct ChickenQuote
    {
        public readonly long Count;
        public readonly BigDouble Cost;
        public ChickenQuote(long count, BigDouble cost) { Count = count; Cost = cost; }
    }

    /// <summary>All Cash purchases during a run: coops, chickens, stages, managers, cartons, upgrades, grain.</summary>
    public sealed class PurchaseService
    {
        private readonly GameSession session;
        public PurchaseService(GameSession session) => this.session = session;

        private GameState State => session.State;
        private GameDatabase Db => session.Database;

        // ------------------------------------------------------------------ coops & chickens

        public bool IsCoopAvailable(BreedDefinition breed, out string lockReason)
        {
            lockReason = null;
            if (breed.requiredPrestiges > 0 && State.Prestige.TotalPrestigeCount < breed.requiredPrestiges)
            {
                lockReason = $"Requires {breed.requiredPrestiges} Prestige" + (breed.requiredPrestiges > 1 ? "s" : "");
                return false;
            }
            if (!string.IsNullOrEmpty(breed.requiredEstateId) && !State.Prestige.OwnedEstates.Contains(breed.requiredEstateId))
            {
                var estate = Db.Get<EstateDefinition>(breed.requiredEstateId);
                lockReason = $"Requires the {(estate != null ? estate.displayName : breed.requiredEstateId)} estate";
                return false;
            }
            return true;
        }

        public bool TryUnlockCoop(BreedDefinition breed)
        {
            var bs = State.Run.GetBreed(breed.id);
            if (bs.Unlocked || !IsCoopAvailable(breed, out _)) return false;
            if (!session.Wallet.TrySpendCash(breed.coopUnlockCost)) return false;
            bs.Unlocked = true;
            session.Events.RaiseToast($"{breed.displayName} coop built!", ToastKind.Success);
            session.Events.RaiseStatsInvalidated();
            return true;
        }

        public ChickenQuote QuoteChickens(BreedDefinition breed, BuyAmount amount)
        {
            var bs = State.Run.GetBreed(breed.id);
            BigDouble costMult = session.Stats.Get(StatType.ChickenCost);
            BigDouble baseCost = breed.chickenBaseCost * costMult;

            long count;
            if (amount == BuyAmount.Max)
            {
                count = BigDouble.MaxAffordable(baseCost, breed.chickenCostGrowth, bs.Owned, State.Wallet.Cash);
                if (count <= 0) count = 1; // show the price of the next one
            }
            else count = (long)amount;

            return new ChickenQuote(count, BigDouble.GeometricSeriesCost(baseCost, breed.chickenCostGrowth, bs.Owned, count));
        }

        public bool TryBuyChickens(BreedDefinition breed, BuyAmount amount)
        {
            var bs = State.Run.GetBreed(breed.id);
            if (!bs.Unlocked) return false;
            var quote = QuoteChickens(breed, amount);
            if (!session.Wallet.TrySpendCash(quote.Cost)) return false;

            long before = bs.Owned;
            bs.Owned += quote.Count;
            CheckMilestones(breed, before, bs.Owned);
            session.Events.RaiseStateChanged();
            return true;
        }

        /// <summary>Adds chickens for free (Golden Hatch, starting chickens).</summary>
        public void GrantChickens(BreedDefinition breed, long count)
        {
            var bs = State.Run.GetBreed(breed.id);
            bs.Unlocked = true;
            long before = bs.Owned;
            bs.Owned += count;
            CheckMilestones(breed, before, bs.Owned);
            session.Events.RaiseStateChanged();
        }

        private void CheckMilestones(BreedDefinition breed, long before, long after)
        {
            if (breed.milestones == null) return;
            foreach (int m in breed.milestones)
            {
                if (before >= m || after < m) continue;
                session.Events.RaiseMilestone($"{breed.displayName} x{m}: output x{breed.milestoneMultiplier:0.#}!");
                // Gems are granted only the first time a milestone is ever reached (not every run).
                string key = breed.id + ":" + m;
                if (breed.milestoneGems > 0 && State.Stats.ClaimedMilestones.Add(key))
                    session.Wallet.AddGems(breed.milestoneGems, $"{breed.displayName} milestone");
            }
        }

        // ------------------------------------------------------------------ pipeline stages

        public BigDouble StageUpgradeCost(PipelineStage stage)
        {
            var def = Db.GetStage(stage);
            int level = State.Run.StageLevels[(int)stage];
            return def.upgradeBaseCost * BigDouble.Pow(def.upgradeCostGrowth, level);
        }

        public bool IsStageMaxed(PipelineStage stage) => State.Run.StageLevels[(int)stage] >= Db.GetStage(stage).maxLevel;

        public bool TryUpgradeStage(PipelineStage stage)
        {
            if (IsStageMaxed(stage)) return false;
            if (!session.Wallet.TrySpendCash(StageUpgradeCost(stage))) return false;
            State.Run.StageLevels[(int)stage]++;
            session.Events.RaiseStateChanged();
            return true;
        }

        public BigDouble ManagerCost(PipelineStage stage)
            => Db.GetStage(stage).managerCost * session.Stats.Get(StatType.ManagerCost);

        public bool TryHireManager(PipelineStage stage)
        {
            if (session.Production.HasManager(stage)) return false;
            if (!session.Wallet.TrySpendCash(ManagerCost(stage))) return false;
            State.Run.Managers[(int)stage] = true;
            session.Events.RaiseToast($"{Db.GetStage(stage).managerName} hired! {StatNames.StageName(stage)} is now fully automated.", ToastKind.Success);
            session.Events.RaiseStateChanged();
            return true;
        }

        // ------------------------------------------------------------------ cartons

        public bool IsCartonUnlocked(CartonDefinition carton)
            => carton.unlockCost.IsZero || State.Run.UnlockedCartons.Contains(carton.id);

        public bool TryUnlockCarton(CartonDefinition carton)
        {
            if (IsCartonUnlocked(carton)) return false;
            if (!session.Wallet.TrySpendCash(carton.unlockCost)) return false;
            State.Run.UnlockedCartons.Add(carton.id);
            session.Events.RaiseToast($"Now packing {carton.displayName}!", ToastKind.Success);
            session.Events.RaiseStateChanged();
            return true;
        }

        // ------------------------------------------------------------------ run upgrades

        public bool IsUpgradeVisible(UpgradeDefinition upgrade)
            => State.Run.CashEarned >= upgrade.revealAtRunCash || State.Run.GetUpgradeLevel(upgrade.id) > 0;

        public BigDouble UpgradeCost(UpgradeDefinition upgrade) => upgrade.CostForLevel(State.Run.GetUpgradeLevel(upgrade.id));

        public bool TryBuyUpgrade(UpgradeDefinition upgrade)
        {
            int level = State.Run.GetUpgradeLevel(upgrade.id);
            if (level >= upgrade.maxLevel) return false;
            if (!session.Wallet.TrySpendCash(upgrade.CostForLevel(level))) return false;
            State.Run.UpgradeLevels[upgrade.id] = level + 1;
            session.Events.RaiseStatsInvalidated();
            return true;
        }

        // ------------------------------------------------------------------ grain

        /// <summary>Price to fill the silo; scales with income so it stays relevant all game.</summary>
        public BigDouble GrainFillCost()
        {
            var snap = session.Snapshot;
            BigDouble missing = snap.GrainCapacity - State.Wallet.Grain;
            if (!missing.IsPositive) return BigDouble.Zero;
            BigDouble fullPrice = BigDouble.Max(10d, snap.IncomePerSecond * Db.balance.grainPurchaseIncomeSeconds);
            return fullPrice * (missing / snap.GrainCapacity);
        }

        public bool TryBuyGrain()
        {
            var cost = GrainFillCost();
            if (!cost.IsPositive) return false;
            if (!session.Wallet.TrySpendCash(cost)) return false;
            FillGrain();
            return true;
        }

        public void FillGrain()
        {
            State.Wallet.Grain = session.Snapshot.GrainCapacity;
            session.Events.RaiseStateChanged();
        }
    }
}
