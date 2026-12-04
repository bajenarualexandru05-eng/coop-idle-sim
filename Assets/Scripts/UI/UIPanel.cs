using GoldenCoop.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>Base class for tabs and popups: receives the GameContext once, then Refresh() is called ~5x per second while visible.</summary>
    public abstract class UIPanel : MonoBehaviour
    {
        protected GameContext Ctx { get; private set; }
        protected GameSession Session => Ctx.Session;

        public bool IsVisible => gameObject.activeInHierarchy;

        public virtual void Initialize(GameContext context) => Ctx = context;

        public abstract void Refresh();

        public virtual void Show()
        {
            gameObject.SetActive(true);
            if (Ctx != null) Refresh();
        }

        public virtual void Hide() => gameObject.SetActive(false);

        /// <summary>Adds a click listener if the button is assigned (explicit Unity null check, safe for unassigned fields).</summary>
        protected static void Listen(Button button, UnityAction action)
        {
            if (button != null) button.onClick.AddListener(action);
        }

        /// <summary>Assigns text only when it changed (avoids TMP mesh rebuilds and GC every refresh).</summary>
        protected static void SetText(TMP_Text label, string value)
        {
            if (label != null && label.text != value) label.text = value;
        }
    }
}
