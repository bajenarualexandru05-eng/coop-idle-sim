using System.Collections.Generic;
using GoldenCoop.Core;
using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>Permanent upgrade bought with Prestige Tokens. Reset on Ascension.</summary>
    [CreateAssetMenu(menuName = "Golden Coop/Prestige Upgrade", fileName = "PrestigeUpgrade_")]
    public class PrestigeUpgradeDefinition : DefinitionBase
    {
        public List<StatModifier> modifiers = new List<StatModifier>();
        public BigDouble baseTokenCost = 5;
        public double costGrowth = 1.6;
        public int maxLevel = 50;
        [Tooltip("Optional estate id required to see this upgrade.")]
        public string requiredEstateId;

        public BigDouble CostForLevel(int currentLevel) => BigDouble.Ceiling(baseTokenCost * BigDouble.Pow(costGrowth, currentLevel));
    }
}
