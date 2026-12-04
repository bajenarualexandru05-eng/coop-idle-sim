using GoldenCoop.Core;
using GoldenCoop.Data;
using GoldenCoop.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>"Welcome back" offline earnings: claim 1x for free or 2x with an optional rewarded ad.</summary>
    public sealed class WelcomeBackPopup : UIPanel
    {
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text awayLabel;
        [SerializeField] private TMP_Text earningsLabel;
        [SerializeField] private TMP_Text detailLabel;
        [SerializeField] private Button claimButton;
        [SerializeField] private TMP_Text claimLabel;
        [SerializeField] private Button claimDoubleButton;
        [SerializeField] private TMP_Text claimDoubleLabel;

        private OfflineReport report;

        public override void Initialize(GameContext context)
        {
            base.Initialize(context);
            Listen(claimButton, () => { if (report == null) return; Session.Offline.Claim(report, 1d); Close(); });
            Listen(claimDoubleButton, () =>
            {
                if (report == null) return;
                Ctx.Monetization.WatchAdForOfflineDouble(report, ok => { if (ok) Close(); });
            });
        }

        public void Open(OfflineReport offlineReport)
        {
            report = offlineReport;
            Show();
            transform.SetAsLastSibling();
        }

        public void ClaimSilentlyAndClose()
        {
            if (report != null && !report.Claimed) Session.Offline.Claim(report, 1d, showToast: false);
            Close();
        }

        private void Close()
        {
            report = null;
            Hide();
            Ctx.Loop.RequestSave();
        }

        public override void Refresh()
        {
            if (report == null) return;
            SetText(titleLabel, "Welcome back, farmer!");
            SetText(awayLabel, $"You were away for {BigDoubleFormatter.Duration(report.ElapsedSeconds)}");
            SetText(earningsLabel, "+" + BigDoubleFormatter.Cash(report.Cash));
            string cap = report.WasCapped ? $"\nOffline time is capped at {BigDoubleFormatter.Duration(report.CapSeconds)} (upgrade it with Prestige!)" : "";
            SetText(detailLabel, $"Your farm kept running at {report.Efficiency * 100:0}% efficiency.{cap}");
            SetText(claimLabel, "Claim");

            var m = Ctx.Monetization;
            bool available = m.IsAdAvailable(AdPlacement.OfflineDouble) && !m.IsBusy;
            if (claimDoubleButton != null) claimDoubleButton.interactable = available;
            SetText(claimDoubleLabel, m.HasNoAds
                ? $"Claim x2  {BigDoubleFormatter.Cash(report.Cash * 2)}"
                : (available ? $"Watch Ad: x2  {BigDoubleFormatter.Cash(report.Cash * 2)}" : "x2 video loading..."));
        }
    }
}
