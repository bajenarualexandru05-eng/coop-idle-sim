using System.Collections.Generic;
using GoldenCoop.Core;
using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>Ascension perk bought with Ascension Shards. Never reset.</summary>
    [CreateAssetMenu(menuName = "Golden Coop/Ascension Perk", fileName = "Perk_")]
    public class AscensionPerkDefinition : DefinitionBase
    {
        public AscensionPerkType perkType;
        public List<StatModifier> modifiers = new List<StatModifier>();
        public BigDouble baseShardCost = 1;
        public double costGrowth = 2;
        public int maxLevel = 1;

        public BigDouble CostForLevel(int currentLevel) => BigDouble.Ceiling(baseShardCost * BigDouble.Pow(costGrowth, currentLevel));
    }
}
