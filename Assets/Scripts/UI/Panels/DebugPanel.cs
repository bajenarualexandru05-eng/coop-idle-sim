using GoldenCoop.Core;
using GoldenCoop.Monetization;
using GoldenCoop.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>
    /// Developer tools (Editor and development builds only): fast-forward time to test the
    /// 20-30 minute Prestige curve, simulate ad/IAP outcomes, fake time away, grant currencies, run the pacing bot.
    /// </summary>
    public sealed class DebugPanel : UIPanel
    {
        [SerializeField] private Button closeButton;
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private Button ff5mButton;
        [SerializeField] private Button ff15mButton;
        [SerializeField] private Button ff1hButton;
        [SerializeField] private Button timeScaleButton;
        [SerializeField] private TMP_Text timeScaleLabel;
        [SerializeField] private Button awayButton;
        [SerializeField] private Button adOutcomeButton;
        [SerializeField] private TMP_Text adOutcomeLabel;
        [SerializeField] private Button purchaseOutcomeButton;
        [SerializeField] private TMP_Text purchaseOutcomeLabel;
        [SerializeField] private Button grantOwnershipButton;
        [SerializeField] private Button cashButton;
        [SerializeField] private Button gemsButton;
        [SerializeField] private Button tokensButton;
        [SerializeField] private Button shardsButton;
        [SerializeField] private Button saveButton;
        [SerializeField] private Button pacingButton;

        private static readonly float[] TimeScales = { 1f, 2f, 5f, 10f, 30f };
        private int timeScaleIndex;

        public override void Initialize(GameContext context)
        {
            base.Initialize(context);
            var s = context.Session;
            var mock = context.MockMonetization;

            Listen(closeButton, Hide);
            Listen(ff5mButton, () => context.Loop.FastForward(5 * 60));
            Listen(ff15mButton, () => context.Loop.FastForward(15 * 60));
            Listen(ff1hButton, () => context.Loop.FastForward(60 * 60));
            Listen(timeScaleButton, () =>
            {
                timeScaleIndex = (timeScaleIndex + 1) % TimeScales.Length;
                context.Loop.TimeScale = TimeScales[timeScaleIndex];
            });
            Listen(awayButton, () => { Hide(); context.Loop.SimulateTimeAway(2 * 3600); });

            Listen(adOutcomeButton, () =>
            {
                if (mock == null) return;
                mock.Settings.adOutcome = (MockAdOutcome)(((int)mock.Settings.adOutcome + 1) % 5);
            });
            Listen(purchaseOutcomeButton, () =>
            {
                if (mock == null) return;
                mock.Settings.purchaseOutcome = (MockPurchaseOutcome)(((int)mock.Settings.purchaseOutcome + 1) % 4);
            });
            Listen(grantOwnershipButton, () =>
            {
                if (mock == null) return;
                foreach (var p in s.Database.shopProducts)
                    if (p != null && !p.IsConsumable) mock.DebugGrantOwnership(p.storeProductId);
                s.Events.RaiseToast("Mock store account now owns all non-consumables. Try Restore Purchases.", ToastKind.Info);
            });

            Listen(cashButton, () => s.Wallet.EarnCash(BigDouble.Max(1000d, s.State.Wallet.Cash * 9d)));
            Listen(gemsButton, () => s.Wallet.AddGems(100, "debug"));
            Listen(tokensButton, () => { s.State.Wallet.PrestigeTokens += 25; s.State.Prestige.LifetimeTokens += 25; s.Events.RaiseStatsInvalidated(); });
            Listen(shardsButton, () => { s.State.Wallet.AscensionShards += 5; s.State.Ascension.LifetimeShards += 5; s.Events.RaiseStatsInvalidated(); });
            Listen(saveButton, () => { context.Loop.SaveNow(); s.Events.RaiseToast("Saved to " + context.Saves.PrimaryPath, ToastKind.Info); });
            Listen(pacingButton, () =>
            {
                var sim = new PacingSimulator(s.Database);
                foreach (PlayerProfile profile in System.Enum.GetValues(typeof(PlayerProfile)))
                    Debug.Log(sim.Run(profile).ToString());
                s.Events.RaiseToast("Pacing report written to the Console.", ToastKind.Info);
            });
        }

        public override void Show()
        {
            if (Ctx != null && !Ctx.IsDevBuild) return;
            base.Show();
            transform.SetAsLastSibling();
        }

        public override void Refresh()
        {
            var s = Session;
            var mock = Ctx.MockMonetization;
            SetText(timeScaleLabel, $"Speed x{Ctx.Loop.TimeScale:0}");
            SetText(adOutcomeLabel, mock != null ? $"Ads: {mock.Settings.adOutcome}" : "Ads: real SDK");
            SetText(purchaseOutcomeLabel, mock != null ? $"IAP: {mock.Settings.purchaseOutcome}" : "IAP: real SDK");
            SetText(statusLabel,
                $"Run time {BigDoubleFormatter.Duration(s.State.Run.RunSeconds)}  •  Prestige {s.Progression.PrestigeProgress * 100:0.0}%\n" +
                $"Income {BigDoubleFormatter.Cash(s.Snapshot.IncomePerSecond)}/s  •  Bottleneck {(s.Snapshot.Bottleneck?.ToString() ?? "Laying")}\n" +
                $"Provider {Ctx.Monetization.Service.ProviderName}  •  Busy {Ctx.Monetization.BusyState}");
        }
    }
}
