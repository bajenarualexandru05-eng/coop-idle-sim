using System;
using GoldenCoop.Core;
using GoldenCoop.Data;
using GoldenCoop.Economy;

namespace GoldenCoop.Progression
{
    /// <summary>
    /// Prestige ("Relocate to a New Estate") and Ascension ("Ancient Coop Ascension").
    ///
    /// Prestige Tokens:  floor(tokenScale * (runCash / threshold) ^ tokenExponent * TokenGain)
    ///   - each token ever earned this Ascension gives +2% All Income (spending does not reduce it).
    /// Ascension Shards: floor(shardScale * (lifetimeTokens / ascThreshold) ^ shardExponent * ShardGain)
    ///   - each lifetime shard gives +10% All Income forever.
    /// </summary>
    public sealed class PrestigeAscensionSystem
    {
        private readonly GameSession session;
        public PrestigeAscensionSystem(GameSession session) => this.session = session;

        private GameState State => session.State;
        private BalanceConfig Balance => session.Database.balance;
        private GameDatabase Db => session.Database;

        // ================================================================== PRESTIGE

        public BigDouble PrestigeThreshold => Balance.prestigeThreshold;

        /// <summary>0..1 progress toward being able to Prestige this run.</summary>
        public double PrestigeProgress => Math.Min(1d, (State.Run.CashEarned / PrestigeThreshold).ToDouble());

        public bool CanPrestige => State.Run.CashEarned >= PrestigeThreshold;

        public BigDouble TokensForRunCash(BigDouble runCash)
        {
            if (runCash < PrestigeThreshold) return BigDouble.Zero;
            var raw = Balance.prestigeTokenScale * BigDouble.Pow(runCash / PrestigeThreshold, Balance.prestigeTokenExponent)
                      * session.Stats.Get(StatType.PrestigeTokenGain);
            return BigDouble.FloorTolerant(raw);
        }

        /// <summary>Live preview: tokens gained if the player prestiges right now.</summary>
        public BigDouble PreviewTokens => TokensForRunCash(State.Run.CashEarned);

        /// <summary>Run cash needed for the next whole token (for "next token at $X").</summary>
        public BigDouble RunCashForNextToken()
        {
            BigDouble next = PreviewTokens + 1d;
            BigDouble perScale = next / (Balance.prestigeTokenScale * session.Stats.Get(StatType.PrestigeTokenGain));
            return PrestigeThreshold * BigDouble.Pow(perScale, 1d / Balance.prestigeTokenExponent);
        }

        /// <summary>Income multiplier after prestiging now (from the extra lifetime tokens).</summary>
        public BigDouble PreviewIncomeMultiplierAfterPrestige()
        {
            var b = Balance.incomeBonusPerLifetimeToken;
            var now = BigDouble.One + State.Prestige.LifetimeTokens * b;
            var after = BigDouble.One + (State.Prestige.LifetimeTokens + PreviewTokens) * b;
            return after / now;
        }

        public bool TryPrestige()
        {
            if (!CanPrestige) return false;
            BigDouble tokens = PreviewTokens;

            State.Wallet.PrestigeTokens += tokens;
            State.Prestige.LifetimeTokens += tokens;
            State.Prestige.PrestigeCount++;
            State.Prestige.TotalPrestigeCount++;
            State.Prestige.BestRunCash = BigDouble.Max(State.Prestige.BestRunCash, State.Run.CashEarned);

            StartNewRun();
            session.Wallet.AddGems(Balance.gemsPerPrestige, "Prestige");
            session.Events.RaiseToast($"Relocated to a new estate! +{BigDoubleFormatter.Format(tokens)} Prestige Tokens", ToastKind.Reward);
            session.Events.RaisePrestiged(tokens);
            return true;
        }

        // ------------------------------------------------------------------ prestige upgrades

        public BigDouble PrestigeUpgradeCost(PrestigeUpgradeDefinition def)
            => def.CostForLevel(State.Prestige.GetUpgradeLevel(def.id));

        public bool IsPrestigeUpgradeVisible(PrestigeUpgradeDefinition def)
            => string.IsNullOrEmpty(def.requiredEstateId) || State.Prestige.OwnedEstates.Contains(def.requiredEstateId);

        public bool TryBuyPrestigeUpgrade(PrestigeUpgradeDefinition def)
        {
            int level = State.Prestige.GetUpgradeLevel(def.id);
            if (level >= def.maxLevel || !IsPrestigeUpgradeVisible(def)) return false;
            if (!session.Wallet.TrySpendTokens(def.CostForLevel(level))) return false;
            State.Prestige.UpgradeLevels[def.id] = level + 1;
            session.Events.RaiseStatsInvalidated();
            return true;
        }

        // ------------------------------------------------------------------ estates

        public bool IsEstateOwned(EstateDefinition def) => State.Prestige.OwnedEstates.Contains(def.id);

        public bool IsEstateAvailable(EstateDefinition def)
            => string.IsNullOrEmpty(def.previousEstateId) || State.Prestige.OwnedEstates.Contains(def.previousEstateId);

        public bool TryBuyEstate(EstateDefinition def)
        {
            if (IsEstateOwned(def) || !IsEstateAvailable(def)) return false;
            if (!session.Wallet.TrySpendTokens(def.tokenCost)) return false;
            State.Prestige.OwnedEstates.Add(def.id);
            session.Events.RaiseToast($"Estate acquired: {def.displayName}!", ToastKind.Success);
            session.Events.RaiseStatsInvalidated();
            return true;
        }

        // ================================================================== ASCENSION

        public bool IsAscensionUnlocked =>
            State.Ascension.AscensionCount > 0 || State.Prestige.TotalPrestigeCount >= Balance.ascensionRequiredPrestiges;

        public bool CanAscend =>
            State.Prestige.PrestigeCount >= Balance.ascensionRequiredPrestiges &&
            State.Prestige.LifetimeTokens >= Balance.ascensionTokenThreshold;

        public double AscensionProgress
        {
            get
            {
                double tokens = Math.Min(1d, (State.Prestige.LifetimeTokens / Balance.ascensionTokenThreshold).ToDouble());
                double prestiges = Math.Min(1d, State.Prestige.PrestigeCount / (double)Math.Max(1, Balance.ascensionRequiredPrestiges));
                return Math.Min(tokens, prestiges);
            }
        }

        public BigDouble PreviewShards
        {
            get
            {
                if (State.Prestige.LifetimeTokens < Balance.ascensionTokenThreshold) return BigDouble.Zero;
                var raw = Balance.shardScale * BigDouble.Pow(State.Prestige.LifetimeTokens / Balance.ascensionTokenThreshold, Balance.shardExponent)
                          * session.Stats.Get(StatType.AscensionShardGain);
                return BigDouble.FloorTolerant(raw);
            }
        }

        public bool TryAscend()
        {
            if (!CanAscend) return false;
            BigDouble shards = PreviewShards;

            State.Wallet.AscensionShards += shards;
            State.Ascension.LifetimeShards += shards;
            State.Ascension.AscensionCount++;

            // Reset the Prestige layer.
            State.Wallet.PrestigeTokens = BigDouble.Zero;
            State.Prestige.LifetimeTokens = BigDouble.Zero;
            State.Prestige.PrestigeCount = 0;
            State.Prestige.UpgradeLevels.Clear();
            State.Prestige.OwnedEstates.Clear();
            session.Events.RaiseStatsInvalidated(); // perks below are read from fresh stats

            ApplyAscensionStartPerks();
            StartNewRun();
            session.Wallet.AddGems(Balance.gemsPerAscension, "Ascension");
            session.Events.RaiseToast($"The Ancient Coop awakens! +{BigDoubleFormatter.Format(shards)} Ascension Shards", ToastKind.Reward);
            session.Events.RaiseAscended(shards);
            return true;
        }

        private void ApplyAscensionStartPerks()
        {
            if (session.Stats.HasPerk(AscensionPerkType.StartWithEstate) && Db.estates.Count > 0 && Db.estates[0] != null)
                State.Prestige.OwnedEstates.Add(Db.estates[0].id);
        }

        public BigDouble PerkCost(AscensionPerkDefinition def) => def.CostForLevel(State.Ascension.GetPerkLevel(def.id));

        public bool TryBuyPerk(AscensionPerkDefinition def)
        {
            int level = State.Ascension.GetPerkLevel(def.id);
            if (level >= def.maxLevel) return false;
            if (!session.Wallet.TrySpendShards(def.CostForLevel(level))) return false;
            State.Ascension.PerkLevels[def.id] = level + 1;
            session.Events.RaiseStatsInvalidated();
            // A newly bought StartWithEstate perk pays off immediately.
            if (def.perkType == AscensionPerkType.StartWithEstate) { ApplyAscensionStartPerks(); session.Events.RaiseStatsInvalidated(); }
            return true;
        }

        // ================================================================== RUN RESET

        /// <summary>Resets the run (Cash, Grain, coops, chickens, run upgrades, buffers, orders) and applies start bonuses.</summary>
        public void StartNewRun()
        {
            var old = State.Run;
            bool keepManagers = session.Stats.HasPerk(AscensionPerkType.KeepManagers);
            bool keepCartons = session.Stats.HasPerk(AscensionPerkType.KeepCartons);

            var run = new RunState();
            if (keepManagers) Array.Copy(old.Managers, run.Managers, run.Managers.Length);
            if (keepCartons) foreach (var c in old.UnlockedCartons) run.UnlockedCartons.Add(c);
            State.Run = run;
            session.Events.RaiseStatsInvalidated(); // run upgrades are gone

            foreach (var breed in Db.breeds)
            {
                var bs = run.GetBreed(breed.id);
                bs.Unlocked = breed.coopUnlockCost.IsZero && session.Purchases.IsCoopAvailable(breed, out _);
            }
            if (Db.breeds.Count > 0 && Balance.startingChickens > 0)
            {
                var first = run.GetBreed(Db.breeds[0].id);
                first.Unlocked = true;
                first.Owned = Balance.startingChickens;
            }

            State.Wallet.Cash = Balance.startingCash * session.Stats.Get(StatType.StartingCash);
            session.RefreshSnapshot();
            State.Wallet.Grain = session.Snapshot.GrainCapacity;
            run.NextOrderAtRunTime = Balance.firstOrderDelaySeconds;
            session.RefreshSnapshot();
            session.Events.RaiseStateChanged();
        }
    }
}
