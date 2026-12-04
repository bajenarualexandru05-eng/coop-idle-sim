using GoldenCoop.Core;

namespace GoldenCoop.Economy
{
    /// <summary>The only place currencies are added or spent, so stats and events stay consistent.</summary>
    public sealed class Wallet
    {
        private readonly GameSession session;
        public Wallet(GameSession session) => this.session = session;

        private WalletState W => session.State.Wallet;

        public BigDouble Cash => W.Cash;
        public long Gems => W.Gems;

        /// <summary>Income from sales/orders: counts toward run earnings (Prestige) and lifetime stats.</summary>
        public void EarnCash(BigDouble amount)
        {
            if (!amount.IsPositive) return;
            W.Cash += amount;
            session.State.Run.CashEarned += amount;
            session.State.Stats.LifetimeCash += amount;
        }

        /// <summary>Cash granted without counting as run earnings (e.g. starting cash).</summary>
        public void GrantCash(BigDouble amount)
        {
            if (amount.IsPositive) W.Cash += amount;
        }

        public bool CanAfford(BigDouble cost) => W.Cash >= cost;

        public bool TrySpendCash(BigDouble cost)
        {
            if (cost.IsNegative || W.Cash < cost) return false;
            W.Cash -= cost;
            if (W.Cash.IsNegative) W.Cash = BigDouble.Zero;
            return true;
        }

        public void AddGems(long amount, string reason = null)
        {
            if (amount <= 0) return;
            W.Gems += amount;
            if (!string.IsNullOrEmpty(reason))
                session.Events.RaiseToast($"+{amount} Gems ({reason})", ToastKind.Reward);
            session.Events.RaiseStateChanged();
        }

        public bool TrySpendGems(long cost)
        {
            if (cost < 0 || W.Gems < cost) return false;
            W.Gems -= cost;
            session.Events.RaiseStateChanged();
            return true;
        }

        public bool TrySpendTokens(BigDouble cost)
        {
            if (W.PrestigeTokens < cost) return false;
            W.PrestigeTokens -= cost;
            return true;
        }

        public bool TrySpendShards(BigDouble cost)
        {
            if (W.AscensionShards < cost) return false;
            W.AscensionShards -= cost;
            return true;
        }
    }
}
