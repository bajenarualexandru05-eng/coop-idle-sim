using GoldenCoop.Core;

namespace GoldenCoop.Economy
{
    /// <summary>The stackable 2x production boost and the cooldown for utility ads.</summary>
    public sealed class BoostService
    {
        private readonly GameSession session;
        public BoostService(GameSession session) => this.session = session;

        private BoostState Boosts => session.State.Boosts;

        public bool IsBoostActive => Boosts.ProductionBoostSeconds > 0;
        public double BoostSecondsRemaining => Boosts.ProductionBoostSeconds;
        public double BoostCapSeconds => session.Database.balance.boostCapMinutes * 60d;
        public bool IsBoostAtCap => Boosts.ProductionBoostSeconds >= BoostCapSeconds - 1d;

        /// <summary>Adds boost time, clamped to the cap. Returns seconds actually added.</summary>
        public double AddBoostMinutes(double minutes)
        {
            double before = Boosts.ProductionBoostSeconds;
            Boosts.ProductionBoostSeconds = System.Math.Min(BoostCapSeconds, before + minutes * 60d);
            double added = Boosts.ProductionBoostSeconds - before;
            session.Events.RaiseToast($"2x Production Boost: {BigDoubleFormatter.Duration(Boosts.ProductionBoostSeconds)} left", ToastKind.Reward);
            session.Events.RaiseStateChanged();
            return added;
        }

        public bool IsUtilityAdReady => session.Clock.UnixSeconds >= Boosts.UtilityAdReadyAtUnix;
        public double UtilityAdCooldownRemaining => System.Math.Max(0, Boosts.UtilityAdReadyAtUnix - session.Clock.UnixSeconds);

        public void StartUtilityCooldown()
            => Boosts.UtilityAdReadyAtUnix = session.Clock.UnixSeconds + (long)session.Database.balance.utilityAdCooldownSeconds;

        /// <summary>Grain is "low" below 25% of the silo: the grain-refill ad is offered.</summary>
        public bool IsGrainLow
        {
            get
            {
                var snap = session.Snapshot;
                return snap.GrainCapacity.IsPositive && session.State.Wallet.Grain < snap.GrainCapacity * 0.25d;
            }
        }
    }
}
