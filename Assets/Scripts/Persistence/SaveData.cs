using System;
using System.Collections.Generic;

namespace GoldenCoop.Persistence
{
    // ---------------------------------------------------------------------------------------------
    // Save DTOs. Flat, JsonUtility-friendly (public fields, lists instead of dictionaries).
    // Every BigDouble is stored as a lossless round-trip string ("1.2345678901234567e42"), so values
    // survive any number of save/load cycles bit-for-bit and are immune to JSON double quirks.
    // Bump SaveData.CurrentVersion and extend SaveMigrations when the format changes.
    // ---------------------------------------------------------------------------------------------

    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public long savedAtUnixMs;
        public string gameVersion;

        public WalletData wallet = new WalletData();
        public RunData run = new RunData();
        public PrestigeData prestige = new PrestigeData();
        public AscensionData ascension = new AscensionData();
        public BoostData boosts = new BoostData();
        public MonetizationData monetization = new MonetizationData();
        public StatisticsData stats = new StatisticsData();
        public SettingsData settings = new SettingsData();
    }

    [Serializable]
    public sealed class WalletData
    {
        public string cash = "0";
        public long gems;
        public string grain = "0";
        public string prestigeTokens = "0";
        public string ascensionShards = "0";
    }

    [Serializable]
    public sealed class IdLevel
    {
        public string id;
        public int level;
        public IdLevel() { }
        public IdLevel(string id, int level) { this.id = id; this.level = level; }
    }

    [Serializable]
    public sealed class BreedData
    {
        public string id;
        public bool unlocked;
        public long owned;
        public string eggsLaid = "0";
    }

    [Serializable]
    public sealed class BufferData
    {
        public string count = "0";
        public string value = "0";
    }

    [Serializable]
    public sealed class OrderData
    {
        public string orderId;
        public string templateId;
        public string breedId;
        public string quantity = "0";
        public string progress = "0";
        public string cashReward = "0";
        public long gemReward;
        public double expiresAtRunTime;
    }

    [Serializable]
    public sealed class RunData
    {
        public List<BreedData> breeds = new List<BreedData>();
        public List<IdLevel> upgrades = new List<IdLevel>();
        public int[] stageLevels = new int[3];
        public bool[] managers = new bool[3];
        public List<string> unlockedCartons = new List<string>();
        public BufferData nests = new BufferData();
        public BufferData tray = new BufferData();
        public BufferData cartons = new BufferData();
        public string cashEarned = "0";
        public double runSeconds;
        public string goldenEggsLaid = "0";
        public string totalEggsLaid = "0";
        public List<OrderData> orders = new List<OrderData>();
        public double nextOrderAtRunTime;
        public int orderSerial;
    }

    [Serializable]
    public sealed class PrestigeData
    {
        public int prestigeCount;
        public int totalPrestigeCount;
        public string lifetimeTokens = "0";
        public string bestRunCash = "0";
        public List<IdLevel> upgrades = new List<IdLevel>();
        public List<string> ownedEstates = new List<string>();
    }

    [Serializable]
    public sealed class AscensionData
    {
        public int ascensionCount;
        public string lifetimeShards = "0";
        public List<IdLevel> perks = new List<IdLevel>();
    }

    [Serializable]
    public sealed class BoostData
    {
        public double productionBoostSeconds;
        public long utilityAdReadyAtUnix;
    }

    [Serializable]
    public sealed class TransactionData
    {
        public long unixTime;
        public string productId;
        public string transactionId;
        public string status;
        public string note;
    }

    [Serializable]
    public sealed class MonetizationData
    {
        public bool noAds;
        public bool autoCollectorOwned;
        public List<string> ownedNonConsumables = new List<string>();
        public List<string> fulfilledTransactions = new List<string>();
        public List<TransactionData> transactionLog = new List<TransactionData>();
        public int rewardedAdsWatched;
    }

    [Serializable]
    public sealed class StatisticsData
    {
        public string lifetimeCash = "0";
        public double totalPlaySeconds;
        public long totalTaps;
        public long ordersCompleted;
        public long createdUnixMs;
        public List<string> claimedMilestones = new List<string>();
    }

    [Serializable]
    public sealed class SettingsData
    {
        public int notation;
        public bool soundOn = true;
        public bool musicOn = true;
        public bool tutorialSeen;
    }
}
