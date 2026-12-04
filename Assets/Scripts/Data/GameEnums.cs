using System;

namespace GoldenCoop.Data
{
    /// <summary>Every tunable number that upgrades, estates and perks can modify.</summary>
    public enum StatType
    {
        LayRate = 0,              // multiplier on eggs/s
        EggValue = 1,             // multiplier on $ per egg
        RareChance = 2,           // additive chance of a Golden egg (0..1)
        CollectRate = 3,          // multiplier on Collect stage capacity
        PackRate = 4,             // multiplier on Pack stage capacity
        SellRate = 5,             // multiplier on Stall capacity
        NestCapacity = 6,         // multiplier on nest buffer size
        GrainCapacity = 7,        // multiplier on silo size
        GrainRegen = 8,           // multiplier on passive grain regen
        GrainConsumption = 9,     // multiplier on grain eaten (lower is better)
        OfflineCapHours = 10,     // additive hours on the offline cap
        OfflineEfficiency = 11,   // additive fraction on offline efficiency
        StartingCash = 12,        // multiplier on run starting cash
        ManagerCost = 13,         // multiplier on manager cost (lower is better)
        OrderReward = 14,         // multiplier on order cash rewards
        TapPower = 15,            // multiplier on manual tap strength
        PrestigeTokenGain = 16,   // multiplier on Prestige Tokens earned
        AscensionShardGain = 17,  // multiplier on Ascension Shards earned
        ChickenCost = 18,         // multiplier on chicken prices (lower is better)
        GlobalIncome = 19,        // multiplier on all cash income
        WellFedBonus = 20,        // additive bonus on top of the base well-fed lay bonus
    }

    public enum ModifierMode
    {
        /// <summary>Adds value * level to the stat's additive pool.</summary>
        AddPerLevel = 0,
        /// <summary>Multiplies the stat by value ^ level.</summary>
        MultiplyPerLevel = 1,
    }

    public enum PipelineStage
    {
        Collect = 0,
        Pack = 1,
        Sell = 2,
    }

    public enum BreedTrait
    {
        None = 0,
        FastLayer = 1,       // high eggs/s
        HeavyEggs = 2,       // high $ per egg
        RareEggs = 3,        // high Golden egg chance
        GrainEfficient = 4,  // eats less grain
        Mystic = 5,          // boosted by every other breed's milestones
    }

    public enum AscensionPerkType
    {
        StatModifier = 0,     // only applies its modifiers
        KeepManagers = 1,     // automation managers survive Prestige
        ExoticEggs = 2,       // unlocks Exotic eggs (very rare, very valuable)
        TraitSynergy = 3,     // breeds with 25+ chickens boost every breed
        StartWithEstate = 4,  // first estate is owned at the start of every Ascension
        KeepCartons = 5,      // unlocked carton types survive Prestige
    }

    public enum OrderRequestKind
    {
        AnyEggs = 0,
        BreedEggs = 1,
        GoldenEggs = 2,
    }

    public enum ShopProductKind
    {
        GemPack = 0,      // consumable
        StarterPack = 1,  // non-consumable bundle
    }

    public enum GemOfferKind
    {
        TimeWarp = 0,       // instant cash equal to N hours of production
        GoldenHatch = 1,    // free chickens of the best unlocked breed
        GrainDelivery = 2,  // fills the silo
        ProductionBoost = 3,// adds boost minutes (gem alternative to ads)
    }

    /// <summary>Rewarded ad placements. Ids double as analytics/ad-unit keys.</summary>
    public enum AdPlacement
    {
        ProductionBoost = 0,
        GrainRefill = 1,
        OrderRush = 2,
        OfflineDouble = 3,
    }

    [Serializable]
    public struct StatModifier
    {
        public StatType stat;
        public ModifierMode mode;
        [UnityEngine.Tooltip("AddPerLevel: amount added per level. MultiplyPerLevel: factor per level (e.g. 1.25).")]
        public double value;

        public StatModifier(StatType stat, ModifierMode mode, double value)
        {
            this.stat = stat;
            this.mode = mode;
            this.value = value;
        }

        public static StatModifier Mul(StatType stat, double factor) => new StatModifier(stat, ModifierMode.MultiplyPerLevel, factor);
        public static StatModifier Add(StatType stat, double amount) => new StatModifier(stat, ModifierMode.AddPerLevel, amount);

        /// <summary>English, player-facing description of one level of this modifier.</summary>
        public string Describe()
        {
            string name = StatNames.Get(stat);
            if (mode == ModifierMode.MultiplyPerLevel)
            {
                if (value < 1d) return $"-{(1d - value) * 100d:0.#}% {name}";
                return $"x{value:0.##} {name}";
            }
            switch (stat)
            {
                case StatType.RareChance:
                case StatType.OfflineEfficiency:
                case StatType.WellFedBonus:
                    return $"+{value * 100d:0.#}% {name}";
                case StatType.OfflineCapHours:
                    return $"+{value:0.#}h {name}";
                default:
                    // Multiplier stats start at 1, so an additive 0.5 reads as +50%.
                    return $"+{value * 100d:0.#}% {name}";
            }
        }
    }

    public static class StatNames
    {
        public static string Get(StatType stat)
        {
            switch (stat)
            {
                case StatType.LayRate: return "Lay Speed";
                case StatType.EggValue: return "Egg Value";
                case StatType.RareChance: return "Golden Egg Chance";
                case StatType.CollectRate: return "Collecting Speed";
                case StatType.PackRate: return "Packing Speed";
                case StatType.SellRate: return "Stall Speed";
                case StatType.NestCapacity: return "Nest Capacity";
                case StatType.GrainCapacity: return "Silo Capacity";
                case StatType.GrainRegen: return "Grain Growth";
                case StatType.GrainConsumption: return "Grain Use";
                case StatType.OfflineCapHours: return "Offline Time Cap";
                case StatType.OfflineEfficiency: return "Offline Earnings";
                case StatType.StartingCash: return "Starting Cash";
                case StatType.ManagerCost: return "Manager Cost";
                case StatType.OrderReward: return "Order Rewards";
                case StatType.TapPower: return "Tap Power";
                case StatType.PrestigeTokenGain: return "Prestige Token Gain";
                case StatType.AscensionShardGain: return "Ascension Shard Gain";
                case StatType.ChickenCost: return "Chicken Prices";
                case StatType.GlobalIncome: return "All Income";
                case StatType.WellFedBonus: return "Well-Fed Bonus";
                default: return stat.ToString();
            }
        }

        public static string StageName(PipelineStage stage)
        {
            switch (stage)
            {
                case PipelineStage.Collect: return "Collecting";
                case PipelineStage.Pack: return "Packing";
                case PipelineStage.Sell: return "Roadside Stall";
                default: return stage.ToString();
            }
        }
    }
}
