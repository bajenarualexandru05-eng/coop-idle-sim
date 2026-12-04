using System.Collections.Generic;

namespace GoldenCoop.Core
{
    /// <summary>
    /// The complete mutable game state. Plain C# (no UnityEngine types) so it can be simulated,
    /// tested and saved headlessly. Persistence maps it to/from SaveData (see Persistence/).
    /// </summary>
    public sealed class GameState
    {
        public WalletState Wallet = new WalletState();
        public RunState Run = new RunState();
        public PrestigeState Prestige = new PrestigeState();
        public AscensionState Ascension = new AscensionState();
        public BoostState Boosts = new BoostState();
        public MonetizationState Monetization = new MonetizationState();
        public StatisticsState Stats = new StatisticsState();
        public SettingsState Settings = new SettingsState();
    }

    public sealed class WalletState
    {
        public BigDouble Cash;
        public long Gems;
        public BigDouble Grain;
        public BigDouble PrestigeTokens;
        public BigDouble AscensionShards;
    }

    /// <summary>A pipeline buffer: how many eggs (or cartons) it holds and their combined base value.</summary>
    public struct EggBuffer
    {
        public BigDouble Count;
        public BigDouble Value;

        public BigDouble AverageValue => Count.IsPositive ? Value / Count : BigDouble.Zero;

        public void Add(BigDouble count, BigDouble value)
        {
            Count += count;
            Value += value;
        }

        /// <summary>Removes up to <paramref name="amount"/> items, returning (removed, removedValue).</summary>
        public (BigDouble count, BigDouble value) Take(BigDouble amount)
        {
            if (!Count.IsPositive || !amount.IsPositive) return (BigDouble.Zero, BigDouble.Zero);
            if (amount >= Count)
            {
                var all = (Count, Value);
                Count = BigDouble.Zero;
                Value = BigDouble.Zero;
                return all;
            }
            var share = Value * (amount / Count);
            Count -= amount;
            Value -= share;
            if (Value.IsNegative) Value = BigDouble.Zero;
            return (amount, share);
        }

        public void Clear()
        {
            Count = BigDouble.Zero;
            Value = BigDouble.Zero;
        }
    }

    public sealed class BreedState
    {
        public bool Unlocked;
        public long Owned;
        /// <summary>Fractional eggs laid toward orders requesting this breed.</summary>
        public BigDouble EggsLaidThisRun;
    }

    public sealed class OrderState
    {
        public string OrderId;          // unique instance id
        public string TemplateId;
        public string BreedId;          // for BreedEggs orders
        public BigDouble Quantity;
        public BigDouble Progress;
        public BigDouble CashReward;
        public long GemReward;
        public double ExpiresAtRunTime; // in run seconds
        public bool IsReady => Progress >= Quantity;
    }

    public sealed class RunState
    {
        public Dictionary<string, BreedState> Breeds = new Dictionary<string, BreedState>();
        public Dictionary<string, int> UpgradeLevels = new Dictionary<string, int>();
        public int[] StageLevels = new int[3];
        public bool[] Managers = new bool[3];
        public HashSet<string> UnlockedCartons = new HashSet<string>();

        public EggBuffer Nests;
        public EggBuffer Tray;
        public EggBuffer Cartons;

        public BigDouble CashEarned;      // cash earned during this run (drives Prestige)
        public double RunSeconds;
        public BigDouble GoldenEggsLaid;
        public BigDouble TotalEggsLaid;

        public List<OrderState> Orders = new List<OrderState>();
        public double NextOrderAtRunTime;
        public int OrderSerial;

        public BreedState GetBreed(string id)
        {
            if (!Breeds.TryGetValue(id, out var state))
            {
                state = new BreedState();
                Breeds[id] = state;
            }
            return state;
        }

        public int GetUpgradeLevel(string id) => UpgradeLevels.TryGetValue(id, out int lvl) ? lvl : 0;
    }

    public sealed class PrestigeState
    {
        public int PrestigeCount;                 // during this Ascension
        public int TotalPrestigeCount;            // all time
        public BigDouble LifetimeTokens;          // earned during this Ascension (drives Ascension + income bonus)
        public BigDouble BestRunCash;
        public Dictionary<string, int> UpgradeLevels = new Dictionary<string, int>();
        public HashSet<string> OwnedEstates = new HashSet<string>();

        public int GetUpgradeLevel(string id) => UpgradeLevels.TryGetValue(id, out int lvl) ? lvl : 0;
    }

    public sealed class AscensionState
    {
        public int AscensionCount;
        public BigDouble LifetimeShards;
        public Dictionary<string, int> PerkLevels = new Dictionary<string, int>();

        public int GetPerkLevel(string id) => PerkLevels.TryGetValue(id, out int lvl) ? lvl : 0;
    }

    public sealed class BoostState
    {
        /// <summary>Remaining seconds of the 2x production boost (counts down with game time, not wall time).</summary>
        public double ProductionBoostSeconds;
        /// <summary>Unix seconds (UTC) after which utility ads (grain/order rush) are available again.</summary>
        public long UtilityAdReadyAtUnix;
    }

    public sealed class TransactionRecord
    {
        public long UnixTime;
        public string ProductId;
        public string TransactionId;
        public string Status;   // "Purchased", "Restored", "Failed", "Cancelled"
        public string Note;
    }

    public sealed class MonetizationState
    {
        public bool NoAds;
        public bool AutoCollectorOwned;
        public HashSet<string> OwnedNonConsumables = new HashSet<string>();
        /// <summary>Transaction ids already granted (prevents double fulfillment on restore/replay).</summary>
        public HashSet<string> FulfilledTransactions = new HashSet<string>();
        public List<TransactionRecord> TransactionLog = new List<TransactionRecord>();
        public int RewardedAdsWatched;
    }

    public sealed class StatisticsState
    {
        public BigDouble LifetimeCash;
        public double TotalPlaySeconds;
        public long TotalTaps;
        public long OrdersCompleted;
        public long CreatedUnixMs;
        public long LastSaveUnixMs;
        public HashSet<string> ClaimedMilestones = new HashSet<string>();
    }

    public sealed class SettingsState
    {
        public int Notation;           // NumberNotation as int
        public bool SoundOn = true;
        public bool MusicOn = true;
        public bool TutorialSeen;
    }
}
