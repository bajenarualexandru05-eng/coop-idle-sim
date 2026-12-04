using TMPro;
using UnityEngine;

namespace GoldenCoop.UI
{
    /// <summary>"+$12.5K" style popup that floats up and fades. Spawned by FloatingTextSpawner.</summary>
    public sealed class FloatingText : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private float lifetime = 0.9f;
        [SerializeField] private float riseSpeed = 160f;
        private float age;

        public void Play(string text, Color color)
        {
            if (label == null) label = GetComponent<TMP_Text>();
            label.text = text;
            label.color = color;
            age = 0f;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            age += Time.unscaledDeltaTime;
            transform.localPosition += Vector3.up * (riseSpeed * Time.unscaledDeltaTime);
            if (label != null)
            {
                var c = label.color;
                c.a = Mathf.Clamp01(1f - age / lifetime);
                label.color = c;
            }
            if (age >= lifetime) gameObject.SetActive(false);
        }
    }
}
