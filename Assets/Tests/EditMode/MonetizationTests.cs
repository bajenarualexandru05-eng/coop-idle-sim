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
    }
}
