using System.Linq;
using GoldenCoop.Core;
using GoldenCoop.Data;
using GoldenCoop.Economy;
using NUnit.Framework;

namespace GoldenCoop.Tests
{
    public class EconomyTests
    {
        [Test]
        public void New_Game_Starts_With_A_Chicken_Cash_And_Full_Grain()
        {
            var s = TestUtil.NewSession(out _);
            Assert.That(s.State.Run.GetBreed(s.Database.breeds[0].id).Owned, Is.EqualTo(1));
            Assert.That(s.State.Wallet.Cash, Is.EqualTo(s.Database.balance.startingCash));
            Assert.That(s.State.Wallet.Grain, Is.EqualTo(s.Snapshot.GrainCapacity));
            Assert.That(s.State.Wallet.Gems, Is.EqualTo(s.Database.balance.startingGems));
        }

        [Test]
        public void Ticking_Moves_Eggs_Through_The_Pipeline_Into_Cash()
        {
            var s = TestUtil.NewSession(out _);
            var start = s.State.Wallet.Cash;
            s.Advance(60);
            Assert.That(s.State.Wallet.Cash > start, Is.True);
            Assert.That(s.State.Run.CashEarned.IsPositive, Is.True);
            Assert.That(s.State.Run.TotalEggsLaid.IsPositive, Is.True);
        }

        [Test]
        public void Running_Out_Of_Grain_Slows_But_Never_Stops_Laying()
        {
            var s = TestUtil.NewSession(out _);
            s.State.Wallet.Grain = BigDouble.Zero;
            var fed = s.Production.Compute(true, false);
            var hungry = s.Production.Compute(false, false);
            Assert.That(hungry.LayRate.IsPositive, Is.True);
            Assert.That(hungry.LayRate < fed.LayRate, Is.True);
        }

        [Test]
        public void Buying_Chickens_Spends_The_Quoted_Cost()
        {
            var s = TestUtil.NewSession(out _);
            var breed = s.Database.breeds[0];
            s.State.Wallet.Cash = 1000;
            var quote = s.Purchases.QuoteChickens(breed, BuyAmount.Ten);
            Assert.That(s.Purchases.TryBuyChickens(breed, BuyAmount.Ten), Is.True);
            Assert.That(s.State.Run.GetBreed(breed.id).Owned, Is.EqualTo(11));
            Assert.That(s.State.Wallet.Cash.ApproximatelyEquals(1000 - quote.Cost), Is.True);
        }

        [Test]
        public void Max_Buy_Never_Overspends()
        {
            var s = TestUtil.NewSession(out _);
            var breed = s.Database.breeds[0];
            s.State.Wallet.Cash = 12345;
            Assert.That(s.Purchases.TryBuyChickens(breed, BuyAmount.Max), Is.True);
            Assert.That(s.State.Wallet.Cash.IsNegative, Is.False);
            Assert.That(s.Purchases.QuoteChickens(breed, BuyAmount.One).Cost > s.State.Wallet.Cash, Is.True);
        }

        [Test]
        public void Managers_Raise_Stage_Throughput()
        {
            var s = TestUtil.NewSession(out _);
            var before = s.Production.Compute().CollectRate;
            s.State.Wallet.Cash = 1e9;
            Assert.That(s.Purchases.TryHireManager(PipelineStage.Collect), Is.True);
            Assert.That(s.Production.Compute().CollectRate > before, Is.True);
        }

        [Test]
        public void Milestone_Gems_Are_Granted_Only_Once_Ever()
        {
            var s = TestUtil.NewSession(out _);
            var breed = s.Database.breeds[0];
            long gems = s.State.Wallet.Gems;
            s.Purchases.GrantChickens(breed, 30); // crosses 25
            Assert.That(s.State.Wallet.Gems, Is.EqualTo(gems + breed.milestoneGems));
            s.State.Wallet.Cash = 3e6; s.State.Run.CashEarned = 3e6;
            s.Progression.TryPrestige();
            long afterPrestige = s.State.Wallet.Gems;
            s.Purchases.GrantChickens(breed, 30);
            Assert.That(s.State.Wallet.Gems, Is.EqualTo(afterPrestige));
        }

        [Test]
        public void Orders_Spawn_Progress_And_Pay_Out()
        {
            var s = TestUtil.NewSession(out _);
            s.Purchases.GrantChickens(s.Database.breeds[0], 20);
            s.RefreshSnapshot();
            var order = s.Orders.TrySpawnOrder();
            Assert.That(order, Is.Not.Null);
            s.Orders.Rush(order);
            var cash = s.State.Wallet.Cash;
            Assert.That(s.Orders.TryDeliver(order), Is.True);
            Assert.That(s.State.Wallet.Cash > cash, Is.True);
            Assert.That(s.State.Run.Orders, Does.Not.Contain(order));
        }

        [Test]
        public void Boost_Stacks_Up_To_The_Cap_And_Doubles_Throughput()
        {
            var s = TestUtil.NewSession(out _);
            var normal = s.Production.Compute(true, false).LayRate;
            for (int i = 0; i < 20; i++) s.Boosts.AddBoostMinutes(30);
            Assert.That(s.Boosts.BoostSecondsRemaining, Is.EqualTo(s.Boosts.BoostCapSeconds).Within(1e-6));
            Assert.That(s.Production.Compute(true, true).LayRate.ApproximatelyEquals(normal * 2), Is.True);
        }

        [Test]
        public void Default_Database_Is_Valid()
        {
            var db = DefaultGameContent.Create();
            Assert.That(db.Validate(), Is.Empty, string.Join("\n", db.Validate()));
            Assert.That(db.shopProducts.Any(p => p.grantsNoAds), Is.True);
        }
    }
}
