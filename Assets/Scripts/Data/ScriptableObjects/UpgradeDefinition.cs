using System.Collections.Generic;
using GoldenCoop.Core;
using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>Run upgrade bought with Cash. Reset on Prestige.</summary>
    [CreateAssetMenu(menuName = "Golden Coop/Run Upgrade", fileName = "Upgrade_")]
    public class UpgradeDefinition : DefinitionBase
    {
        public List<StatModifier> modifiers = new List<StatModifier>();
        public BigDouble baseCost = 100;
        public double costGrowth = 3;
        public int maxLevel = 25;
        [Tooltip("Hidden until the run has earned this much cash.")]
        public BigDouble revealAtRunCash;

        public BigDouble CostForLevel(int currentLevel) => baseCost * BigDouble.Pow(costGrowth, currentLevel);
    }
}
