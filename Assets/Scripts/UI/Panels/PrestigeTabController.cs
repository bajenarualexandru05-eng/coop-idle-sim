using System.Collections.Generic;
using System.Linq;
using GoldenCoop.Core;
using GoldenCoop.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>
    /// Prestige & Ascend tab: live reward previews with the exact formulas, reset buttons (with
    /// confirmation listing what is kept and what is lost), estates, Prestige upgrades and Ascension perks.
    /// </summary>
    public sealed class PrestigeTabController : UIPanel
    {
        [SerializeField] private ActionRowView rowPrefab;

        [Header("Prestige")]
        [SerializeField] private TMP_Text tokensBalanceLabel;
        [SerializeField] private TMP_Text prestigeSummaryLabel;
        [SerializeField] private TMP_Text prestigeFormulaLabel;
        [SerializeField] private Image prestigeProgressFill;
        [SerializeField] private Button prestigeButton;
        [SerializeField] private TMP_Text prestigeButtonLabel;
        [SerializeField] private RectTransform estateList;
        [SerializeField] private RectTransform prestigeUpgradeList;

        [Header("Ascension")]
        [SerializeField] private GameObject ascensionLockedRoot;
        [SerializeField] private TMP_Text ascensionLockedLabel;
        [SerializeField] private GameObject ascensionContentRoot;
        [SerializeField] private TMP_Text shardsBalanceLabel;
        [SerializeField] private TMP_Text ascensionSummaryLabel;
        [SerializeField] private TMP_Text ascensionFormulaLabel;
        [SerializeField] private Image ascensionProgressFill;
        [SerializeField] private Button ascendButton;
        [SerializeField] private TMP_Text ascendButtonLabel;
        [SerializeField] private RectTransform perkList;

        private readonly List<(EstateDefinition def, ActionRowView row)> estateRows = new List<(EstateDefinition, ActionRowView)>();
        private readonly List<(PrestigeUpgradeDefinition def, ActionRowView row)> upgradeRows = new List<(PrestigeUpgradeDefinition, ActionRowView)>();
        private readonly List<(AscensionPerkDefinition def, ActionRowView row)> perkRows = new List<(AscensionPerkDefinition, ActionRowView)>();

        public override void Initialize(GameContext context)
        {
            base.Initialize(context);
            var s = context.Session;
            var db = s.Database;

            Listen(prestigeButton, ConfirmPrestige);
            Listen(ascendButton, ConfirmAscend);

            foreach (var estate in db.estates.Where(e => e != null))
            {
                var def = estate;
                var row = Instantiate(rowPrefab, estateList).Bind(() => s.Progression.TryBuyEstate(def));
                row.SetIcon(def.icon, def.themeColor);
                estateRows.Add((def, row));
            }
            foreach (var upgrade in db.prestigeUpgrades.Where(u => u != null))
            {
                var def = upgrade;
                var row = Instantiate(rowPrefab, prestigeUpgradeList).Bind(() => s.Progression.TryBuyPrestigeUpgrade(def));
                row.SetIcon(def.icon, new Color(0.95f, 0.75f, 0.3f));
                upgradeRows.Add((def, row));
            }
            foreach (var perk in db.ascensionPerks.Where(p => p != null))
            {
                var def = perk;
                var row = Instantiate(rowPrefab, perkList).Bind(() => s.Progression.TryBuyPerk(def));
                row.SetIcon(def.icon, new Color(0.6f, 0.5f, 0.9f));
                perkRows.Add((def, row));
            }
        }

        public override void Refresh()
        {
            var s = Session;
            var p = s.Progression;
            var b = s.Database.balance;
            var w = s.State.Wallet;

            // ---------------- Prestige card
            SetText(tokensBalanceLabel, $"{BigDoubleFormatter.Format(w.PrestigeTokens)} Prestige Tokens");
            if (prestigeProgressFill != null) prestigeProgressFill.fillAmount = (float)p.PrestigeProgress;

            string summary;
            if (p.CanPrestige)
            {
                summary = $"Relocate now for <b>+{BigDoubleFormatter.Format(p.PreviewTokens)} Prestige Tokens</b>\n" +
                          $"All Income after relocating: x{BigDoubleFormatter.Format(p.PreviewIncomeMultiplierAfterPrestige())} more\n" +
                          $"Next token at {BigDoubleFormatter.Cash(p.RunCashForNextToken())} run earnings";
            }
            else
            {
                summary = $"Earn {BigDoubleFormatter.Cash(p.PrestigeThreshold)} this run to relocate ({p.PrestigeProgress * 100:0}%)\n" +
                          $"This run: {BigDoubleFormatter.Cash(s.State.Run.CashEarned)} earned in {BigDoubleFormatter.Duration(s.State.Run.RunSeconds)}";
            }
            summary += $"\nCurrent token bonus: +{BigDoubleFormatter.Format(s.State.Prestige.LifetimeTokens * b.incomeBonusPerLifetimeToken * 100)}% All Income";
            SetText(prestigeSummaryLabel, summary);
            SetText(prestigeFormulaLabel,
                $"Tokens = floor({b.prestigeTokenScale:0.##} x (run earnings / {BigDoubleFormatter.Cash(b.prestigeThreshold)})^{b.prestigeTokenExponent:0.##})\n" +
                $"Each token ever earned: +{b.incomeBonusPerLifetimeToken * 100:0.#}% All Income (spending keeps the bonus)\n" +
                "Resets: Cash, Grain, coops, chickens, stages, run upgrades.  Keeps: Gems, tokens, estates, Prestige upgrades.");
            if (prestigeButton != null) prestigeButton.interactable = p.CanPrestige;
            SetText(prestigeButtonLabel, p.CanPrestige ? $"Relocate (+{BigDoubleFormatter.Format(p.PreviewTokens)})" : "Not yet");

            foreach (var (def, row) in estateRows)
            {
                bool owned = p.IsEstateOwned(def);
                bool available = p.IsEstateAvailable(def);
                string effect = string.Join(", ", def.modifiers.Select(m => m.Describe()));
                row.SetTexts(def.displayName, def.description, effect);
                row.SetBadge(owned ? "OWNED" : null);
                row.SetPrimary(owned ? "Owned" : (available ? $"{BigDoubleFormatter.Format(def.tokenCost)} Tokens" : "Locked"),
                    !owned && available && w.PrestigeTokens >= def.tokenCost);
                row.SetProgress(-1f);
                row.SetDimmed(!available && !owned);
            }

            foreach (var (def, row) in upgradeRows)
            {
                bool visible = p.IsPrestigeUpgradeVisible(def);
                if (row.gameObject.activeSelf != visible) row.gameObject.SetActive(visible);
                if (!visible) continue;
                int level = s.State.Prestige.GetUpgradeLevel(def.id);
                bool maxed = level >= def.maxLevel;
                var cost = p.PrestigeUpgradeCost(def);
                string effect = string.Join(", ", def.modifiers.Select(m => m.Describe()));
                row.SetTexts($"{def.displayName}  Lv {level}/{def.maxLevel}", def.description, effect + " per level");
                row.SetPrimary(maxed ? "MAX" : $"{BigDoubleFormatter.Format(cost)} Tokens", !maxed && w.PrestigeTokens >= cost);
                row.SetProgress(-1f);
                row.SetBadge(null);
            }

            // ---------------- Ascension card
            bool unlocked = p.IsAscensionUnlocked;
            if (ascensionLockedRoot != null && ascensionLockedRoot.activeSelf == unlocked) ascensionLockedRoot.SetActive(!unlocked);
            if (ascensionContentRoot != null && ascensionContentRoot.activeSelf != unlocked) ascensionContentRoot.SetActive(unlocked);
            if (!unlocked)
            {
                SetText(ascensionLockedLabel,
                    $"Ancient Coop Ascension unlocks after {b.ascensionRequiredPrestiges} Prestiges " +
                    $"({s.State.Prestige.TotalPrestigeCount}/{b.ascensionRequiredPrestiges}).\n" +
                    "Ascending trades your Prestige layer for Ascension Shards and game-changing perks.");
                return;
            }

            SetText(shardsBalanceLabel, $"{BigDoubleFormatter.Format(w.AscensionShards)} Ascension Shards");
            if (ascensionProgressFill != null) ascensionProgressFill.fillAmount = (float)p.AscensionProgress;
            SetText(ascensionSummaryLabel, p.CanAscend
                ? $"Ascend now for <b>+{BigDoubleFormatter.Format(p.PreviewShards)} Ascension Shards</b>"
                : $"Requires {b.ascensionRequiredPrestiges} Prestiges this Ascension ({s.State.Prestige.PrestigeCount}) and " +
                  $"{BigDoubleFormatter.Format(b.ascensionTokenThreshold)} tokens earned ({BigDoubleFormatter.Format(s.State.Prestige.LifetimeTokens)})");
            SetText(ascensionFormulaLabel,
                $"Shards = floor({b.shardScale:0.##} x (tokens earned this Ascension / {BigDoubleFormatter.Format(b.ascensionTokenThreshold)})^{b.shardExponent:0.##})\n" +
                $"Each lifetime shard: +{b.incomeBonusPerLifetimeShard * 100:0}% All Income forever (currently x{BigDoubleFormatter.Format(s.Stats.ShardIncomeMultiplier)})\n" +
                "Resets: everything a Prestige resets, plus Prestige Tokens, estates and Prestige upgrades. Keeps: Gems, shards, perks.");
            if (ascendButton != null) ascendButton.interactable = p.CanAscend;
            SetText(ascendButtonLabel, p.CanAscend ? $"Ascend (+{BigDoubleFormatter.Format(p.PreviewShards)})" : "Not yet");

            foreach (var (def, row) in perkRows)
            {
                int level = s.State.Ascension.GetPerkLevel(def.id);
                bool maxed = level >= def.maxLevel;
                var cost = p.PerkCost(def);
                row.SetTexts(def.maxLevel > 1 ? $"{def.displayName}  Lv {level}/{def.maxLevel}" : def.displayName, def.description);
                row.SetBadge(maxed && def.maxLevel == 1 ? "ACTIVE" : null);
                row.SetPrimary(maxed ? (def.maxLevel == 1 ? "Owned" : "MAX") : $"{BigDoubleFormatter.Format(cost)} Shards", !maxed && w.AscensionShards >= cost);
                row.SetProgress(-1f);
            }
        }

        private void ConfirmPrestige()
        {
            var p = Session.Progression;
            if (!p.CanPrestige) return;
            Ctx.UI.Confirm.Open("Relocate to a New Estate?",
                $"You will receive <b>{BigDoubleFormatter.Format(p.PreviewTokens)} Prestige Tokens</b> and +{Session.Database.balance.gemsPerPrestige} Gems.\n\n" +
                "Your Cash, Grain, coops, chickens, egg line and run upgrades will reset.\n" +
                "Gems, tokens, estates and Prestige upgrades are kept.",
                "Relocate!", () => p.TryPrestige());
        }

        private void ConfirmAscend()
        {
            var p = Session.Progression;
            if (!p.CanAscend) return;
            Ctx.UI.Confirm.Open("Ancient Coop Ascension?",
                $"You will receive <b>{BigDoubleFormatter.Format(p.PreviewShards)} Ascension Shards</b> and +{Session.Database.balance.gemsPerAscension} Gems.\n\n" +
                "This resets everything a Prestige does, PLUS your Prestige Tokens, estates and Prestige upgrades.\n" +
                "Gems, shards and Ascension perks are kept forever.",
                "Ascend!", () => p.TryAscend());
        }
    }
}
