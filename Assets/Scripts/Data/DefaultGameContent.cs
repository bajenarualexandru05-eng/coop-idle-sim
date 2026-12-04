using System.Collections.Generic;
using GoldenCoop.Core;
using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>
    /// Builds the tuned default content in code. Used by:
    ///  - the editor menu "Golden Coop > Create Default Game Data" (saves these as .asset files you can tweak),
    ///  - GameBootstrapper as a fallback when no GameDatabase is assigned (instant play),
    ///  - the headless pacing simulation (Docs/BALANCE.md) that verifies the 20-30 minute first Prestige.
    /// </summary>
    public static class DefaultGameContent
    {
        public static GameDatabase Create()
        {
            var db = ScriptableObject.CreateInstance<GameDatabase>();
            db.name = "GameDatabase";
            db.balance = ScriptableObject.CreateInstance<BalanceConfig>();
            db.balance.name = "BalanceConfig";

            db.breeds = CreateBreeds();
            db.cartons = CreateCartons();
            db.stages = CreateStages();
            db.upgrades = CreateUpgrades();
            db.prestigeUpgrades = CreatePrestigeUpgrades();
            db.estates = CreateEstates();
            db.ascensionPerks = CreatePerks();
            db.orderTemplates = CreateOrders();
            db.shopProducts = CreateProducts();
            db.gemOffers = CreateGemOffers();
            db.BuildLookup();
            return db;
        }

        private static T Make<T>(string id, string displayName, string description) where T : DefinitionBase
        {
            var def = ScriptableObject.CreateInstance<T>();
            def.id = id;
            def.name = id;
            def.displayName = displayName;
            def.description = description;
            return def;
        }

        // ------------------------------------------------------------------ breeds

        private static List<BreedDefinition> CreateBreeds()
        {
            var list = new List<BreedDefinition>();

            var rustic = Make<BreedDefinition>("breed_rustic_brown", "Rustic Brown", "Hardy farmyard hens. Cheap, cheerful and easy to feed.");
            rustic.trait = BreedTrait.GrainEfficient; rustic.traitLabel = "Hardy Forager: eats half the grain";
            rustic.coopColor = new Color(0.62f, 0.42f, 0.25f);
            rustic.coopUnlockCost = 0; rustic.chickenBaseCost = 5; rustic.chickenCostGrowth = 1.13;
            rustic.layRatePerChicken = 0.5; rustic.eggValue = 1; rustic.rareChance = 0.01; rustic.grainUsePerChicken = 0.005;
            list.Add(rustic);

            var early = Make<BreedDefinition>("breed_early_bird", "Early Bird", "Up before the rooster. Lays eggs at a remarkable pace.");
            early.trait = BreedTrait.FastLayer; early.traitLabel = "Fast Layer: 3x lay speed";
            early.coopColor = new Color(0.95f, 0.75f, 0.35f);
            early.coopUnlockCost = 600; early.chickenBaseCost = 100; early.chickenCostGrowth = 1.14;
            early.layRatePerChicken = 1.5; early.eggValue = 1.5; early.rareChance = 0.01; early.grainUsePerChicken = 0.01;
            list.Add(early);

            var jumbo = Make<BreedDefinition>("breed_jumbo_speckled", "Jumbo Speckled", "Big birds, bigger eggs. Bakers pay extra for these.");
            jumbo.trait = BreedTrait.HeavyEggs; jumbo.traitLabel = "Heavy Eggs: high value per egg";
            jumbo.coopColor = new Color(0.55f, 0.6f, 0.65f);
            jumbo.coopUnlockCost = 20000; jumbo.chickenBaseCost = 3000; jumbo.chickenCostGrowth = 1.15;
            jumbo.layRatePerChicken = 0.6; jumbo.eggValue = 10; jumbo.rareChance = 0.02; jumbo.grainUsePerChicken = 0.02;
            list.Add(jumbo);

            var golden = Make<BreedDefinition>("breed_golden_crest", "Golden Crest", "A shimmering crest and a habit of laying Golden eggs.");
            golden.trait = BreedTrait.RareEggs; golden.traitLabel = "Lucky: 12% Golden egg chance";
            golden.coopColor = new Color(1f, 0.84f, 0.2f);
            golden.coopUnlockCost = 400000; golden.chickenBaseCost = 60000; golden.chickenCostGrowth = 1.16;
            golden.layRatePerChicken = 0.8; golden.eggValue = 120; golden.rareChance = 0.12; golden.grainUsePerChicken = 0.03;
            list.Add(golden);

            var phoenix = Make<BreedDefinition>("breed_phoenix_mystic", "Phoenix Mystic", "A legendary bird from the old estates. Grows stronger with every milestone of your flock.");
            phoenix.trait = BreedTrait.Mystic; phoenix.traitLabel = "Mystic: +10% egg value per milestone of other breeds";
            phoenix.coopColor = new Color(0.9f, 0.3f, 0.2f);
            phoenix.coopUnlockCost = 4e6; phoenix.chickenBaseCost = 6e5; phoenix.chickenCostGrowth = 1.17;
            phoenix.layRatePerChicken = 1.0; phoenix.eggValue = 1500; phoenix.rareChance = 0.05; phoenix.grainUsePerChicken = 0.05;
            phoenix.requiredPrestiges = 1;
            list.Add(phoenix);

            return list;
        }

        // ------------------------------------------------------------------ cartons & stages

        private static List<CartonDefinition> CreateCartons()
        {
            var six = Make<CartonDefinition>("carton_six_pack", "6-Pack Carton", "The classic half-dozen.");
            six.eggsPerCarton = 6; six.valueMultiplier = 1.0; six.unlockCost = 0; six.tier = 0;

            var dozen = Make<CartonDefinition>("carton_dozen", "12-Pack Carton", "A full dozen. Sells 2x the eggs per stall sale, +20% value.");
            dozen.eggsPerCarton = 12; dozen.valueMultiplier = 1.2; dozen.unlockCost = 6000; dozen.tier = 1;

            var jumbo = Make<CartonDefinition>("carton_jumbo_box", "Jumbo Box", "30 eggs in a sturdy wooden box. Premium shoppers love it: +50% value.");
            jumbo.eggsPerCarton = 30; jumbo.valueMultiplier = 1.5; jumbo.unlockCost = 750000; jumbo.tier = 2;

            return new List<CartonDefinition> { six, dozen, jumbo };
        }

        private static List<PipelineStageDefinition> CreateStages()
        {
            var collect = Make<PipelineStageDefinition>("stage_collect", "Egg Collecting", "Gather eggs from the nests onto trays.");
            collect.stage = PipelineStage.Collect; collect.baseRate = 6.0; collect.rateGrowthPerLevel = 1.25; collect.doublingEveryLevels = 25;
            collect.upgradeBaseCost = 15; collect.upgradeCostGrowth = 1.45; collect.idleEfficiency = 0.5; collect.tapSeconds = 1;
            collect.managerName = "Collector Clara"; collect.managerCost = 2500;
            collect.managerDescription = "Collects every nest at full speed, even while you're away.";

            var pack = Make<PipelineStageDefinition>("stage_pack", "Packing Station", "Sort eggs from trays into cartons.");
            pack.stage = PipelineStage.Pack; pack.baseRate = 5.0; pack.rateGrowthPerLevel = 1.25; pack.doublingEveryLevels = 25;
            pack.upgradeBaseCost = 25; pack.upgradeCostGrowth = 1.45; pack.idleEfficiency = 0.5; pack.tapSeconds = 1;
            pack.managerName = "Packer Pete"; pack.managerCost = 15000;
            pack.managerDescription = "Packs cartons at full speed around the clock.";

            var sell = Make<PipelineStageDefinition>("stage_sell", "Roadside Stall", "Sell cartons to passing customers (capacity in cartons/s).");
            sell.stage = PipelineStage.Sell; sell.baseRate = 0.7; sell.rateGrowthPerLevel = 1.25; sell.doublingEveryLevels = 25;
            sell.upgradeBaseCost = 35; sell.upgradeCostGrowth = 1.45; sell.idleEfficiency = 0.5; sell.tapSeconds = 1;
            sell.managerName = "Stallkeeper Sam"; sell.managerCost = 60000;
            sell.managerDescription = "Runs the stall at full speed so every carton sells.";

            return new List<PipelineStageDefinition> { collect, pack, sell };
        }

        // ------------------------------------------------------------------ run upgrades

        private static UpgradeDefinition Upgrade(string id, string name, string desc, StatModifier mod, BigDouble cost, double growth, int max, double reveal)
        {
            var u = Make<UpgradeDefinition>(id, name, desc);
            u.modifiers.Add(mod); u.baseCost = cost; u.costGrowth = growth; u.maxLevel = max; u.revealAtRunCash = reveal;
            return u;
        }

        private static List<UpgradeDefinition> CreateUpgrades() => new List<UpgradeDefinition>
        {
            Upgrade("upg_premium_feed", "Premium Feed", "Tastier feed makes every hen lay faster.",
                StatModifier.Mul(StatType.LayRate, 1.25), 250, 3.2, 30, 100),
            Upgrade("upg_painted_sign", "Hand-Painted Sign", "A charming sign lets you charge more per egg.",
                StatModifier.Mul(StatType.EggValue, 1.3), 600, 3.4, 30, 300),
            Upgrade("upg_strong_hands", "Strong Hands", "Every tap does more work.",
                StatModifier.Mul(StatType.TapPower, 1.5), 150, 3.0, 15, 50),
            Upgrade("upg_deep_nests", "Deep Straw Nests", "Nests hold more eggs before hens pause.",
                StatModifier.Mul(StatType.NestCapacity, 1.6), 120, 2.8, 20, 50),
            Upgrade("upg_grain_silo", "Bigger Silo", "Store more grain to keep the flock Well-Fed.",
                StatModifier.Mul(StatType.GrainCapacity, 1.6), 350, 2.8, 20, 200),
            Upgrade("upg_grain_field", "Grain Field", "Grow your own grain: faster silo refills.",
                StatModifier.Mul(StatType.GrainRegen, 1.6), 500, 3.0, 20, 300),
            Upgrade("upg_lucky_horseshoe", "Lucky Horseshoe", "+1% chance for Golden eggs (worth 10x).",
                StatModifier.Add(StatType.RareChance, 0.01), 3000, 4.0, 10, 2000),
            Upgrade("upg_bakery_contacts", "Bakery Contacts", "Customers pay more for completed orders.",
                StatModifier.Mul(StatType.OrderReward, 1.3), 5000, 3.5, 15, 3000),
        };

        // ------------------------------------------------------------------ prestige layer

        private static PrestigeUpgradeDefinition PUpgrade(string id, string name, string desc, StatModifier mod, double cost, double growth, int max, string estate = null)
        {
            var u = Make<PrestigeUpgradeDefinition>(id, name, desc);
            u.modifiers.Add(mod); u.baseTokenCost = cost; u.costGrowth = growth; u.maxLevel = max; u.requiredEstateId = estate;
            return u;
        }

        private static List<PrestigeUpgradeDefinition> CreatePrestigeUpgrades() => new List<PrestigeUpgradeDefinition>
        {
            PUpgrade("pu_heirloom_recipes", "Heirloom Recipes", "Grandma's recipes make your eggs famous.",
                StatModifier.Mul(StatType.EggValue, 1.5), 3, 1.6, 50),
            PUpgrade("pu_golden_feed", "Golden Feed Formula", "A secret blend for faster laying.",
                StatModifier.Mul(StatType.LayRate, 1.4), 3, 1.6, 50),
            PUpgrade("pu_nest_egg", "Nest Egg Savings", "Start every run with more cash.",
                StatModifier.Mul(StatType.StartingCash, 5), 2, 1.9, 20),
            PUpgrade("pu_farmhand_training", "Farmhand Training", "Automation Managers are cheaper to hire.",
                StatModifier.Mul(StatType.ManagerCost, 0.7), 4, 2.0, 8),
            PUpgrade("pu_efficient_lines", "Efficient Lines", "Egg collecting runs faster.",
                StatModifier.Mul(StatType.CollectRate, 1.3), 4, 1.7, 40),
            PUpgrade("pu_packing_mastery", "Packing Mastery", "Cartons are packed faster.",
                StatModifier.Mul(StatType.PackRate, 1.3), 4, 1.7, 40),
            PUpgrade("pu_famous_stall", "Famous Stall", "Word spreads: the stall sells more cartons.",
                StatModifier.Mul(StatType.SellRate, 1.3), 4, 1.7, 40),
            PUpgrade("pu_sweet_dreams", "Sweet Dreams", "+2h offline time cap.",
                StatModifier.Add(StatType.OfflineCapHours, 2), 6, 1.8, 8),
            PUpgrade("pu_breeders_discount", "Breeder's Discount", "Chickens are cheaper.",
                StatModifier.Mul(StatType.ChickenCost, 0.85), 5, 1.8, 20),
            PUpgrade("pu_valley_harvest", "Valley Harvest", "Grain Valley's fields feed the flock even better.",
                StatModifier.Add(StatType.WellFedBonus, 0.25), 10, 2.0, 10, "estate_grain_valley"),
            PUpgrade("pu_orchard_market", "Orchard Market", "Orchard Hill's market buys at premium prices.",
                StatModifier.Mul(StatType.GlobalIncome, 1.5), 25, 2.0, 20, "estate_orchard_hill"),
        };

        private static List<EstateDefinition> CreateEstates()
        {
            var valley = Make<EstateDefinition>("estate_grain_valley", "Grain Valley", "Rolling wheat fields. x3 Grain Growth, x1.5 Lay Speed.");
            valley.tokenCost = 15; valley.themeColor = new Color(0.86f, 0.78f, 0.4f);
            valley.modifiers.Add(StatModifier.Mul(StatType.GrainRegen, 3));
            valley.modifiers.Add(StatModifier.Mul(StatType.LayRate, 1.5));

            var orchard = Make<EstateDefinition>("estate_orchard_hill", "Orchard Hill", "Apple orchards and a bustling market. x2 Egg Value, x2 Order Rewards.");
            orchard.tokenCost = 75; orchard.previousEstateId = valley.id; orchard.themeColor = new Color(0.55f, 0.75f, 0.35f);
            orchard.modifiers.Add(StatModifier.Mul(StatType.EggValue, 2));
            orchard.modifiers.Add(StatModifier.Mul(StatType.OrderReward, 2));

            var plains = Make<EstateDefinition>("estate_golden_plains", "Golden Plains", "Legendary sun-gold meadows. x3 All Income, +3% Golden Egg Chance.");
            plains.tokenCost = 300; plains.previousEstateId = orchard.id; plains.themeColor = new Color(1f, 0.8f, 0.3f);
            plains.modifiers.Add(StatModifier.Mul(StatType.GlobalIncome, 3));
            plains.modifiers.Add(StatModifier.Add(StatType.RareChance, 0.03));

            return new List<EstateDefinition> { valley, orchard, plains };
        }

        // ------------------------------------------------------------------ ascension layer

        private static AscensionPerkDefinition Perk(string id, string name, string desc, AscensionPerkType type, double cost, double growth, int max, params StatModifier[] mods)
        {
            var p = Make<AscensionPerkDefinition>(id, name, desc);
            p.perkType = type; p.baseShardCost = cost; p.costGrowth = growth; p.maxLevel = max;
            p.modifiers.AddRange(mods);
            return p;
        }

        private static List<AscensionPerkDefinition> CreatePerks() => new List<AscensionPerkDefinition>
        {
            Perk("perk_loyal_farmhands", "Loyal Farmhands", "Automation Managers stay hired through every Prestige.",
                AscensionPerkType.KeepManagers, 2, 1, 1),
            Perk("perk_exotic_bloodlines", "Exotic Bloodlines", "Unlocks Exotic eggs: 1% chance, worth 50x.",
                AscensionPerkType.ExoticEggs, 3, 1, 1),
            Perk("perk_dreaming_coop", "Dreaming Coop", "+15% offline earnings and +4h offline cap per level.",
                AscensionPerkType.StatModifier, 2, 2, 4,
                StatModifier.Add(StatType.OfflineEfficiency, 0.15), StatModifier.Add(StatType.OfflineCapHours, 4)),
            Perk("perk_flock_harmony", "Flock Harmony", "Every breed with 25+ chickens gives +10% lay speed and egg value to ALL breeds.",
                AscensionPerkType.TraitSynergy, 4, 1, 1),
            Perk("perk_ancestral_deed", "Ancestral Deed", "Start every Ascension already owning Grain Valley.",
                AscensionPerkType.StartWithEstate, 5, 1, 1),
            Perk("perk_carton_legacy", "Carton Legacy", "Unlocked carton types stay unlocked through Prestige.",
                AscensionPerkType.KeepCartons, 2, 1, 1),
            Perk("perk_ancient_blessing", "Ancient Blessing", "x2 All Income per level.",
                AscensionPerkType.StatModifier, 3, 2.5, 10, StatModifier.Mul(StatType.GlobalIncome, 2)),
            Perk("perk_token_hoard", "Token Hoard", "+25% Prestige Tokens per level.",
                AscensionPerkType.StatModifier, 3, 2.2, 10, StatModifier.Mul(StatType.PrestigeTokenGain, 1.25)),
        };

        // ------------------------------------------------------------------ orders

        private static OrderTemplateDefinition Order(string id, string customer, OrderRequestKind kind, double qtySec, double minQty, double duration, double rewardSec, int gems, double gemChance, float weight, double minRunCash)
        {
            var o = Make<OrderTemplateDefinition>(id, customer, $"{customer} needs eggs!");
            o.customerName = customer; o.requestKind = kind; o.quantitySeconds = qtySec; o.minimumQuantity = minQty;
            o.durationSeconds = duration; o.cashRewardSeconds = rewardSec; o.gemReward = gems; o.gemChance = gemChance;
            o.weight = weight; o.minRunCash = minRunCash;
            return o;
        }

        private static List<OrderTemplateDefinition> CreateOrders() => new List<OrderTemplateDefinition>
        {
            Order("order_village_cafe", "Village Café", OrderRequestKind.AnyEggs, 40, 10, 150, 45, 1, 0.25, 3, 0),
            Order("order_miras_bakery", "Mira's Bakery", OrderRequestKind.BreedEggs, 60, 12, 200, 70, 2, 0.35, 3, 0),
            Order("order_pastry_chef", "Pastry Chef Anton", OrderRequestKind.GoldenEggs, 120, 3, 300, 120, 3, 0.6, 1.5f, 500),
            Order("order_wedding_caterer", "Wedding Caterer", OrderRequestKind.AnyEggs, 110, 50, 360, 150, 5, 0.5, 1, 5000),
        };

        // ------------------------------------------------------------------ shop

        private static ShopProductDefinition Product(string id, string name, string desc, string storeId, ShopProductKind kind, long gems, string price, string badge = null)
        {
            var p = Make<ShopProductDefinition>(id, name, desc);
            p.storeProductId = storeId; p.kind = kind; p.gems = gems; p.fallbackPriceLabel = price; p.badge = badge;
            return p;
        }

        private static List<ShopProductDefinition> CreateProducts()
        {
            var starter = Product("iap_starter_pack", "Starter Pack: No Ads + Auto-Collector",
                "Skip every rewarded ad and still get the reward, a permanent Collector Manager, and 300 Gems. One-time offer.",
                "com.goldencoop.starterpack", ShopProductKind.StarterPack, 300, "$4.99", "ONE-TIME");
            starter.grantsNoAds = true; starter.grantsAutoCollector = true;

            return new List<ShopProductDefinition>
            {
                starter,
                Product("iap_gems_handful", "Handful of Gems", "80 Gems.", "com.goldencoop.gems.handful", ShopProductKind.GemPack, 80, "$0.99"),
                Product("iap_gems_basket", "Basket of Gems", "500 Gems.", "com.goldencoop.gems.basket", ShopProductKind.GemPack, 500, "$4.99", "POPULAR"),
                Product("iap_gems_chest", "Farmer's Chest", "1,200 Gems.", "com.goldencoop.gems.chest", ShopProductKind.GemPack, 1200, "$9.99", "BEST VALUE"),
            };
        }

        private static List<GemOfferDefinition> CreateGemOffers()
        {
            GemOfferDefinition Offer(string id, string name, string desc, GemOfferKind kind, long cost, double amount)
            {
                var o = Make<GemOfferDefinition>(id, name, desc);
                o.kind = kind; o.gemCost = cost; o.amount = amount;
                return o;
            }
            return new List<GemOfferDefinition>
            {
                Offer("gem_time_warp_1h", "Time Warp (1h)", "Instantly earn 1 hour of current income.", GemOfferKind.TimeWarp, 30, 1),
                Offer("gem_time_warp_4h", "Time Warp (4h)", "Instantly earn 4 hours of current income.", GemOfferKind.TimeWarp, 100, 4),
                Offer("gem_golden_hatch", "Golden Hatch", "+25% more chickens (min 5) of your best breed.", GemOfferKind.GoldenHatch, 25, 0.25),
                Offer("gem_grain_delivery", "Grain Delivery", "Fill the silo to the top.", GemOfferKind.GrainDelivery, 5, 1),
                Offer("gem_boost_30m", "2x Boost (30m)", "30 minutes of 2x production, no ad needed.", GemOfferKind.ProductionBoost, 20, 30),
            };
        }
    }
}
