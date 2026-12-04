using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>Reusable modal confirmation (Prestige, Ascension, hard reset, import).</summary>
    public sealed class ConfirmDialog : UIPanel
    {
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text messageLabel;
        [SerializeField] private Button confirmButton;
        [SerializeField] private TMP_Text confirmLabel;
        [SerializeField] private Button cancelButton;

        private Action onConfirm;

        private void Awake()
        {
            if (confirmButton != null) confirmButton.onClick.AddListener(() => { var cb = onConfirm; Hide(); cb?.Invoke(); });
            if (cancelButton != null) cancelButton.onClick.AddListener(Hide);
        }

        public void Open(string title, string message, string confirmText, Action confirm)
        {
            onConfirm = confirm;
            SetText(titleLabel, title);
            SetText(messageLabel, message);
            SetText(confirmLabel, confirmText);
            Show();
            transform.SetAsLastSibling();
        }

        public override void Refresh() { }
    }
}
