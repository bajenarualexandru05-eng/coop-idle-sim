using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>
    /// Single entry point to all game data assets. Assign one instance to the GameBootstrapper.
    /// Use "Golden Coop > Create Default Game Data" to generate a fully tuned set of assets.
    /// </summary>
    [CreateAssetMenu(menuName = "Golden Coop/Game Database", fileName = "GameDatabase")]
    public class GameDatabase : ScriptableObject
    {
        public BalanceConfig balance;
        public List<BreedDefinition> breeds = new List<BreedDefinition>();
        public List<CartonDefinition> cartons = new List<CartonDefinition>();
        public List<PipelineStageDefinition> stages = new List<PipelineStageDefinition>();
        public List<UpgradeDefinition> upgrades = new List<UpgradeDefinition>();
        public List<PrestigeUpgradeDefinition> prestigeUpgrades = new List<PrestigeUpgradeDefinition>();
        public List<EstateDefinition> estates = new List<EstateDefinition>();
        public List<AscensionPerkDefinition> ascensionPerks = new List<AscensionPerkDefinition>();
        public List<OrderTemplateDefinition> orderTemplates = new List<OrderTemplateDefinition>();
        public List<ShopProductDefinition> shopProducts = new List<ShopProductDefinition>();
        public List<GemOfferDefinition> gemOffers = new List<GemOfferDefinition>();

        private Dictionary<string, DefinitionBase> lookup;

        public PipelineStageDefinition GetStage(PipelineStage stage)
        {
            for (int i = 0; i < stages.Count; i++)
                if (stages[i] != null && stages[i].stage == stage) return stages[i];
            return null;
        }

        public T Get<T>(string id) where T : DefinitionBase
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (lookup == null) BuildLookup();
            return lookup.TryGetValue(id, out var def) ? def as T : null;
        }

        public IEnumerable<CartonDefinition> CartonsByTier => cartons.Where(c => c != null).OrderBy(c => c.tier);

        public void BuildLookup()
        {
            lookup = new Dictionary<string, DefinitionBase>();
            foreach (var def in AllDefinitions())
            {
                if (def == null || string.IsNullOrEmpty(def.id)) continue;
                if (lookup.ContainsKey(def.id))
                    Debug.LogWarning($"[GameDatabase] Duplicate id '{def.id}' ({def.name}). Ids must be unique across all definitions.");
                else
                    lookup.Add(def.id, def);
            }
        }

        public IEnumerable<DefinitionBase> AllDefinitions()
        {
            foreach (var d in breeds) yield return d;
            foreach (var d in cartons) yield return d;
            foreach (var d in stages) yield return d;
            foreach (var d in upgrades) yield return d;
            foreach (var d in prestigeUpgrades) yield return d;
            foreach (var d in estates) yield return d;
            foreach (var d in ascensionPerks) yield return d;
            foreach (var d in orderTemplates) yield return d;
            foreach (var d in shopProducts) yield return d;
            foreach (var d in gemOffers) yield return d;
        }

        /// <summary>Returns human-readable problems (missing references, duplicate ids, missing stages).</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            if (balance == null) problems.Add("BalanceConfig is not assigned.");
            if (breeds.Count == 0) problems.Add("No breeds defined.");
            if (cartons.Count == 0) problems.Add("No cartons defined.");
            foreach (PipelineStage s in System.Enum.GetValues(typeof(PipelineStage)))
                if (GetStage(s) == null) problems.Add($"Missing pipeline stage definition for {s}.");
            var seen = new HashSet<string>();
            foreach (var def in AllDefinitions())
            {
                if (def == null) { problems.Add("Null entry in a definition list."); continue; }
                if (string.IsNullOrEmpty(def.id)) problems.Add($"{def.name} has no id.");
                else if (!seen.Add(def.id)) problems.Add($"Duplicate id '{def.id}'.");
            }
            return problems;
        }

        private void OnValidate() => lookup = null;
    }
}
