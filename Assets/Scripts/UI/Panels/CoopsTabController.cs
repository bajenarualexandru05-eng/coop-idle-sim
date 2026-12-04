using System.Collections.Generic;
using System.Linq;
using GoldenCoop.Core;
using GoldenCoop.Data;
using GoldenCoop.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>Coops & Upgrades tab: breeds/chickens, egg line stages + managers, cartons, and run upgrades.</summary>
    public sealed class CoopsTabController : UIPanel
    {
        [SerializeField] private ActionRowView rowPrefab;
        [SerializeField] private RectTransform breedList;
        [SerializeField] private RectTransform stageList;
        [SerializeField] private RectTransform cartonList;
        [SerializeField] private RectTransform upgradeList;
        [SerializeField] private Button buyAmountButton;
        [SerializeField] private TMP_Text buyAmountLabel;

        private static readonly BuyAmount[] Amounts = { BuyAmount.One, BuyAmount.Ten, BuyAmount.Hundred, BuyAmount.Max };
        private int amountIndex;

        private readonly List<(BreedDefinition def, ActionRowView row)> breedRows = new List<(BreedDefinition, ActionRowView)>();
        private readonly List<(PipelineStageDefinition def, ActionRowView row)> stageRows = new List<(PipelineStageDefinition, ActionRowView)>();
        private readonly List<(CartonDefinition def, ActionRowView row)> cartonRows = new List<(CartonDefinition, ActionRowView)>();
        private readonly List<(UpgradeDefinition def, ActionRowView row)> upgradeRows = new List<(UpgradeDefinition, ActionRowView)>();

        private BuyAmount Amount => Amounts[amountIndex];

        public override void Initialize(GameContext context)
        {
            base.Initialize(context);
            var s = context.Session;
            var db = s.Database;

            Listen(buyAmountButton, () => amountIndex = (amountIndex + 1) % Amounts.Length);

            foreach (var breed in db.breeds.Where(b => b != null))
            {
                var def = breed;
                var row = Instantiate(rowPrefab, breedList).Bind(() =>
                {
                    var bs = s.State.Run.GetBreed(def.id);
                    if (!bs.Unlocked) s.Purchases.TryUnlockCoop(def);
                    else s.Purchases.TryBuyChickens(def, Amount);
                });
                row.SetIcon(def.icon, def.coopColor);
                breedRows.Add((def, row));
            }

            foreach (var stageDef in db.stages.Where(st => st != null).OrderBy(st => st.stage))
            {
                var def = stageDef;
                var row = Instantiate(rowPrefab, stageList).Bind(
                    () => s.Purchases.TryUpgradeStage(def.stage),
                    () => s.Purchases.TryHireManager(def.stage));
                row.SetIcon(def.icon, new Color(0.75f, 0.6f, 0.45f));
                stageRows.Add((def, row));
            }

            foreach (var carton in db.CartonsByTier)
            {
                var def = carton;
                var row = Instantiate(rowPrefab, cartonList).Bind(() => s.Purchases.TryUnlockCarton(def));
                row.SetIcon(def.icon, new Color(0.85f, 0.75f, 0.55f));
                cartonRows.Add((def, row));
            }

            foreach (var upgrade in db.upgrades.Where(u => u != null))
            {
                var def = upgrade;
                var row = Instantiate(rowPrefab, upgradeList).Bind(() => s.Purchases.TryBuyUpgrade(def));
                row.SetIcon(def.icon, new Color(0.55f, 0.75f, 0.45f));
                upgradeRows.Add((def, row));
            }
        }

        public override void Refresh()
        {
            var s = Session;
            var run = s.State.Run;
            var snap = s.Snapshot;
            SetText(buyAmountLabel, Amount == BuyAmount.Max ? "Buy MAX" : $"Buy x{(int)Amount}");

            // Breeds.
            for (int i = 0; i < breedRows.Count; i++)
            {
                var (def, row) = breedRows[i];
                var bs = run.GetBreed(def.id);
                int index = s.Database.breeds.IndexOf(def);
                bool available = s.Purchases.IsCoopAvailable(def, out string lockReason);

                if (!bs.Unlocked)
                {
                    row.SetTexts(def.displayName, def.traitLabel, available ? def.description : lockReason);
                    row.SetPrimary(available ? $"Build Coop\n{BigDoubleFormatter.Cash(def.coopUnlockCost)}" : "Locked",
                        available && s.Wallet.CanAfford(def.coopUnlockCost));
                    row.SetProgress(-1f);
                    row.SetBadge(null);
                    row.SetDimmed(!available);
                    continue;
                }

                var quote = s.Purchases.QuoteChickens(def, Amount);
                int next = ProductionModel.NextMilestone(def, bs.Owned);
                int reached = ProductionModel.MilestonesReached(def, bs.Owned);
                int prev = reached > 0 ? def.milestones[reached - 1] : 0;
                var rate = index >= 0 && index < snap.BreedLayRates.Length ? snap.BreedLayRates[index] : BigDouble.Zero;

                row.SetTexts($"{def.displayName}  x{bs.Owned:N0}",
                    $"{def.traitLabel}\n{BigDoubleFormatter.Format(rate)} eggs/s  •  ${BigDoubleFormatter.Format(def.eggValue)}/egg",
                    next > 0 ? $"Next milestone: {next} (x{def.milestoneMultiplier:0.#} output)" : "All milestones reached!");
                row.SetProgress(next > 0 ? (float)(bs.Owned - prev) / (next - prev) : 1f);
                row.SetBadge(reached > 0 ? $"x{System.Math.Pow(def.milestoneMultiplier, reached):0}" : null);
                row.SetPrimary($"+{quote.Count:N0} Hens\n{BigDoubleFormatter.Cash(quote.Cost)}", s.Wallet.CanAfford(quote.Cost));
                row.SetDimmed(false);
            }

            // Egg line stages + managers.
            foreach (var (def, row) in stageRows)
            {
                int level = run.StageLevels[(int)def.stage];
                bool hasManager = s.Production.HasManager(def.stage);
                var capacity = def.stage == PipelineStage.Sell ? snap.SellCartonCapacity : (def.stage == PipelineStage.Pack ? snap.PackCapacity : snap.CollectCapacity);
                string unit = def.stage == PipelineStage.Sell ? "cartons/s" : "eggs/s";
                bool bottleneck = snap.Bottleneck == def.stage;
                row.SetTexts($"{def.displayName}  Lv {level}",
                    $"{BigDoubleFormatter.Format(capacity)} {unit} max  •  " + (hasManager ? $"{def.managerName}: 100% auto" : $"Manual: {def.idleEfficiency * 100:0}% auto"),
                    bottleneck ? "This is your bottleneck!" : null);
                row.SetBadge(bottleneck ? "!" : null);
                var cost = s.Purchases.StageUpgradeCost(def.stage);
                bool maxed = s.Purchases.IsStageMaxed(def.stage);
                row.SetPrimary(maxed ? "MAX" : $"Upgrade\n{BigDoubleFormatter.Cash(cost)}", !maxed && s.Wallet.CanAfford(cost));
                var mCost = s.Purchases.ManagerCost(def.stage);
                row.SetSecondary(hasManager ? "Hired" : $"Hire {def.managerName.Split(' ')[0]}\n{BigDoubleFormatter.Cash(mCost)}",
                    !hasManager && s.Wallet.CanAfford(mCost));
                row.SetProgress(-1f);
            }

            // Cartons.
            var active = snap.ActiveCarton;
            foreach (var (def, row) in cartonRows)
            {
                bool unlocked = s.Purchases.IsCartonUnlocked(def);
                row.SetTexts(def.displayName, $"{def.eggsPerCarton} eggs  •  x{def.valueMultiplier:0.##} value", def.description);
                row.SetBadge(active == def ? "IN USE" : null);
                row.SetPrimary(unlocked ? "Owned" : BigDoubleFormatter.Cash(def.unlockCost), !unlocked && s.Wallet.CanAfford(def.unlockCost));
                row.SetProgress(-1f);
                row.SetDimmed(unlocked && active != def);
            }

            // Run upgrades (revealed as the run progresses).
            foreach (var (def, row) in upgradeRows)
            {
                bool visible = s.Purchases.IsUpgradeVisible(def);
                if (row.gameObject.activeSelf != visible) row.gameObject.SetActive(visible);
                if (!visible) continue;
                int level = run.GetUpgradeLevel(def.id);
                bool maxed = level >= def.maxLevel;
                string effect = string.Join(", ", def.modifiers.Select(m => m.Describe()));
                row.SetTexts($"{def.displayName}  Lv {level}/{def.maxLevel}", def.description, effect + " per level");
                var cost = s.Purchases.UpgradeCost(def);
                row.SetPrimary(maxed ? "MAX" : BigDoubleFormatter.Cash(cost), !maxed && s.Wallet.CanAfford(cost));
                row.SetProgress(-1f);
                row.SetBadge(null);
            }
        }
    }
}
