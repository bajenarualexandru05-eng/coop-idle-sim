using System;
using GoldenCoop.Core;
using GoldenCoop.Data;
using GoldenCoop.Economy;

namespace GoldenCoop.Progression
{
    /// <summary>Result of an absence, shown in the Welcome Back popup.</summary>
    public sealed class OfflineReport
    {
        public double ElapsedSeconds;     // real time away
        public double CreditedSeconds;    // after the cap
        public double CapSeconds;
        public double Efficiency;         // 0..1
        public BigDouble Cash;            // at 1x
        public BigDouble EggsSold;
        public BigDouble GrainEaten;
        public bool WasCapped => ElapsedSeconds > CapSeconds;
        public bool Claimed;
    }

    /// <summary>
    /// Offline earnings use the steady-state pipeline model (no per-tick simulation), split into a
    /// Well-Fed phase (until grain runs out) and a hungry phase. Boost timers and orders pause while away.
    /// Uses UTC unix timestamps, so time zone / DST changes never create or destroy progress.
    /// </summary>
    public sealed class OfflineProgressCalculator
    {
        private readonly GameSession session;
        public OfflineProgressCalculator(GameSession session) => this.session = session;

        public double CapSeconds
        {
            get
            {
                var b = session.Database.balance;
                double hours = Math.Min(b.maxOfflineCapHours, session.Stats.GetDouble(StatType.OfflineCapHours));
                return Math.Max(0, hours) * 3600d;
            }
        }

        public double Efficiency
        {
            get
            {
                var b = session.Database.balance;
                return Math.Max(0, Math.Min(b.maxOfflineEfficiency, session.Stats.GetDouble(StatType.OfflineEfficiency)));
            }
        }

        /// <summary>Computes (but does not apply) the report for the time since the last save.</summary>
        public OfflineReport Calculate(long lastSaveUnixMs, long nowUnixMs)
        {
            var report = new OfflineReport
            {
                ElapsedSeconds = Math.Max(0, (nowUnixMs - lastSaveUnixMs) / 1000d), // clock set backwards -> 0
                CapSeconds = CapSeconds,
                Efficiency = Efficiency,
            };
            report.CreditedSeconds = Math.Min(report.ElapsedSeconds, report.CapSeconds);
            if (report.CreditedSeconds <= 0) return report;

            var fed = session.Production.Compute(true, false);
            var hungry = session.Production.Compute(false, false);

            // How long grain lasts: grain / (consumption - regen).
            double fedSeconds = report.CreditedSeconds;
            BigDouble net = fed.GrainConsumption - fed.GrainRegen;
            BigDouble grain = session.State.Wallet.Grain;
            if (net.IsPositive)
            {
                fedSeconds = grain.IsPositive ? Math.Min(report.CreditedSeconds, (grain / net).ToDouble()) : 0d;
            }
            double hungrySeconds = report.CreditedSeconds - fedSeconds;

            report.Cash = (fed.IncomePerSecond * fedSeconds + hungry.IncomePerSecond * hungrySeconds) * report.Efficiency;
            report.EggsSold = (fed.FlowEggsPerSecond * fedSeconds + hungry.FlowEggsPerSecond * hungrySeconds) * report.Efficiency;
            report.GrainEaten = BigDouble.Min(grain, BigDouble.Max(BigDouble.Zero, net * report.CreditedSeconds));
            return report;
        }

        /// <summary>Applies the report: grain change and cash times <paramref name="multiplier"/> (2 after a rewarded ad).</summary>
        public void Claim(OfflineReport report, double multiplier, bool showToast = true)
        {
            if (report == null || report.Claimed) return;
            report.Claimed = true;
            var w = session.State.Wallet;
            var snap = session.Production.Compute(true, false);
            BigDouble net = snap.GrainRegen - snap.GrainConsumption;
            if (net.IsPositive) // silo refills while away
                w.Grain = BigDouble.Min(snap.GrainCapacity, w.Grain + net * report.CreditedSeconds);
            else
                w.Grain = BigDouble.Max(BigDouble.Zero, w.Grain - report.GrainEaten);
            session.Wallet.EarnCash(report.Cash * multiplier);
            if (showToast) session.Events.RaiseToast($"Welcome back! +{BigDoubleFormatter.Cash(report.Cash * multiplier)}", ToastKind.Reward);
            session.Events.RaiseStateChanged();
        }
    }
}
