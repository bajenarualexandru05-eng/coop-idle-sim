using System;

namespace GoldenCoop.Core
{
    public enum ToastKind { Info, Success, Warning, Reward }

    /// <summary>
    /// Instance event hub owned by the GameSession. Systems raise events; UI listens.
    /// Keeps gameplay code free of UI references (and makes headless tests trivial).
    /// </summary>
    public sealed class GameEvents
    {
        /// <summary>Wallet or owned-item counts changed. UI should refresh labels/buttons.</summary>
        public event Action StateChanged;
        /// <summary>Anything affecting stats changed (upgrade bought, prestige...). Stat caches must rebuild.</summary>
        public event Action StatsInvalidated;
        public event Action<string, ToastKind> Toast;
        public event Action<OrderState> OrderSpawned;
        public event Action<OrderState> OrderCompleted;
        public event Action<OrderState> OrderExpired;
        public event Action<BigDouble> Prestiged;          // tokens gained
        public event Action<BigDouble> Ascended;           // shards gained
        public event Action<string> MilestoneReached;      // message
        public event Action Saved;

        public void RaiseStateChanged() => StateChanged?.Invoke();
        public void RaiseStatsInvalidated() { StatsInvalidated?.Invoke(); StateChanged?.Invoke(); }
        public void RaiseToast(string message, ToastKind kind = ToastKind.Info) => Toast?.Invoke(message, kind);
        public void RaiseOrderSpawned(OrderState o) => OrderSpawned?.Invoke(o);
        public void RaiseOrderCompleted(OrderState o) => OrderCompleted?.Invoke(o);
        public void RaiseOrderExpired(OrderState o) => OrderExpired?.Invoke(o);
        public void RaisePrestiged(BigDouble tokens) => Prestiged?.Invoke(tokens);
        public void RaiseAscended(BigDouble shards) => Ascended?.Invoke(shards);
        public void RaiseMilestone(string message) => MilestoneReached?.Invoke(message);
        public void RaiseSaved() => Saved?.Invoke();
    }
}
