using GoldenCoop.Core;
using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>A chicken breed with its own coop. Players buy chickens of a breed after unlocking its coop.</summary>
    [CreateAssetMenu(menuName = "Golden Coop/Breed", fileName = "Breed_")]
    public class BreedDefinition : DefinitionBase
    {
        [Header("Trait")]
        public BreedTrait trait;
        [Tooltip("Short player-facing trait label, e.g. 'Fast Layer'.")]
        public string traitLabel;
        public Color coopColor = new Color(0.85f, 0.65f, 0.4f);

        [Header("Unlock")]
        [Tooltip("Cash to build this breed's coop. 0 = unlocked from the start.")]
        public BigDouble coopUnlockCost;
        [Tooltip("Prestiges required before this coop can be built (0 = none).")]
        public int requiredPrestiges;
        [Tooltip("Optional estate id that must be owned to build this coop.")]
        public string requiredEstateId;

        [Header("Chickens")]
        public BigDouble chickenBaseCost = 10;
        [Tooltip("Price multiplier per chicken owned.")]
        public double chickenCostGrowth = 1.1;
        [Tooltip("Eggs per second laid by one chicken before any bonus.")]
        public double layRatePerChicken = 0.5;
        [Tooltip("Base cash value of one egg of this breed.")]
        public BigDouble eggValue = 1;
        public double rareChance = 0.01;
        [Tooltip("Grain eaten per chicken per second (relative units).")]
        public double grainUsePerChicken = 0.01;

        [Header("Milestones")]
        [Tooltip("Owning this many chickens multiplies the breed's output by milestoneMultiplier.")]
        public int[] milestones = { 25, 50, 100, 150, 200, 250, 300, 400, 500, 750, 1000 };
        public double milestoneMultiplier = 2;
        [Tooltip("Gems granted the first time each milestone is reached.")]
        public int milestoneGems = 2;
    }
}
