using System;
using GoldenCoop.Core;
using GoldenCoop.Data;

namespace GoldenCoop.Economy
{
    /// <summary>Per-second rates of the whole farm at one moment. Produced by ProductionModel.</summary>
    public sealed class ProductionSnapshot
    {
        public BigDouble[] BreedLayRates = Array.Empty<BigDouble>();   // eggs/s per breed (db.breeds order)
        public BigDouble[] BreedEggBaseValues = Array.Empty<BigDouble>(); // expected base value per egg, incl. golden/exotic
        public double[] BreedGoldenChance = Array.Empty<double>();

        public BigDouble LayRate;            // total eggs/s
        public BigDouble GoldenLayRate;      // golden eggs/s
        public BigDouble AverageBaseValue;   // base value per laid egg (before Egg Value / income multipliers)

        // Capacities at 100% efficiency; Sell is expressed in cartons/s.
        public BigDouble CollectCapacity;
        public BigDouble PackCapacity;
        public BigDouble SellCartonCapacity;

        // Effective rates after manager/idle efficiency; all in eggs/s.
        public BigDouble CollectRate;
        public BigDouble PackRate;
        public BigDouble SellEggRate;
        public BigDouble SellCartonRate;

        public BigDouble FlowEggsPerSecond;  // steady-state min of the pipeline
        public BigDouble SaleValuePerEgg;    // cash per egg at the stall, incl. carton & all multipliers
        public BigDouble IncomePerSecond;    // steady-state cash/s
        public PipelineStage? Bottleneck;    // null when laying is the limit

        public CartonDefinition ActiveCarton;
        public BigDouble NestCapacity;
        public BigDouble GrainCapacity;
        public BigDouble GrainRegen;
        public BigDouble GrainConsumption;
        public bool WellFed;
        public bool BoostActive;
        public double SynergyMultiplier;
    }

    /// <summary>
    /// Pure calculation of production rates from state + data + stats. Used by the live tick,
    /// offline progress, order sizing, the UI, and the headless pacing simulation.
    /// </summary>
    public sealed class ProductionModel
    {
        private readonly GameDatabase db;
        private readonly Func<GameState> stateProvider;
        private readonly StatSheet stats;
        private GameState state => stateProvider();

        public ProductionModel(GameDatabase db, Func<GameState> stateProvider, StatSheet stats)
        {
            this.db = db;
            this.stateProvider = stateProvider;
            this.stats = stats;
        }

        public ProductionSnapshot Compute() => Compute(state.Wallet.Grain.IsPositive, state.Boosts.ProductionBoostSeconds > 0);

        public ProductionSnapshot Compute(bool wellFed, bool boostActive)
        {
            var s = new ProductionSnapshot();
            var balance = db.balance;
            int breedCount = db.breeds.Count;
            s.BreedLayRates = new BigDouble[breedCount];
            s.BreedEggBaseValues = new BigDouble[breedCount];
            s.BreedGoldenChance = new double[breedCount];
            s.WellFed = wellFed;
            s.BoostActive = boostActive;

            double boost = boostActive ? balance.boostMultiplier : 1d;
            BigDouble layMultiplier = stats.Get(StatType.LayRate) * boost;
            if (wellFed) layMultiplier *= balance.wellFedLayMultiplier + stats.GetDouble(StatType.WellFedBonus);

            double globalRare = stats.GetDouble(StatType.RareChance);
            bool exotic = stats.HasPerk(AscensionPerkType.ExoticEggs);

            // Milestones across breeds feed the Mystic trait and the Flock Harmony perk.
            int totalMilestones = 0;
            int synergyBreeds = 0;
            for (int i = 0; i < breedCount; i++)
            {
                var def = db.breeds[i];
                var bs = state.Run.GetBreed(def.id);
                totalMilestones += MilestonesReached(def, bs.Owned);
                if (bs.Owned >= 25) synergyBreeds++;
            }
            s.SynergyMultiplier = stats.HasPerk(AscensionPerkType.TraitSynergy) ? 1d + 0.10d * synergyBreeds : 1d;

            BigDouble totalLay = BigDouble.Zero, totalValue = BigDouble.Zero, golden = BigDouble.Zero;
            BigDouble grainUse = BigDouble.Zero;

            for (int i = 0; i < breedCount; i++)
            {
                var def = db.breeds[i];
                var bs = state.Run.GetBreed(def.id);
                if (!bs.Unlocked || bs.Owned <= 0) continue;

                int reached = MilestonesReached(def, bs.Owned);
                BigDouble milestoneMult = BigDouble.Pow(def.milestoneMultiplier, reached);

                BigDouble rate = def.layRatePerChicken * (double)bs.Owned * milestoneMult * layMultiplier * s.SynergyMultiplier;

                double goldenChance = Math.Min(0.95d, def.rareChance + globalRare);
                double exoticChance = exotic ? balance.exoticEggChance : 0d;
                double rareFactor = 1d + goldenChance * (balance.goldenEggValueMultiplier - 1d)
                                       + exoticChance * (balance.exoticEggValueMultiplier - 1d);
                BigDouble value = def.eggValue * rareFactor * s.SynergyMultiplier;
                if (def.trait == BreedTrait.Mystic)
                    value *= 1d + 0.10d * (totalMilestones - reached);

                s.BreedLayRates[i] = rate;
                s.BreedEggBaseValues[i] = value;
                s.BreedGoldenChance[i] = goldenChance;

                totalLay += rate;
                totalValue += rate * value;
                golden += rate * goldenChance;
                grainUse += def.grainUsePerChicken * (double)bs.Owned;
            }

            s.LayRate = totalLay;
            s.GoldenLayRate = golden;
            s.AverageBaseValue = totalLay.IsPositive ? totalValue / totalLay : BigDouble.Zero;

            // Pipeline capacities.
            s.ActiveCarton = GetActiveCarton();
            int eggsPerCarton = s.ActiveCarton != null ? s.ActiveCarton.eggsPerCarton : 6;
            double cartonMult = s.ActiveCarton != null ? s.ActiveCarton.valueMultiplier : 1d;

            s.CollectCapacity = StageCapacity(PipelineStage.Collect) * stats.Get(StatType.CollectRate) * boost;
            s.PackCapacity = StageCapacity(PipelineStage.Pack) * stats.Get(StatType.PackRate) * boost;
            s.SellCartonCapacity = StageCapacity(PipelineStage.Sell) * stats.Get(StatType.SellRate) * boost;

            s.CollectRate = s.CollectCapacity * StageEfficiency(PipelineStage.Collect);
            s.PackRate = s.PackCapacity * StageEfficiency(PipelineStage.Pack);
            s.SellCartonRate = s.SellCartonCapacity * StageEfficiency(PipelineStage.Sell);
            s.SellEggRate = s.SellCartonRate * eggsPerCarton;

            // Steady-state flow and bottleneck.
            BigDouble flow = totalLay;
            s.Bottleneck = null;
            if (s.CollectRate < flow) { flow = s.CollectRate; s.Bottleneck = PipelineStage.Collect; }
            if (s.PackRate < flow) { flow = s.PackRate; s.Bottleneck = PipelineStage.Pack; }
            if (s.SellEggRate < flow) { flow = s.SellEggRate; s.Bottleneck = PipelineStage.Sell; }
            s.FlowEggsPerSecond = flow;

            s.SaleValuePerEgg = s.AverageBaseValue * cartonMult * SaleMultiplier();
            s.IncomePerSecond = flow * s.SaleValuePerEgg;

            // Buffers & grain.
            s.NestCapacity = (balance.baseNestCapacity + totalLay * balance.nestCapacitySecondsOfLaying) * stats.Get(StatType.NestCapacity);
            s.GrainCapacity = balance.baseGrainCapacity * stats.Get(StatType.GrainCapacity);
            s.GrainRegen = balance.baseGrainRegenPerSecond * stats.Get(StatType.GrainRegen);
            s.GrainConsumption = grainUse * stats.Get(StatType.GrainConsumption);
            return s;
        }

        /// <summary>Multiplier applied when cartons are sold: Egg Value * All Income.</summary>
        public BigDouble SaleMultiplier() => stats.Get(StatType.EggValue) * stats.Get(StatType.GlobalIncome);

        public BigDouble StageCapacity(PipelineStage stage)
        {
            var def = db.GetStage(stage);
            if (def == null) return BigDouble.Zero;
            int level = state.Run.StageLevels[(int)stage];
            BigDouble cap = def.baseRate * BigDouble.Pow(def.rateGrowthPerLevel, level);
            if (def.doublingEveryLevels > 0) cap *= BigDouble.Pow(2d, level / def.doublingEveryLevels);
            return cap;
        }

        public double StageEfficiency(PipelineStage stage)
        {
            if (HasManager(stage)) return 1d;
            var def = db.GetStage(stage);
            return def != null ? def.idleEfficiency : 0.25d;
        }

        public bool HasManager(PipelineStage stage)
        {
            if (state.Run.Managers[(int)stage]) return true;
            return stage == PipelineStage.Collect && state.Monetization.AutoCollectorOwned;
        }

        public CartonDefinition GetActiveCarton()
        {
            CartonDefinition best = null;
            foreach (var c in db.CartonsByTier)
            {
                bool unlocked = c.unlockCost.IsZero || state.Run.UnlockedCartons.Contains(c.id);
                if (unlocked && (best == null || c.tier > best.tier)) best = c;
            }
            return best;
        }

        public static int MilestonesReached(BreedDefinition def, long owned)
        {
            int count = 0;
            if (def.milestones == null) return 0;
            foreach (int m in def.milestones)
                if (owned >= m) count++;
            return count;
        }

        public static int NextMilestone(BreedDefinition def, long owned)
        {
            if (def.milestones == null) return -1;
            foreach (int m in def.milestones)
                if (owned < m) return m;
            return -1;
        }
    }
}
