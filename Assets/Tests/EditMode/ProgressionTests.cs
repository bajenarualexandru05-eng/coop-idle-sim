using GoldenCoop.Core;
using GoldenCoop.Data;
using GoldenCoop.Progression;
using NUnit.Framework;

namespace GoldenCoop.Tests
{
    public class ProgressionTests
    {
        [Test]
        public void Prestige_Requires_Threshold_And_Previews_Tokens()
        {
            var s = TestUtil.NewSession(out _);
            Assert.That(s.Progression.CanPrestige, Is.False);
            Assert.That(s.Progression.PreviewTokens.IsZero, Is.True);

            s.State.Run.CashEarned = s.Progression.PrestigeThreshold * 4; // sqrt(4) * 10 = 20 tokens
            Assert.That(s.Progression.CanPrestige, Is.True);
            Assert.That(s.Progression.PreviewTokens.ToDouble(), Is.EqualTo(20));
            Assert.That(s.Progression.RunCashForNextToken() > s.State.Run.CashEarned, Is.True);
        }

        [Test]
        public void Prestige_Resets_The_Run_And_Keeps_Meta_Progress()
        {
            var s = TestUtil.NewSession(out _);
            s.Purchases.GrantChickens(s.Database.breeds[0], 50);
            s.State.Wallet.Cash = 5e6;
            s.State.Run.CashEarned = s.Progression.PrestigeThreshold;
            long gems = s.State.Wallet.Gems;

            Assert.That(s.Progression.TryPrestige(), Is.True);
            Assert.That(s.State.Run.GetBreed(s.Database.breeds[0].id).Owned, Is.EqualTo(1));
            Assert.That(s.State.Wallet.Cash, Is.EqualTo(s.Database.balance.startingCash));
            Assert.That(s.State.Wallet.PrestigeTokens.ToDouble(), Is.EqualTo(10));
            Assert.That(s.State.Prestige.PrestigeCount, Is.EqualTo(1));
            Assert.That(s.State.Wallet.Gems, Is.EqualTo(gems + s.Database.balance.gemsPerPrestige));
            Assert.That(s.Stats.TokenIncomeMultiplier.ToDouble(), Is.EqualTo(1.2).Within(1e-9));
        }

        [Test]
        public void Prestige_Upgrades_And_Estates_Spend_Tokens_And_Apply_Stats()
        {
            var s = TestUtil.NewSession(out _);
            s.State.Wallet.PrestigeTokens = 1000;
            var estate = s.Database.estates[0];
            var second = s.Database.estates[1];
            Assert.That(s.Progression.TryBuyEstate(second), Is.False, "estates must be bought in order");
            var lay = s.Stats.Get(StatType.LayRate);
            Assert.That(s.Progression.TryBuyEstate(estate), Is.True);
            Assert.That(s.Stats.Get(StatType.LayRate) > lay, Is.True);

            var up = s.Database.prestigeUpgrades[0];
            var cost = s.Progression.PrestigeUpgradeCost(up);
            var tokens = s.State.Wallet.PrestigeTokens;
            Assert.That(s.Progression.TryBuyPrestigeUpgrade(up), Is.True);
            Assert.That(s.State.Wallet.PrestigeTokens, Is.EqualTo(tokens - cost));
        }

        [Test]
        public void Income_Prestige_Upgrades_Stack_Additively_So_Tokens_Cannot_Snowball()
        {
            // Token costs grow geometrically per level. If an income upgrade also multiplied per level,
            // income would grow faster than tokens cost and later runs would explode (1e9+ tokens per run).
            var incomeStats = new[]
            {
                StatType.EggValue, StatType.LayRate, StatType.CollectRate,
                StatType.PackRate, StatType.SellRate, StatType.GlobalIncome,
            };
            var s = TestUtil.NewSession(out _);
            foreach (var up in s.Database.prestigeUpgrades)
                foreach (var m in up.modifiers)
                    if (System.Array.IndexOf(incomeStats, m.stat) >= 0 && m.mode == ModifierMode.MultiplyPerLevel)
                        Assert.That(System.Math.Pow(m.value, up.maxLevel), Is.LessThanOrEqualTo(100d),
                            $"{up.id} compounds income per level without a tight cap");

            s.State.Prestige.UpgradeLevels["pu_heirloom_recipes"] = 10;
            s.Stats.Invalidate();
            Assert.That(s.Stats.GetDouble(StatType.EggValue), Is.EqualTo(6d).Within(1e-9)); // 1 + 10 x 50%
        }

        [Test]
        public void Ascension_Resets_Prestige_Layer_And_Grants_Shards()
        {
            var s = TestUtil.NewSession(out _);
            var b = s.Database.balance;
            s.State.Prestige.PrestigeCount = b.ascensionRequiredPrestiges;
            s.State.Prestige.TotalPrestigeCount = b.ascensionRequiredPrestiges;
            s.State.Prestige.LifetimeTokens = b.ascensionTokenThreshold * 4;
            s.State.Wallet.PrestigeTokens = 777;
            s.State.Prestige.OwnedEstates.Add(s.Database.estates[0].id);
            s.State.Prestige.UpgradeLevels["pu_golden_feed"] = 3;

            Assert.That(s.Progression.CanAscend, Is.True);
            var shards = s.Progression.PreviewShards;
            Assert.That(shards.ToDouble(), Is.EqualTo(6)); // 3 * sqrt(4)
            Assert.That(s.Progression.TryAscend(), Is.True);

            Assert.That(s.State.Wallet.AscensionShards, Is.EqualTo(shards));
            Assert.That(s.State.Wallet.PrestigeTokens.IsZero, Is.True);
            Assert.That(s.State.Prestige.OwnedEstates, Is.Empty);
            Assert.That(s.State.Prestige.UpgradeLevels, Is.Empty);
            Assert.That(s.State.Ascension.AscensionCount, Is.EqualTo(1));
        }

        [Test]
        public void Keep_Managers_Perk_Survives_Prestige()
        {
            var s = TestUtil.NewSession(out _);
            s.State.Ascension.PerkLevels["perk_loyal_farmhands"] = 1;
            s.Stats.Invalidate();
            s.State.Run.Managers[1] = true;
            s.State.Run.CashEarned = s.Progression.PrestigeThreshold;
            s.Progression.TryPrestige();
            Assert.That(s.State.Run.Managers[1], Is.True);
        }

        [Test]
        public void Offline_Progress_Is_Capped_And_Scaled_By_Efficiency()
        {
            var s = TestUtil.NewSession(out var clock);
            s.Purchases.GrantChickens(s.Database.breeds[0], 5);
            s.RefreshSnapshot();
            long last = clock.UnixMilliseconds;
            var report = s.Offline.Calculate(last, last + 3L * 24 * 3600 * 1000); // 3 days away
            Assert.That(report.WasCapped, Is.True);
            Assert.That(report.CreditedSeconds, Is.EqualTo(s.Database.balance.baseOfflineCapHours * 3600).Within(1e-6));
            Assert.That(report.Efficiency, Is.EqualTo(s.Database.balance.baseOfflineEfficiency).Within(1e-9));
            Assert.That(report.Cash.IsPositive, Is.True);

            var cash = s.State.Wallet.Cash;
            s.Offline.Claim(report, 2);
            Assert.That((s.State.Wallet.Cash - cash).ApproximatelyEquals(report.Cash * 2), Is.True);
            s.Offline.Claim(report, 2); // double claim is ignored
            Assert.That((s.State.Wallet.Cash - cash).ApproximatelyEquals(report.Cash * 2), Is.True);
        }

        [Test]
        public void Clock_Set_Backwards_Grants_Nothing()
        {
            var s = TestUtil.NewSession(out var clock);
            var report = s.Offline.Calculate(clock.UnixMilliseconds, clock.UnixMilliseconds - 3600_000);
            Assert.That(report.CreditedSeconds, Is.EqualTo(0));
            Assert.That(report.Cash.IsZero, Is.True);
        }
    }

    public class PacingTests
    {
        /// <summary>The calibration contract: a near-optimal casual player reaches the first Prestige in ~20-30 minutes.</summary>
        [Test]
        public void First_Prestige_Lands_In_The_Target_Window()
        {
            var sim = new PacingSimulator(DefaultGameContent.Create());
            var casual = sim.Run(PlayerProfile.Casual);
            var active = sim.Run(PlayerProfile.Active);
            TestContext.WriteLine(casual);
            TestContext.WriteLine(active);
            Assert.That(casual.FirstPrestigeSeconds / 60, Is.InRange(20, 30), "casual player");
            Assert.That(active.FirstPrestigeSeconds / 60, Is.InRange(14, 25), "very active player may be a bit faster");
        }
    }
}
