using GoldenCoop.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>Settings: number notation, sound toggles, save export/import, hard reset, restore purchases, debug access.</summary>
    public sealed class SettingsPopup : UIPanel
    {
        [SerializeField] private Button closeButton;
        [SerializeField] private Button notationButton;
        [SerializeField] private TMP_Text notationLabel;
        [SerializeField] private Button soundButton;
        [SerializeField] private TMP_Text soundLabel;
        [SerializeField] private Button musicButton;
        [SerializeField] private TMP_Text musicLabel;
        [SerializeField] private TMP_InputField saveStringField;
        [SerializeField] private Button exportButton;
        [SerializeField] private Button importButton;
        [SerializeField] private Button hardResetButton;
        [SerializeField] private Button restoreButton;
        [SerializeField] private Button privacyButton;
        [SerializeField] private Button debugButton;
        [SerializeField] private TMP_Text infoLabel;

        public override void Initialize(GameContext context)
        {
            base.Initialize(context);
            var settings = context.Session.State.Settings;

            Listen(closeButton, Hide);
            Listen(notationButton, () =>
            {
                settings.Notation = settings.Notation == 0 ? 1 : 0;
                BigDoubleFormatter.Notation = (NumberNotation)settings.Notation;
                context.Loop.RequestSave();
            });
            Listen(soundButton, () => { settings.SoundOn = !settings.SoundOn; context.Loop.RequestSave(); });
            Listen(musicButton, () => { settings.MusicOn = !settings.MusicOn; context.Loop.RequestSave(); });

            Listen(exportButton, () =>
            {
                string exported = context.Bootstrapper.ExportSave();
                if (saveStringField != null) saveStringField.text = exported;
                GUIUtility.systemCopyBuffer = exported;
                context.Session.Events.RaiseToast("Save copied to clipboard. Keep it somewhere safe!", ToastKind.Success);
            });

            Listen(importButton, () =>
            {
                string text = saveStringField != null && !string.IsNullOrWhiteSpace(saveStringField.text) ? saveStringField.text : GUIUtility.systemCopyBuffer;
                context.UI.Confirm.Open("Import Save?", "This replaces your current farm with the imported one. This cannot be undone.", "Import", () =>
                {
                    if (!context.Bootstrapper.TryImportSave(text, out string error))
                        context.Session.Events.RaiseToast(error, ToastKind.Warning);
                    else Hide();
                });
            });

            Listen(hardResetButton, () =>
                context.UI.Confirm.Open("Hard Reset?", "Erase ALL progress, including Prestige and Ascension? Purchases can be recovered with Restore Purchases.", "Continue", () =>
                    context.UI.Confirm.Open("Are you absolutely sure?", "Your farm will be gone forever.", "Erase Everything", () =>
                    {
                        context.Bootstrapper.HardReset();
                        Hide();
                    })));

            Listen(restoreButton, () => context.Monetization.RestorePurchases());
            Listen(privacyButton, () => context.Monetization.ShowPrivacyOptions());
            Listen(debugButton, () => { Hide(); context.UI.OpenDebug(); });
            if (debugButton != null) debugButton.gameObject.SetActive(context.IsDevBuild);
        }

        public override void Show()
        {
            base.Show();
            transform.SetAsLastSibling();
        }

        public override void Refresh()
        {
            var st = Session.State.Settings;
            SetText(notationLabel, st.Notation == 0 ? "Numbers: 1.20M" : "Numbers: 1.20e6");
            SetText(soundLabel, st.SoundOn ? "Sound: On" : "Sound: Off");
            SetText(musicLabel, st.MusicOn ? "Music: On" : "Music: Off");
            // Required by GDPR-style consent rules wherever the ad network says so; hidden elsewhere.
            bool privacy = Ctx.Monetization.IsPrivacyOptionsRequired;
            if (privacyButton != null && privacyButton.gameObject.activeSelf != privacy) privacyButton.gameObject.SetActive(privacy);
            var stats = Session.State.Stats;
            SetText(infoLabel,
                $"Golden Coop Idle v{Application.version}\n" +
                $"Play time {BigDoubleFormatter.Duration(stats.TotalPlaySeconds)}  •  Lifetime cash {BigDoubleFormatter.Cash(stats.LifetimeCash)}\n" +
                $"Prestiges {Session.State.Prestige.TotalPrestigeCount}  •  Ascensions {Session.State.Ascension.AscensionCount}  •  Orders {stats.OrdersCompleted}");
        }
    }
}
