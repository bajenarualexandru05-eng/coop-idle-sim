using System.Collections.Generic;
using System.Linq;
using GoldenCoop.Core;

namespace GoldenCoop.Persistence
{
    /// <summary>Converts between the runtime GameState and the on-disk SaveData DTO.</summary>
    public static class SaveMapper
    {
        private static string B(BigDouble v) => v.ToRoundTripString();
        private static BigDouble B(string s) => BigDouble.TryParse(s, out var v) && !v.IsNaN ? v : BigDouble.Zero;

        private static List<IdLevel> Levels(Dictionary<string, int> d) => d.Select(kv => new IdLevel(kv.Key, kv.Value)).ToList();

        private static Dictionary<string, int> Levels(List<IdLevel> list)
        {
            var d = new Dictionary<string, int>();
            if (list == null) return d;
            foreach (var e in list)
                if (!string.IsNullOrEmpty(e.id) && e.level > 0) d[e.id] = e.level;
            return d;
        }

        private static BufferData Buffer(EggBuffer b) => new BufferData { count = B(b.Count), value = B(b.Value) };
        private static EggBuffer Buffer(BufferData b) => b == null ? default : new EggBuffer { Count = B(b.count), Value = B(b.value) };

        // ------------------------------------------------------------------ state -> save

        public static SaveData ToSave(GameState s, long nowUnixMs, string gameVersion)
        {
            var d = new SaveData { savedAtUnixMs = nowUnixMs, gameVersion = gameVersion };

            d.wallet = new WalletData
            {
                cash = B(s.Wallet.Cash), gems = s.Wallet.Gems, grain = B(s.Wallet.Grain),
                prestigeTokens = B(s.Wallet.PrestigeTokens), ascensionShards = B(s.Wallet.AscensionShards),
            };

            var r = s.Run;
            d.run = new RunData
            {
                breeds = r.Breeds.Select(kv => new BreedData { id = kv.Key, unlocked = kv.Value.Unlocked, owned = kv.Value.Owned, eggsLaid = B(kv.Value.EggsLaidThisRun) }).ToList(),
                upgrades = Levels(r.UpgradeLevels),
                stageLevels = (int[])r.StageLevels.Clone(),
                managers = (bool[])r.Managers.Clone(),
                unlockedCartons = r.UnlockedCartons.ToList(),
                nests = Buffer(r.Nests), tray = Buffer(r.Tray), cartons = Buffer(r.Cartons),
                cashEarned = B(r.CashEarned), runSeconds = r.RunSeconds,
                goldenEggsLaid = B(r.GoldenEggsLaid), totalEggsLaid = B(r.TotalEggsLaid),
                orders = r.Orders.Select(o => new OrderData
                {
                    orderId = o.OrderId, templateId = o.TemplateId, breedId = o.BreedId,
                    quantity = B(o.Quantity), progress = B(o.Progress), cashReward = B(o.CashReward),
                    gemReward = o.GemReward, expiresAtRunTime = o.ExpiresAtRunTime,
                }).ToList(),
                nextOrderAtRunTime = r.NextOrderAtRunTime, orderSerial = r.OrderSerial,
            };

            d.prestige = new PrestigeData
            {
                prestigeCount = s.Prestige.PrestigeCount, totalPrestigeCount = s.Prestige.TotalPrestigeCount,
                lifetimeTokens = B(s.Prestige.LifetimeTokens), bestRunCash = B(s.Prestige.BestRunCash),
                upgrades = Levels(s.Prestige.UpgradeLevels), ownedEstates = s.Prestige.OwnedEstates.ToList(),
            };

            d.ascension = new AscensionData
            {
                ascensionCount = s.Ascension.AscensionCount, lifetimeShards = B(s.Ascension.LifetimeShards),
                perks = Levels(s.Ascension.PerkLevels),
            };

            d.boosts = new BoostData { productionBoostSeconds = s.Boosts.ProductionBoostSeconds, utilityAdReadyAtUnix = s.Boosts.UtilityAdReadyAtUnix };

            var m = s.Monetization;
            d.monetization = new MonetizationData
            {
                noAds = m.NoAds, autoCollectorOwned = m.AutoCollectorOwned,
                ownedNonConsumables = m.OwnedNonConsumables.ToList(),
                fulfilledTransactions = m.FulfilledTransactions.ToList(),
                transactionLog = m.TransactionLog.Select(t => new TransactionData { unixTime = t.UnixTime, productId = t.ProductId, transactionId = t.TransactionId, status = t.Status, note = t.Note }).ToList(),
                rewardedAdsWatched = m.RewardedAdsWatched,
            };

            d.stats = new StatisticsData
            {
                lifetimeCash = B(s.Stats.LifetimeCash), totalPlaySeconds = s.Stats.TotalPlaySeconds, totalTaps = s.Stats.TotalTaps,
                ordersCompleted = s.Stats.OrdersCompleted, createdUnixMs = s.Stats.CreatedUnixMs,
                claimedMilestones = s.Stats.ClaimedMilestones.ToList(),
            };

            d.settings = new SettingsData { notation = s.Settings.Notation, soundOn = s.Settings.SoundOn, musicOn = s.Settings.MusicOn, tutorialSeen = s.Settings.TutorialSeen };
            return d;
        }

        // ------------------------------------------------------------------ save -> state

        public static GameState FromSave(SaveData d)
        {
            var s = new GameState();
            if (d == null) return s;

            if (d.wallet != null)
            {
                s.Wallet.Cash = B(d.wallet.cash);
                s.Wallet.Gems = d.wallet.gems;
                s.Wallet.Grain = B(d.wallet.grain);
                s.Wallet.PrestigeTokens = B(d.wallet.prestigeTokens);
                s.Wallet.AscensionShards = B(d.wallet.ascensionShards);
            }

            if (d.run != null)
            {
                var r = s.Run;
                if (d.run.breeds != null)
                    foreach (var b in d.run.breeds)
                        if (!string.IsNullOrEmpty(b.id))
                            r.Breeds[b.id] = new BreedState { Unlocked = b.unlocked, Owned = b.owned < 0 ? 0 : b.owned, EggsLaidThisRun = B(b.eggsLaid) };
                r.UpgradeLevels = Levels(d.run.upgrades);
                if (d.run.stageLevels != null) for (int i = 0; i < 3 && i < d.run.stageLevels.Length; i++) r.StageLevels[i] = d.run.stageLevels[i];
                if (d.run.managers != null) for (int i = 0; i < 3 && i < d.run.managers.Length; i++) r.Managers[i] = d.run.managers[i];
                if (d.run.unlockedCartons != null) foreach (var c in d.run.unlockedCartons) r.UnlockedCartons.Add(c);
                r.Nests = Buffer(d.run.nests); r.Tray = Buffer(d.run.tray); r.Cartons = Buffer(d.run.cartons);
                r.CashEarned = B(d.run.cashEarned); r.RunSeconds = d.run.runSeconds;
                r.GoldenEggsLaid = B(d.run.goldenEggsLaid); r.TotalEggsLaid = B(d.run.totalEggsLaid);
                if (d.run.orders != null)
                    foreach (var o in d.run.orders)
                        r.Orders.Add(new OrderState
                        {
                            OrderId = o.orderId, TemplateId = o.templateId, BreedId = o.breedId,
                            Quantity = B(o.quantity), Progress = B(o.progress), CashReward = B(o.cashReward),
                            GemReward = o.gemReward, ExpiresAtRunTime = o.expiresAtRunTime,
                        });
                r.NextOrderAtRunTime = d.run.nextOrderAtRunTime; r.OrderSerial = d.run.orderSerial;
            }

            if (d.prestige != null)
            {
                s.Prestige.PrestigeCount = d.prestige.prestigeCount;
                s.Prestige.TotalPrestigeCount = d.prestige.totalPrestigeCount;
                s.Prestige.LifetimeTokens = B(d.prestige.lifetimeTokens);
                s.Prestige.BestRunCash = B(d.prestige.bestRunCash);
                s.Prestige.UpgradeLevels = Levels(d.prestige.upgrades);
                if (d.prestige.ownedEstates != null) foreach (var e in d.prestige.ownedEstates) s.Prestige.OwnedEstates.Add(e);
            }

            if (d.ascension != null)
            {
                s.Ascension.AscensionCount = d.ascension.ascensionCount;
                s.Ascension.LifetimeShards = B(d.ascension.lifetimeShards);
                s.Ascension.PerkLevels = Levels(d.ascension.perks);
            }

            if (d.boosts != null)
            {
                s.Boosts.ProductionBoostSeconds = d.boosts.productionBoostSeconds;
                s.Boosts.UtilityAdReadyAtUnix = d.boosts.utilityAdReadyAtUnix;
            }

            if (d.monetization != null)
            {
                var m = s.Monetization;
                m.NoAds = d.monetization.noAds;
                m.AutoCollectorOwned = d.monetization.autoCollectorOwned;
                if (d.monetization.ownedNonConsumables != null) foreach (var p in d.monetization.ownedNonConsumables) m.OwnedNonConsumables.Add(p);
                if (d.monetization.fulfilledTransactions != null) foreach (var t in d.monetization.fulfilledTransactions) m.FulfilledTransactions.Add(t);
                if (d.monetization.transactionLog != null)
                    foreach (var t in d.monetization.transactionLog)
                        m.TransactionLog.Add(new TransactionRecord { UnixTime = t.unixTime, ProductId = t.productId, TransactionId = t.transactionId, Status = t.status, Note = t.note });
                m.RewardedAdsWatched = d.monetization.rewardedAdsWatched;
            }

            if (d.stats != null)
            {
                s.Stats.LifetimeCash = B(d.stats.lifetimeCash);
                s.Stats.TotalPlaySeconds = d.stats.totalPlaySeconds;
                s.Stats.TotalTaps = d.stats.totalTaps;
                s.Stats.OrdersCompleted = d.stats.ordersCompleted;
                s.Stats.CreatedUnixMs = d.stats.createdUnixMs;
                if (d.stats.claimedMilestones != null) foreach (var c in d.stats.claimedMilestones) s.Stats.ClaimedMilestones.Add(c);
            }
            s.Stats.LastSaveUnixMs = d.savedAtUnixMs;

            if (d.settings != null)
            {
                s.Settings.Notation = d.settings.notation;
                s.Settings.SoundOn = d.settings.soundOn;
                s.Settings.MusicOn = d.settings.musicOn;
                s.Settings.TutorialSeen = d.settings.tutorialSeen;
            }
            return s;
        }
    }
}
