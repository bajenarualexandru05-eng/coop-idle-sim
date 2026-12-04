using System.IO;
using GoldenCoop.Core;
using GoldenCoop.Persistence;
using NUnit.Framework;

namespace GoldenCoop.Tests
{
    public class PersistenceTests
    {
        private string dir;

        [SetUp] public void SetUp() => dir = Path.Combine(Path.GetTempPath(), "gc_tests_" + System.Guid.NewGuid().ToString("N"));
        [TearDown] public void TearDown() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

        private SaveSystem NewSaveSystem(IClock clock) => new SaveSystem(dir, new UnityJsonSerializer(), clock, "test");

        [Test]
        public void Save_And_Load_Round_Trips_BigDouble_Exactly()
        {
            var s = TestUtil.NewSession(out var clock);
            s.State.Wallet.Cash = BigDouble.FromMantissaExponent(1.2345678901234567, 4321);
            s.State.Wallet.PrestigeTokens = BigDouble.FromMantissaExponent(9.999999999999998, 99);
            s.State.Run.Nests.Add(123.456, 789.0123);
            s.State.Run.UpgradeLevels["upg_premium_feed"] = 7;
            s.State.Monetization.TransactionLog.Add(new TransactionRecord { ProductId = "p", Status = "Purchased", TransactionId = "t1" });
            s.Advance(30);

            var saves = NewSaveSystem(clock);
            Assert.That(saves.Save(s.State), Is.True, saves.LastError);
            Assert.That(saves.TryLoad(out var loaded, out var source), Is.True);
            Assert.That(source, Is.EqualTo(LoadSource.Primary));

            Assert.That(loaded.Wallet.Cash.Mantissa, Is.EqualTo(s.State.Wallet.Cash.Mantissa));
            Assert.That(loaded.Wallet.Cash.Exponent, Is.EqualTo(s.State.Wallet.Cash.Exponent));
            Assert.That(loaded.Wallet.PrestigeTokens, Is.EqualTo(s.State.Wallet.PrestigeTokens));
            Assert.That(loaded.Run.Nests.Count, Is.EqualTo(s.State.Run.Nests.Count));
            Assert.That(loaded.Run.CashEarned, Is.EqualTo(s.State.Run.CashEarned));
            Assert.That(loaded.Run.GetUpgradeLevel("upg_premium_feed"), Is.EqualTo(7));
            Assert.That(loaded.Run.RunSeconds, Is.EqualTo(s.State.Run.RunSeconds));
            Assert.That(loaded.Monetization.TransactionLog.Count, Is.EqualTo(1));
            Assert.That(loaded.Stats.LastSaveUnixMs, Is.EqualTo(clock.UnixMilliseconds));
        }

        [Test]
        public void Falls_Back_To_Backup_When_Primary_Is_Corrupt()
        {
            var s = TestUtil.NewSession(out var clock);
            var saves = NewSaveSystem(clock);
            s.State.Wallet.Gems = 111; saves.Save(s.State);
            s.State.Wallet.Gems = 222; saves.Save(s.State); // backup now holds 111
            File.WriteAllText(saves.PrimaryPath, "{ this is not json");

            Assert.That(saves.TryLoad(out var loaded, out var source), Is.True);
            Assert.That(source, Is.EqualTo(LoadSource.Backup));
            Assert.That(loaded.Wallet.Gems, Is.EqualTo(111));
        }

        [Test]
        public void Export_Import_Round_Trip_And_Rejects_Garbage()
        {
            var s = TestUtil.NewSession(out var clock);
            s.State.Wallet.Gems = 4242;
            var saves = NewSaveSystem(clock);
            string exported = saves.Export(s.State);
            Assert.That(exported, Does.StartWith(SaveSystem.ExportPrefix));

            Assert.That(saves.TryImport(exported, out var imported, out var error), Is.True, error);
            Assert.That(imported.Wallet.Gems, Is.EqualTo(4242));

            Assert.That(saves.TryImport("hello", out _, out error), Is.False);
            Assert.That(saves.TryImport(SaveSystem.ExportPrefix + "!!!notbase64", out _, out error), Is.False);
        }

        [Test]
        public void Hard_Reset_Deletes_Saves()
        {
            var s = TestUtil.NewSession(out var clock);
            var saves = NewSaveSystem(clock);
            saves.Save(s.State); saves.Save(s.State);
            saves.DeleteAll();
            Assert.That(saves.HasSave, Is.False);
        }
    }
}
