using UnityEngine;

namespace GoldenCoop.Data
{
    /// <summary>Base for every data asset: a stable string id used by saves and lookups.</summary>
    public abstract class DefinitionBase : ScriptableObject
    {
        [Tooltip("Stable id stored in save files. Never change it after release.")]
        public string id;
        public string displayName;
        [TextArea(2, 4)] public string description;
        public Sprite icon;

        public override string ToString() => $"{GetType().Name}({id})";
    }
}
