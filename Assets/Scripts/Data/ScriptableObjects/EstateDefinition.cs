using System.Collections.Generic;
using GoldenCoop.Core;
using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>Farm estate bought once with Prestige Tokens. Its bonuses persist across Prestiges.</summary>
    [CreateAssetMenu(menuName = "Golden Coop/Estate", fileName = "Estate_")]
    public class EstateDefinition : DefinitionBase
    {
        public BigDouble tokenCost = 20;
        [Tooltip("Applied once (level 1) while the estate is owned.")]
        public List<StatModifier> modifiers = new List<StatModifier>();
        [Tooltip("Estates must be bought in order; this is the required previous estate id.")]
        public string previousEstateId;
        public Color themeColor = new Color(0.6f, 0.8f, 0.4f);
    }
}
