using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>Convenience item bought with Gems. Never required for progress.</summary>
    [CreateAssetMenu(menuName = "Golden Coop/Gem Offer", fileName = "GemOffer_")]
    public class GemOfferDefinition : DefinitionBase
    {
        public GemOfferKind kind;
        public long gemCost = 30;
        [Tooltip("TimeWarp: hours. GoldenHatch: fraction of owned chickens (min 5). ProductionBoost: minutes.")]
        public double amount = 1;
    }
}
