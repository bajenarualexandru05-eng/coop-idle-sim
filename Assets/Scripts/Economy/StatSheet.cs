using System;
using System.Collections.Generic;
using GoldenCoop.Core;
using GoldenCoop.Data;

namespace GoldenCoop.Economy
{
    /// <summary>
    /// Aggregates every modifier source (run upgrades, prestige upgrades, estates, ascension perks,
    /// token/shard income bonuses) into final stat values: (base + additive) * multiplicative.
    /// Rebuilt lazily whenever GameEvents.StatsInvalidated fires.
    /// </summary>
    public sealed class StatSheet
    {
        private static readonly int StatCount = Enum.GetValues(typeof(StatType)).Length;

        private readonly double[] additive = new double[StatCount];
        private readonly BigDouble[] multiplicative = new BigDouble[StatCount];
        private readonly HashSet<AscensionPerkType> perks = new HashSet<AscensionPerkType>();
        private bool dirty = true;

        private readonly GameDatabase db;
        private readonly Func<GameState> stateProvider;
        private GameState state => stateProvider();

        /// <param name="stateProvider">Returns the live state (it can be replaced by import/reset).</param>
        public StatSheet(GameDatabase db, Func<GameState> stateProvider, GameEvents events)
        {
            this.db = db;
            this.stateProvider = stateProvider;
            events.StatsInvalidated += Invalidate;
        }

        public void Invalidate() => dirty = true;

        /// <summary>Final stat value. Multiplier stats start at 1, additive stats at their configured base.</summary>
        public BigDouble Get(StatType stat)
        {
            EnsureBuilt();
            int i = (int)stat;
            return (BaseValue(stat) + additive[i]) * multiplicative[i];
        }

        public double GetDouble(StatType stat) => Get(stat).ToDouble();

        public bool HasPerk(AscensionPerkType type)
        {
            EnsureBuilt();
            return perks.Contains(type);
        }

        /// <summary>The income multiplier from lifetime Prestige Tokens this Ascension.</summary>
        public BigDouble TokenIncomeMultiplier =>
            BigDouble.One + state.Prestige.LifetimeTokens * db.balance.incomeBonusPerLifetimeToken;

        /// <summary>The permanent income multiplier from lifetime Ascension Shards.</summary>
        public BigDouble ShardIncomeMultiplier =>
            BigDouble.One + state.Ascension.LifetimeShards * db.balance.incomeBonusPerLifetimeShard;

        private double BaseValue(StatType stat)
        {
            switch (stat)
            {
                case StatType.RareChance:
                case StatType.WellFedBonus:
                    return 0d;
                case StatType.OfflineCapHours:
                    return db.balance.baseOfflineCapHours;
                case StatType.OfflineEfficiency:
                    return db.balance.baseOfflineEfficiency;
                default:
                    return 1d;
            }
        }

        private void EnsureBuilt()
        {
            if (!dirty) return;
            dirty = false;

            for (int i = 0; i < StatCount; i++)
            {
                additive[i] = 0d;
                multiplicative[i] = BigDouble.One;
            }
            perks.Clear();

            foreach (var upgrade in db.upgrades)
            {
                if (upgrade == null) continue;
                Apply(upgrade.modifiers, state.Run.GetUpgradeLevel(upgrade.id));
            }

            foreach (var upgrade in db.prestigeUpgrades)
            {
                if (upgrade == null) continue;
                Apply(upgrade.modifiers, state.Prestige.GetUpgradeLevel(upgrade.id));
            }

            foreach (var estate in db.estates)
            {
                if (estate == null || !state.Prestige.OwnedEstates.Contains(estate.id)) continue;
                Apply(estate.modifiers, 1);
            }

            foreach (var perk in db.ascensionPerks)
            {
                if (perk == null) continue;
                int level = state.Ascension.GetPerkLevel(perk.id);
                if (level <= 0) continue;
                perks.Add(perk.perkType);
                Apply(perk.modifiers, level);
            }

            int g = (int)StatType.GlobalIncome;
            multiplicative[g] *= TokenIncomeMultiplier * ShardIncomeMultiplier;
        }

        private void Apply(List<StatModifier> modifiers, int level)
        {
            if (level <= 0 || modifiers == null) return;
            foreach (var m in modifiers)
            {
                int i = (int)m.stat;
                if (m.mode == ModifierMode.AddPerLevel)
                    additive[i] += m.value * level;
                else
                    multiplicative[i] *= BigDouble.Pow(m.value, level);
            }
        }
    }
}
