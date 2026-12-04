using GoldenCoop.Core;
using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>
    /// Global tuning knobs. Default values are calibrated (see Docs/BALANCE.md) for a first
    /// Prestige after ~20-30 minutes of typical active/idle play.
    /// </summary>
    [CreateAssetMenu(menuName = "Golden Coop/Balance Config", fileName = "BalanceConfig")]
    public class BalanceConfig : ScriptableObject
    {
        [Header("Run Start")]
        public BigDouble startingCash = 20;
        public long startingGems = 25;
        [Tooltip("Free chickens of the first breed at the start of each run.")]
        public int startingChickens = 1;

        [Header("Eggs")]
        [Tooltip("Value multiplier of a Golden (rare) egg.")]
        public double goldenEggValueMultiplier = 10;
        [Tooltip("Exotic egg chance once the Exotic Bloodlines perk is owned.")]
        public double exoticEggChance = 0.01;
        public double exoticEggValueMultiplier = 50;
        [Tooltip("Base number of eggs the nests can hold.")]
        public double baseNestCapacity = 60;
        [Tooltip("Nest capacity also grows by this many seconds of laying.")]
        public double nestCapacitySecondsOfLaying = 30;
        [Tooltip("Eggs laid per coop tap = max(1, eggs/s * this) * Tap Power.")]
        public double coopTapLaySeconds = 0.75;

        [Header("Grain")]
        public double baseGrainCapacity = 100;
        public double baseGrainRegenPerSecond = 0.35;
        [Tooltip("Lay-speed multiplier while grain is available.")]
        public double wellFedLayMultiplier = 1.5;
        [Tooltip("Cost to fill the silo = income/s * this many seconds (min 10).")]
        public double grainPurchaseIncomeSeconds = 20;

        [Header("Prestige")]
        [Tooltip("Run cash earned needed to Prestige.")]
        public BigDouble prestigeThreshold = 3e6;
        [Tooltip("Tokens = floor(tokenScale * (runCash / threshold) ^ tokenExponent * gain).")]
        public double prestigeTokenScale = 10;
        public double prestigeTokenExponent = 0.5;
        [Tooltip("+X income per Prestige Token earned during this Ascension.")]
        public double incomeBonusPerLifetimeToken = 0.02;
        public long gemsPerPrestige = 5;

        [Header("Ascension")]
        [Tooltip("Tokens earned in this Ascension required to Ascend.")]
        public BigDouble ascensionTokenThreshold = 1500;
        public int ascensionRequiredPrestiges = 6;
        public double shardScale = 3;
        public double shardExponent = 0.5;
        [Tooltip("+X income per lifetime Ascension Shard (never reset).")]
        public double incomeBonusPerLifetimeShard = 0.10;
        public long gemsPerAscension = 50;

        [Header("Offline")]
        public double baseOfflineCapHours = 8;
        public double maxOfflineCapHours = 24;
        public double baseOfflineEfficiency = 0.5;
        public double maxOfflineEfficiency = 1.0;
        [Tooltip("Absences shorter than this are simulated silently without a popup.")]
        public double minOfflineSecondsForPopup = 60;

        [Header("Boosts & Ads")]
        public double boostMultiplier = 2;
        public double boostMinutesPerAd = 30;
        public double boostCapMinutes = 240;
        [Tooltip("Cooldown between Grain/Order-Rush rewarded ads.")]
        public double utilityAdCooldownSeconds = 120;

        [Header("Orders")]
        public int maxActiveOrders = 3;
        public double firstOrderDelaySeconds = 45;
        public double orderSpawnMinSeconds = 70;
        public double orderSpawnMaxSeconds = 130;

        [Header("Simulation")]
        [Tooltip("Simulation ticks per second.")]
        public int ticksPerSecond = 10;
        public double autosaveIntervalSeconds = 30;
    }
}
