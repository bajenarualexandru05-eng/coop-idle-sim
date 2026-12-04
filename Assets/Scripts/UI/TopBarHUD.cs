using GoldenCoop.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>Top bar: Cash, income/s, Gems, Grain silo, Prestige Tokens, boost timer, settings button.</summary>
    public sealed class TopBarHUD : UIPanel
    {
        [SerializeField] private TMP_Text cashLabel;
        [SerializeField] private TMP_Text incomeLabel;
        [SerializeField] private TMP_Text gemsLabel;
        [SerializeField] private TMP_Text grainLabel;
        [SerializeField] private Image grainFill;
        [SerializeField] private TMP_Text tokensLabel;
        [SerializeField] private GameObject tokensRoot;
        [SerializeField] private TMP_Text boostLabel;
        [SerializeField] private GameObject boostRoot;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button gemsButton;

        public override void Initialize(GameContext context)
        {
            base.Initialize(context);
            if (settingsButton != null) settingsButton.onClick.AddListener(() => context.UI.OpenSettings());
            if (gemsButton != null) gemsButton.onClick.AddListener(() => context.UI.Navigation.Select(3));
        }

        public override void Refresh()
        {
            var s = Session;
            var w = s.State.Wallet;
            var snap = s.Snapshot;

            SetText(cashLabel, BigDoubleFormatter.Cash(w.Cash));
            SetText(incomeLabel, BigDoubleFormatter.Cash(snap.IncomePerSecond) + "/s");
            SetText(gemsLabel, w.Gems.ToString("N0"));

            float grain01 = snap.GrainCapacity.IsPositive ? (w.Grain / snap.GrainCapacity).ToFloatClamped() : 0f;
            if (grainFill != null)
            {
                grainFill.fillAmount = grain01;
                grainFill.color = grain01 > 0.25f ? new Color(0.95f, 0.78f, 0.3f) : new Color(0.9f, 0.4f, 0.3f);
            }
            SetText(grainLabel, w.Grain.IsPositive ? $"Grain {grain01 * 100f:0}%" : "Grain empty");

            bool hasTokens = s.State.Prestige.TotalPrestigeCount > 0 || w.PrestigeTokens.IsPositive;
            if (tokensRoot != null && tokensRoot.activeSelf != hasTokens) tokensRoot.SetActive(hasTokens);
            SetText(tokensLabel, BigDoubleFormatter.Format(w.PrestigeTokens));

            bool boost = s.Boosts.IsBoostActive;
            if (boostRoot != null && boostRoot.activeSelf != boost) boostRoot.SetActive(boost);
            if (boost) SetText(boostLabel, "2x " + BigDoubleFormatter.Duration(s.Boosts.BoostSecondsRemaining));
        }
    }
}
