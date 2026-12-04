using System;
using System.Linq;
using GoldenCoop.Core;
using GoldenCoop.Data;

namespace GoldenCoop.Economy
{
    /// <summary>Convenience items bought with Gems. Everything here is also reachable for free by playing.</summary>
    public sealed class GemShopService
    {
        private readonly GameSession session;
        public GemShopService(GameSession session) => this.session = session;

        public bool CanBuy(GemOfferDefinition offer, out string reason)
        {
            reason = null;
            if (session.State.Wallet.Gems < offer.gemCost) { reason = "Not enough Gems"; return false; }
            switch (offer.kind)
            {
                case GemOfferKind.GoldenHatch when BestUnlockedBreed() == null:
                    reason = "Build a coop first"; return false;
                case GemOfferKind.ProductionBoost when session.Boosts.IsBoostAtCap:
                    reason = "Boost is at max"; return false;
                case GemOfferKind.GrainDelivery when session.State.Wallet.Grain >= session.Snapshot.GrainCapacity:
                    reason = "Silo is full"; return false;
            }
            return true;
        }

        public bool TryBuy(GemOfferDefinition offer)
        {
            if (!CanBuy(offer, out string reason))
            {
                session.Events.RaiseToast(reason, ToastKind.Warning);
                return false;
            }
            if (!session.Wallet.TrySpendGems(offer.gemCost)) return false;

            switch (offer.kind)
            {
                case GemOfferKind.TimeWarp:
                    var cash = session.Snapshot.IncomePerSecond * (offer.amount * 3600d);
                    session.Wallet.EarnCash(cash);
                    session.Events.RaiseToast($"Time Warp! +{BigDoubleFormatter.Cash(cash)}", ToastKind.Reward);
                    break;
                case GemOfferKind.GoldenHatch:
                    var breed = BestUnlockedBreed();
                    long owned = session.State.Run.GetBreed(breed.id).Owned;
                    long count = Math.Max(5, (long)Math.Ceiling(owned * offer.amount));
                    session.Purchases.GrantChickens(breed, count);
                    session.Events.RaiseToast($"Golden Hatch! +{count} {breed.displayName} chickens", ToastKind.Reward);
                    break;
                case GemOfferKind.GrainDelivery:
                    session.Purchases.FillGrain();
                    session.Events.RaiseToast("Grain delivered — the silo is full!", ToastKind.Reward);
                    break;
                case GemOfferKind.ProductionBoost:
                    session.Boosts.AddBoostMinutes(offer.amount);
                    break;
            }
            session.Events.RaiseStateChanged();
            return true;
        }

        public BreedDefinition BestUnlockedBreed()
            => session.Database.breeds.LastOrDefault(b => session.State.Run.GetBreed(b.id).Unlocked);
    }
}
