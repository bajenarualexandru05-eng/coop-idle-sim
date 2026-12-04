using GoldenCoop.Monetization;
using TMPro;
using UnityEngine;

namespace GoldenCoop.UI
{
    /// <summary>Full-screen input blocker with a status message while an ad plays or the store is busy.</summary>
    public sealed class BusyOverlay : UIPanel
    {
        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text messageLabel;
        [SerializeField] private RectTransform spinner;

        public override void Refresh()
        {
            if (Ctx == null) return;
            var state = Ctx.Monetization.BusyState;
            bool busy = Ctx.Monetization.IsBusy;
            var target = root != null ? root : gameObject;
            if (target.activeSelf != busy) target.SetActive(busy);
            if (!busy) return;
            switch (state)
            {
                case MonetizationBusyState.ShowingAd: SetText(messageLabel, "Playing video..."); break;
                case MonetizationBusyState.LoadingAd: SetText(messageLabel, "Loading video..."); break;
                case MonetizationBusyState.Purchasing: SetText(messageLabel, "Contacting the store..."); break;
                case MonetizationBusyState.Restoring: SetText(messageLabel, "Restoring purchases..."); break;
                default: SetText(messageLabel, "Please wait..."); break;
            }
        }

        private void Update()
        {
            if (spinner != null) spinner.Rotate(0f, 0f, -360f * Time.unscaledDeltaTime);
        }
    }
}
