using UnityEngine;

namespace GoldenCoop.Persistence
{
    public interface IJsonSerializer
    {
        string Serialize<T>(T value, bool pretty);
        T Deserialize<T>(string json);
    }

    /// <summary>Default serializer using Unity's built-in JsonUtility (fast, no dependencies, IL2CPP-safe).</summary>
    public sealed class UnityJsonSerializer : IJsonSerializer
    {
        public string Serialize<T>(T value, bool pretty) => JsonUtility.ToJson(value, pretty);
        public T Deserialize<T>(string json) => JsonUtility.FromJson<T>(json);
    }
}
