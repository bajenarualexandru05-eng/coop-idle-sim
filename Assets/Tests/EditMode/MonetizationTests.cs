using System.Linq;
using GoldenCoop.Core;
using GoldenCoop.Data;
using GoldenCoop.Monetization;
using NUnit.Framework;

namespace GoldenCoop.Tests
{
    public class MonetizationTests
    {
        private GameSession session;
        private MockMonetizationService mock;
        private MonetizationManager manager;
        private int saves;

        [SetUp]
        public void SetUp()
        {
            session = TestUtil.NewSession(out _);
            var db = session.Database;
            mock = new MockMonetizationService(new MockMonetizationSettings(),
                id => db.shopProducts.First(p => p.storeProductId == id).IsConsumable);
            saves = 0;
            manager = new MonetizationManager(session, mock, a => a(), () => saves++);
            manager.Initialize();
            TestUtil.Pump(manager, 3f);
        }

        [Test]
        public void Completed_Ad_Grants_Boost()
        {
            Assert.That(manager.IsAdAvailable(AdPlacement.ProductionBoost), Is.True);
            manager.WatchAdForProductionBoost();
            Assert.That(manager.BusyState, Is.EqualTo(MonetizationBusyState.ShowingAd));
            TestUtil.Pump(manager, 3f);
            Assert.That(manager.BusyState, Is.EqualTo(MonetizationBusyState.Idle));
            Assert.That(session.Boosts.IsBoostActive, Is.True);
        }

        [Test]
        public void Skipped_Or_Failed_Ad_Grants_Nothing()
        {
            mock.Settings.adOutcome = MockAdOutcome.Skip;
            manager.WatchAdForProductionBoost();
            TestUtil.Pump(manager, 3f);
            Assert.That(session.Boosts.IsBoostActive, Is.False);

            mock.Settings.adOutcome = MockAdOutcome.Fail;
            manager.WatchAdForProductionBoost();
            TestUtil.Pump(manager, 3f);
            Assert.That(session.Boosts.IsBoostActive, Is.False);
        }

        [Test]
        public void No_Ads_Owners_Get_Rewards_Instantly()
        {
            mock.Settings.adOutcome = MockAdOutcome.NoFill;
            session.State.Monetization.NoAds = true;
            manager.WatchAdForProductionBoost();
            Assert.That(session.Boosts.IsBoostActive, Is.True);
        }

        [Test]
        public void Gem_Pack_Purchase_Grants_Once_And_Saves()
        {
            var pack = session.Database.shopProducts.First(p => p.kind == ShopProductKind.GemPack);
            long gems = session.State.Wallet.Gems;
            manager.Purchase(pack);
            Assert.That(manager.BusyState, Is.EqualTo(MonetizationBusyState.Purchasing));
            TestUtil.Pump(manager, 3f);
            Assert.That(session.State.Wallet.Gems, Is.EqualTo(gems + pack.gems));
            Assert.That(saves, Is.EqualTo(1));
            Assert.That(session.State.Monetization.TransactionLog.Last().Status, Is.EqualTo("Purchased"));
        }

        [Test]
        public void Cancelled_Purchase_Grants_Nothing_But_Is_Logged()
        {
            mock.Settings.purchaseOutcome = MockPurchaseOutcome.Cancel;
            long gems = session.State.Wallet.Gems;
            manager.Purchase(session.Database.shopProducts.First(p => p.kind == ShopProductKind.GemPack));
            TestUtil.Pump(manager, 3f);
            Assert.That(session.State.Wallet.Gems, Is.EqualTo(gems));
            Assert.That(session.State.Monetization.TransactionLog.Last().Status, Is.EqualTo("Cancelled"));
        }

        [Test]
        public void Starter_Pack_Grants_Entitlements_And_Restores_On_Fresh_Install()
        {
            var starter = session.Database.shopProducts.First(p => p.kind == ShopProductKind.StarterPack);
            manager.Purchase(starter);
            TestUtil.Pump(manager, 3f);
            Assert.That(session.State.Monetization.NoAds, Is.True);
            Assert.That(session.State.Monetization.AutoCollectorOwned, Is.True);
            Assert.That(session.Production.HasManager(PipelineStage.Collect), Is.True);

            // Fresh install: new state, same store account.
            session.ReplaceState(GameSession.CreateNew(session.Database, new ManualClock(), 1).State);
            Assert.That(session.State.Monetization.NoAds, Is.False);
            manager.RestorePurchases();
            TestUtil.Pump(manager, 3f);
            Assert.That(session.State.Monetization.NoAds, Is.True);
            Assert.That(session.State.Monetization.AutoCollectorOwned, Is.True);
        }

        [Test]
        public void Pending_Purchase_Is_Granted_When_Resolved()
        {
            mock.Settings.purchaseOutcome = MockPurchaseOutcome.Pending;
            var pack = session.Database.shopProducts.First(p => p.kind == ShopProductKind.GemPack);
            long gems = session.State.Wallet.Gems;
            manager.Purchase(pack);
            TestUtil.Pump(manager, 2f);
            Assert.That(session.State.Wallet.Gems, Is.EqualTo(gems));
            TestUtil.Pump(manager, 6f);
            Assert.That(session.State.Wallet.Gems, Is.EqualTo(gems + pack.gems));
        }
            // ------------------------------------------------------------------ real-store contract

        [Test]
        public void Purchase_Is_Confirmed_With_The_Store_Only_After_It_Is_Granted_And_Saved()
        {
            var def = session.Database.shopProducts.First(p => p.IsConsumable);
            long gems = session.State.Wallet.Gems;
            int savesAtFinish = -1;
            var store = new FakeStore { OnFinish = _ => savesAtFinish = saves };
            var m = new MonetizationManager(session, new UnityMonetizationService(new NoRewardedAdProvider(), store, id => true), a => a(), () => saves++);
            m.Initialize();

            m.Purchase(def);
            store.CompletePurchase(def.storeProductId, "TX-1");

            Assert.That(session.State.Wallet.Gems, Is.EqualTo(gems + def.gems));
            Assert.That(store.Finished, Is.EqualTo(new[] { "TX-1" }));
            Assert.That(savesAtFinish, Is.EqualTo(1), "the grant must be saved before the store is told to confirm");
        }

        [Test]
        public void Redelivered_Purchase_Is_Confirmed_Again_But_Granted_Once()
        {
            var def = session.Database.shopProducts.First(p => p.IsConsumable);
            long gems = session.State.Wallet.Gems;
            var store = new FakeStore();
            var m = new MonetizationManager(session, new UnityMonetizationService(new NoRewardedAdProvider(), store, id => true), a => a(), () => saves++);
            m.Initialize();

            // E.g. the app was killed after granting but before the store recorded the confirmation.
            store.Redeliver(def.storeProductId, "TX-7");
            store.Redeliver(def.storeProductId, "TX-7");

            Assert.That(session.State.Wallet.Gems, Is.EqualTo(gems + def.gems));
            Assert.That(store.Finished, Is.EqualTo(new[] { "TX-7", "TX-7" }));
        }

        [Test]
        public void Owned_Products_Reported_By_The_Store_Restore_Entitlements_But_Never_Gems()
        {
            var starter = session.Database.shopProducts.First(p => !p.IsConsumable);
            long gems = session.State.Wallet.Gems;
            mock.DebugGrantOwnership(starter.storeProductId);
            mock.DebugReportOwnedProducts();
            mock.DebugReportOwnedProducts();

            Assert.That(manager.IsOwned(starter), Is.True);
            Assert.That(session.State.Monetization.NoAds, Is.EqualTo(starter.grantsNoAds));
            Assert.That(session.State.Wallet.Gems, Is.EqualTo(gems));
            Assert.That(saves, Is.EqualTo(1));
        }

        [Test]
        public void Without_Sdks_Ads_Are_Never_Ready_And_Purchases_Fail_Politely()
        {
            var def = session.Database.shopProducts.First();
            long gems = session.State.Wallet.Gems;
            var m = new MonetizationManager(session, new UnityMonetizationService(new NoRewardedAdProvider(), new NoStoreProvider(), id => true), a => a(), () => saves++);
            m.Initialize();
            PurchaseResult result = null;

            m.Purchase(def, r => result = r);

            Assert.That(m.IsAdAvailable(AdPlacement.ProductionBoost), Is.False);
            Assert.That(result.Status, Is.EqualTo(PurchaseStatus.Failed));
            Assert.That(session.State.Wallet.Gems, Is.EqualTo(gems));
            Assert.That(m.PriceLabel(def), Is.EqualTo(def.fallbackPriceLabel));
            Assert.That(m.IsBusy, Is.False);
        }

        /// <summary>A store that completes purchases when the test says so, and records confirmations.</summary>
        private sealed class FakeStore : IStoreProvider
        {
            private System.Action<PurchaseResult> pending;
            public System.Action<string> OnFinish;
            public System.Collections.Generic.List<string> Finished { get; } = new System.Collections.Generic.List<string>();
            public string Name => "Fake";
            public event System.Action<PurchaseResult> OnDeferredPurchaseResolved;
            public event System.Action<string[]> OnOwnedProductsFetched { add { } remove { } }
            public void Initialize(string[] ids, System.Func<string, bool> isConsumable, System.Action<bool> onComplete) => onComplete(true);
            public StoreProductInfo GetProductInfo(string id) => new StoreProductInfo { StoreProductId = id, LocalizedPrice = "1,99 €", Available = true };
            public void Purchase(string id, System.Action<PurchaseResult> onComplete) => pending = onComplete;
            public void RestorePurchases(System.Action<RestoreResult> onComplete) => onComplete(new RestoreResult { Success = true });
            public void FinishTransaction(PurchaseResult result) { Finished.Add(result.TransactionId); OnFinish?.Invoke(result.TransactionId); }
            public void Update(float deltaTime) { }

            public void CompletePurchase(string id, string tx)
            {
                var cb = pending; pending = null;
                cb(new PurchaseResult { Status = PurchaseStatus.Succeeded, StoreProductId = id, TransactionId = tx });
            }

            public void Redeliver(string id, string tx)
                => OnDeferredPurchaseResolved?.Invoke(new PurchaseResult { Status = PurchaseStatus.Succeeded, StoreProductId = id, TransactionId = tx });
        }
    }
}
