using GoldenCoop.Core;
using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>Carton format used at the packing stage. The best unlocked carton is used automatically.</summary>
    [CreateAssetMenu(menuName = "Golden Coop/Carton", fileName = "Carton_")]
    public class CartonDefinition : DefinitionBase
    {
        [Min(1)] public int eggsPerCarton = 6;
        [Tooltip("Bonus value of eggs sold in this carton.")]
        public double valueMultiplier = 1;
        public BigDouble unlockCost;
        [Tooltip("Sort order; higher tiers replace lower ones when unlocked.")]
        public int tier;
    }
}
