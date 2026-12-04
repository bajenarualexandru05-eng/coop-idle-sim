using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>
    /// Template for a customer/bakery order. Quantities and rewards are expressed in
    /// "seconds of current production" so orders scale automatically through the whole game.
    /// </summary>
    [CreateAssetMenu(menuName = "Golden Coop/Order Template", fileName = "Order_")]
    public class OrderTemplateDefinition : DefinitionBase
    {
        public string customerName = "Village Bakery";
        public OrderRequestKind requestKind;
        [Tooltip("Requested eggs = matching eggs/s * this many seconds.")]
        public double quantitySeconds = 60;
        [Tooltip("Minimum requested eggs, so early orders are not trivial.")]
        public double minimumQuantity = 10;
        [Tooltip("Seconds before the order expires (if not completed).")]
        public double durationSeconds = 180;
        [Tooltip("Cash reward = current income/s * this many seconds * Order Reward bonus.")]
        public double cashRewardSeconds = 90;
        public int gemReward = 1;
        public double gemChance = 0.3;
        [Tooltip("Relative spawn weight.")]
        public float weight = 1;
        [Tooltip("Only spawns once the run has earned this much cash.")]
        public double minRunCash;
    }
}
