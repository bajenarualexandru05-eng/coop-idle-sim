using GoldenCoop.Core;
using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>
    /// One stage of the egg-to-sale pipeline (Collect, Pack, Sell) with its upgrade curve
    /// and Automation Manager.
    /// </summary>
    [CreateAssetMenu(menuName = "Golden Coop/Pipeline Stage", fileName = "Stage_")]
    public class PipelineStageDefinition : DefinitionBase
    {
        public PipelineStage stage;

        [Header("Capacity")]
        [Tooltip("Collect/Pack: eggs per second. Sell: cartons per second.")]
        public double baseRate = 2;
        [Tooltip("Capacity multiplier per upgrade level.")]
        public double rateGrowthPerLevel = 1.2;
        [Tooltip("Every N levels the capacity doubles (0 = never).")]
        public int doublingEveryLevels = 25;

        [Header("Upgrade Cost")]
        public BigDouble upgradeBaseCost = 25;
        public double upgradeCostGrowth = 1.3;
        public int maxLevel = 1000;

        [Header("Automation")]
        [Tooltip("Fraction of capacity the stage runs at without its manager.")]
        public double idleEfficiency = 0.35;
        [Tooltip("Seconds of full capacity processed instantly per tap.")]
        public double tapSeconds = 2;
        public string managerName = "Manager";
        [TextArea] public string managerDescription;
        public BigDouble managerCost = 500;
    }
}
