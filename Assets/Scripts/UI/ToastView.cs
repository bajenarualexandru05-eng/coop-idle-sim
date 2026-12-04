using System.Collections.Generic;
using GoldenCoop.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>Queued, non-blocking notifications that fade in and out at the top of the screen.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ToastView : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private Image background;
        [SerializeField] private float displaySeconds = 2.2f;
        [SerializeField] private float fadeSeconds = 0.25f;
        [SerializeField] private int maxQueue = 4;

        private readonly Queue<(string, ToastKind)> queue = new Queue<(string, ToastKind)>();
        private CanvasGroup group;
        private float timer;
        private bool showing;

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
        }

        public void Show(string message, ToastKind kind)
        {
            if (queue.Count >= maxQueue) queue.Dequeue(); // keep it fresh; drop the oldest
            queue.Enqueue((message, kind));
            if (!showing) Next();
        }

        private void Next()
        {
            if (queue.Count == 0) { showing = false; return; }
            var (message, kind) = queue.Dequeue();
            if (label != null) label.text = message;
            if (background != null) background.color = ColorFor(kind);
            timer = 0f;
            showing = true;
        }

        private void Update()
        {
            if (group == null) return;
            if (!showing) { group.alpha = Mathf.MoveTowards(group.alpha, 0f, Time.unscaledDeltaTime / fadeSeconds); return; }
            timer += Time.unscaledDeltaTime;
            float a = timer < fadeSeconds ? timer / fadeSeconds : (timer > displaySeconds - fadeSeconds ? (displaySeconds - timer) / fadeSeconds : 1f);
            group.alpha = Mathf.Clamp01(a);
            if (timer >= displaySeconds) Next();
        }

        private static Color ColorFor(ToastKind kind)
        {
            switch (kind)
            {
                case ToastKind.Success: return new Color(0.36f, 0.62f, 0.32f, 0.95f);
                case ToastKind.Warning: return new Color(0.82f, 0.42f, 0.25f, 0.95f);
                case ToastKind.Reward: return new Color(0.85f, 0.62f, 0.12f, 0.95f);
                default: return new Color(0.35f, 0.25f, 0.18f, 0.92f);
            }
        }
    }
}
