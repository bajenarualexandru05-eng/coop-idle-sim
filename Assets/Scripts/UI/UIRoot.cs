using GoldenCoop.Core;
using GoldenCoop.Progression;
using UnityEngine;

namespace GoldenCoop.UI
{
    /// <summary>
    /// Owns every panel, wires game events to toasts/popups, and refreshes visible panels at a fixed rate
    /// (UI never polls faster than needed; the simulation runs independently in SimulationLoop).
    /// </summary>
    public sealed class UIRoot : MonoBehaviour
    {
        [Header("Always visible")]
        [SerializeField] private TopBarHUD hud;
        [SerializeField] private BottomNavigation navigation;

        [Header("Tabs (order matches the bottom navigation)")]
        [SerializeField] private FarmTabController farmTab;
        [SerializeField] private CoopsTabController coopsTab;
        [SerializeField] private PrestigeTabController prestigeTab;
        [SerializeField] private ShopTabController shopTab;

        [Header("Overlays")]
        [SerializeField] private WelcomeBackPopup welcomeBack;
        [SerializeField] private ConfirmDialog confirmDialog;
        [SerializeField] private SettingsPopup settings;
        [SerializeField] private DebugPanel debugPanel;
        [SerializeField] private ToastView toast;
        [SerializeField] private BusyOverlay busyOverlay;

        [SerializeField, Tooltip("Seconds between UI refreshes.")] private float refreshInterval = 0.2f;

        private GameContext ctx;
        private float refreshTimer;
        private UIPanel[] tabs;

        public ConfirmDialog Confirm => confirmDialog;
        public SettingsPopup Settings => settings;
        public DebugPanel Debug => debugPanel;
        public BottomNavigation Navigation => navigation;

        public void Initialize(GameContext context)
        {
            ctx = context;
            tabs = new UIPanel[] { farmTab, coopsTab, prestigeTab, shopTab };

            foreach (var panel in new UIPanel[] { hud, farmTab, coopsTab, prestigeTab, shopTab, welcomeBack, confirmDialog, settings, debugPanel, busyOverlay })
                if (panel != null) panel.Initialize(context);

            if (navigation != null) navigation.Initialize(context, tabs);
            if (welcomeBack != null) welcomeBack.Hide();
            if (confirmDialog != null) confirmDialog.Hide();
            if (settings != null) settings.Hide();
            if (debugPanel != null) debugPanel.Hide();

            var events = context.Session.Events;
            events.Toast += (message, kind) => { if (toast != null) toast.Show(message, kind); };
            events.MilestoneReached += message => { if (toast != null) toast.Show(message, ToastKind.Success); };
            events.Prestiged += _ => { if (navigation != null) navigation.Select(0); context.Loop.SaveNow(); };
            events.Ascended += _ => { if (navigation != null) navigation.Select(0); context.Loop.SaveNow(); };

            RefreshAll();
        }

        public void ShowWelcomeBack(OfflineReport report)
        {
            if (welcomeBack != null) welcomeBack.Open(report);
            else ctx.Session.Offline.Claim(report, 1d);
        }

        public void OpenSettings() { if (settings != null) settings.Show(); }
        public void OpenDebug() { if (ctx != null && ctx.IsDevBuild && debugPanel != null) debugPanel.Show(); }

        private void Update()
        {
            if (ctx == null) return;
            refreshTimer += Time.unscaledDeltaTime;
            if (refreshTimer < refreshInterval) return;
            refreshTimer = 0f;
            RefreshAll();
        }

        private void RefreshAll()
        {
            if (hud != null) hud.Refresh();
            if (navigation != null) navigation.RefreshBadges();
            foreach (var tab in tabs) if (tab != null && tab.IsVisible) tab.Refresh();
            foreach (var popup in new UIPanel[] { welcomeBack, settings, debugPanel })
                if (popup != null && popup.IsVisible) popup.Refresh();
            if (busyOverlay != null) busyOverlay.Refresh(); // also decides its own visibility
        }

        private void OnApplicationPause(bool paused)
        {
            // Never lose offline earnings if the player backgrounds the app with the popup open.
            if (paused && welcomeBack != null && welcomeBack.IsVisible) welcomeBack.ClaimSilentlyAndClose();
        }
    }
}
