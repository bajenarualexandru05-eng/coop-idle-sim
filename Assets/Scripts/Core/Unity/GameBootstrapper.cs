using System;
using System.Collections.Generic;
using System.Linq;
using GoldenCoop.Data;
using GoldenCoop.Monetization;
using GoldenCoop.Persistence;
using GoldenCoop.Progression;
using GoldenCoop.UI;
using UnityEngine;

namespace GoldenCoop.Core
{
    /// <summary>
    /// Scene entry point / composition root. Put it on a "Game" GameObject together with SimulationLoop.
    /// Order: load data -> load or create save -> compute offline progress -> monetization -> UI.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [Header("Data")]
        [Tooltip("Leave empty to use the built-in tuned defaults (DefaultGameContent).")]
        [SerializeField] private GameDatabase database;

        [Header("Scene")]
        [SerializeField] private SimulationLoop simulationLoop;
        [SerializeField] private UIRoot uiRoot;

        [Header("Monetization")]
        [Tooltip("Use the mock service in development builds too (always used in the Editor).")]
        [SerializeField] private bool useMockInDevelopmentBuilds = true;
        [Tooltip("Force the mock even in release builds (e.g. for store screenshots). Never ship with this on.")]
        [SerializeField] private bool forceMockMonetization;
        [SerializeField] private MockMonetizationSettings mockSettings = new MockMonetizationSettings();
        [Tooltip("Real SDK settings: AdMob rewarded ad units, consent testing, store timeouts. See Docs/MONETIZATION_SETUP.md.")]
        [SerializeField] private ProductionMonetizationSettings productionSettings = new ProductionMonetizationSettings();

        [Header("Mobile")]
        [SerializeField] private int targetFrameRate = 60;

        public GameContext Context { get; private set; }

        private void Awake()
        {
            Application.targetFrameRate = targetFrameRate;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
#if ENABLE_LEGACY_INPUT_MANAGER
            Input.multiTouchEnabled = false; // one finger = one tap; avoids double-collect exploits
#endif
            if (simulationLoop == null) simulationLoop = GetComponent<SimulationLoop>();
            if (uiRoot == null) uiRoot = FindFirstObjectByType<UIRoot>();

            var db = database != null ? database : DefaultGameContent.Create();
            var problems = db.Validate();
            foreach (var p in problems) Debug.LogError("[GoldenCoop] GameDatabase: " + p);
            db.BuildLookup();

            var clock = new GameClock();
            var saves = new SaveSystem(Application.persistentDataPath, new UnityJsonSerializer(), clock, Application.version);

            GameSession session;
            OfflineReport offline = null;
            if (saves.TryLoad(out var state, out var source))
            {
                if (source == LoadSource.Backup) Debug.LogWarning("[GoldenCoop] Primary save was unreadable; loaded the backup.");
                session = GameSession.FromState(db, state, clock);
                offline = session.Offline.Calculate(state.Stats.LastSaveUnixMs, clock.UnixMilliseconds);
            }
            else
            {
                session = GameSession.CreateNew(db, clock);
            }
            BigDoubleFormatter.Notation = (NumberNotation)session.State.Settings.Notation;

            Context = new GameContext
            {
                Session = session,
                Saves = saves,
                Loop = simulationLoop,
                Bootstrapper = this,
                Clock = clock,
                UI = uiRoot,
            };

            CreateMonetization(Context);
            simulationLoop.Initialize(Context);
            simulationLoop.ResumedWithOfflineProgress += ShowOffline;

            if (uiRoot != null) uiRoot.Initialize(Context);
            else Debug.LogError("[GoldenCoop] No UIRoot in the scene. Run 'Golden Coop > Build Main Scene' to generate one.");

            Context.Monetization.Initialize();

            if (offline != null) ShowOffline(offline);
            simulationLoop.SaveNow();
        }

        private void CreateMonetization(GameContext ctx)
        {
            var db = ctx.Session.Database;
            bool useMock = Application.isEditor || forceMockMonetization || (Debug.isDebugBuild && useMockInDevelopmentBuilds);

            Func<string, bool> isConsumable = id =>
            {
                var def = db.shopProducts.FirstOrDefault(p => p != null && p.storeProductId == id);
                return def == null || def.IsConsumable;
            };

            IMonetizationService service;
            if (useMock)
            {
                var prices = new Dictionary<string, string>();
                foreach (var p in db.shopProducts.Where(p => p != null)) prices[p.storeProductId] = p.fallbackPriceLabel;
                var mock = new MockMonetizationService(mockSettings, isConsumable, prices);
                ctx.MockMonetization = mock;
                service = mock;
            }
            else
            {
                service = new UnityMonetizationService(productionSettings, Debug.isDebugBuild, isConsumable);
            }

            // Purchases save synchronously before the store is told to confirm them.
            ctx.Monetization = new MonetizationManager(ctx.Session, service, MainThreadQueue.Enqueue, () => simulationLoop.SaveNow());
            Debug.Log($"[GoldenCoop] Monetization provider: {service.ProviderName}");
        }

        private void ShowOffline(OfflineReport report)
        {
            var b = Context.Session.Database.balance;
            if (report.CreditedSeconds <= 0) return;
            if (report.ElapsedSeconds < b.minOfflineSecondsForPopup || uiRoot == null)
            {
                Context.Session.Offline.Claim(report, 1d, showToast: false);
                return;
            }
            uiRoot.ShowWelcomeBack(report);
        }

        // ------------------------------------------------------------------ settings actions

        public void HardReset()
        {
            Context.Saves.DeleteAll();
            Context.Session.ResetToNewGame();
            BigDoubleFormatter.Notation = NumberNotation.Idle;
            simulationLoop.SaveNow();
            Context.Session.Events.RaiseToast("Your farm has been reset. Welcome to a fresh start!", ToastKind.Info);
        }

        public bool TryImportSave(string exported, out string error)
        {
            if (!Context.Saves.TryImport(exported, out var state, out error)) return false;
            Context.Session.ReplaceState(state);
            BigDoubleFormatter.Notation = (NumberNotation)state.Settings.Notation;
            simulationLoop.SaveNow();
            Context.Session.Events.RaiseToast("Save imported!", ToastKind.Success);
            return true;
        }

        public string ExportSave() => Context.Saves.Export(Context.Session.State);
    }
}
