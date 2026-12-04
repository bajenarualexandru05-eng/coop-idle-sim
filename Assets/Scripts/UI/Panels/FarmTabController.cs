using System.Collections.Generic;
using GoldenCoop.Core;
using GoldenCoop.Data;
using GoldenCoop.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>
    /// Farm tab: the coop yard, the egg pipeline (Nests -> Tray -> Cartons -> Stall) with tap buttons,
    /// grain silo, 2x boost, customer orders, and the progress bar toward the next Prestige.
    /// </summary>
    public sealed class FarmTabController : UIPanel
    {
        [Header("Header")]
        [SerializeField] private TMP_Text estateLabel;
        [SerializeField] private TMP_Text prestigeProgressLabel;
        [SerializeField] private Image prestigeProgressFill;
        [SerializeField] private Button prestigeShortcutButton;

        [Header("Coop yard")]
        [SerializeField] private CoopBadgeView coopBadgePrefab;
        [SerializeField] private RectTransform coopBadgeRoot;
        [SerializeField] private Button tapCoopButton;
        [SerializeField] private TMP_Text layRateLabel;

        [Header("Pipeline")]
        [SerializeField] private TMP_Text nestsLabel;
        [SerializeField] private Image nestsFill;
        [SerializeField] private TMP_Text trayLabel;
        [SerializeField] private TMP_Text cartonsLabel;
        [SerializeField] private Button collectButton;
        [SerializeField] private TMP_Text collectLabel;
        [SerializeField] private Button packButton;
        [SerializeField] private TMP_Text packLabel;
        [SerializeField] private Button sellButton;
        [SerializeField] private TMP_Text sellLabel;
        [SerializeField] private TMP_Text bottleneckLabel;

        [Header("Grain & boost")]
        [SerializeField] private Button buyGrainButton;
        [SerializeField] private TMP_Text buyGrainLabel;
        [SerializeField] private Button grainAdButton;
        [SerializeField] private TMP_Text grainAdLabel;
        [SerializeField] private Button boostAdButton;
        [SerializeField] private TMP_Text boostAdLabel;

        [Header("Orders")]
        [SerializeField] private OrderCardView[] orderCards = new OrderCardView[3];
        [SerializeField] private TMP_Text noOrdersLabel;

        [Header("Feedback")]
        [SerializeField] private FloatingText floatingTextPrefab;
        [SerializeField] private RectTransform floatingRoot;

        private readonly List<CoopBadgeView> badges = new List<CoopBadgeView>();
        private readonly List<FloatingText> floatingPool = new List<FloatingText>();

        public override void Initialize(GameContext context)
        {
            base.Initialize(context);
            var s = context.Session;

            if (coopBadgePrefab != null && coopBadgeRoot != null)
                foreach (var _ in s.Database.breeds) badges.Add(Instantiate(coopBadgePrefab, coopBadgeRoot));

            Listen(tapCoopButton, () =>
            {
                var eggs = s.Pipeline.TapCoop();
                if (eggs.IsPositive) Float("+" + BigDoubleFormatter.Format(eggs) + " eggs", tapCoopButton.transform, new Color(1f, 0.95f, 0.8f));
            });
            Listen(collectButton, () => s.Pipeline.TapStage(PipelineStage.Collect));
            Listen(packButton, () => s.Pipeline.TapStage(PipelineStage.Pack));
            Listen(sellButton, () =>
            {
                var before = s.State.Wallet.Cash;
                s.Pipeline.TapStage(PipelineStage.Sell);
                var earned = s.State.Wallet.Cash - before;
                if (earned.IsPositive) Float("+" + BigDoubleFormatter.Cash(earned), sellButton.transform, new Color(1f, 0.85f, 0.3f));
            });

            Listen(buyGrainButton, () =>
            {
                if (!s.Purchases.TryBuyGrain()) s.Events.RaiseToast("Not enough cash for grain (it regrows on its own too).", ToastKind.Info);
            });
            Listen(grainAdButton, () => context.Monetization.WatchAdForGrainRefill());
            Listen(boostAdButton, () => context.Monetization.WatchAdForProductionBoost());
            Listen(prestigeShortcutButton, () => context.UI.Navigation.Select(2));

            for (int i = 0; i < orderCards.Length; i++)
            {
                int index = i;
                if (orderCards[i] == null) continue;
                orderCards[i].Bind(
                    () => { var o = OrderAt(index); if (o != null) s.Orders.TryDeliver(o); },
                    () => { var o = OrderAt(index); if (o != null) context.Monetization.WatchAdForOrderRush(o); });
            }
        }

        private OrderState OrderAt(int index)
        {
            var orders = Session.State.Run.Orders;
            return index < orders.Count ? orders[index] : null;
        }

        public override void Refresh()
        {
            var s = Session;
            var snap = s.Snapshot;
            var run = s.State.Run;
            var db = s.Database;

            // Header: estate + prestige progress.
            SetText(estateLabel, CurrentEstateName());
            float progress = (float)s.Progression.PrestigeProgress;
            if (prestigeProgressFill != null) prestigeProgressFill.fillAmount = progress;
            SetText(prestigeProgressLabel, s.Progression.CanPrestige
                ? $"Ready to relocate! +{BigDoubleFormatter.Format(s.Progression.PreviewTokens)} Prestige Tokens"
                : $"Next estate: {progress * 100f:0}% ({BigDoubleFormatter.Cash(run.CashEarned)} / {BigDoubleFormatter.Cash(s.Progression.PrestigeThreshold)})");

            // Coop yard.
            for (int i = 0; i < badges.Count && i < db.breeds.Count; i++)
            {
                var def = db.breeds[i];
                var bs = run.GetBreed(def.id);
                badges[i].gameObject.SetActive(bs.Unlocked || s.Purchases.IsCoopAvailable(def, out _));
                badges[i].Render(def.displayName, bs.Unlocked ? bs.Owned.ToString("N0") : "Locked", def.coopColor, bs.Unlocked, bs.Owned > 0 && !s.Pipeline.NestsFull);
            }
            string fed = snap.WellFed ? " (Well-Fed)" : " (hungry: buy grain!)";
            SetText(layRateLabel, $"{BigDoubleFormatter.Format(snap.LayRate)} eggs/s{fed}");

            // Pipeline buffers.
            float nest01 = snap.NestCapacity.IsPositive ? (run.Nests.Count / snap.NestCapacity).ToFloatClamped() : 0f;
            if (nestsFill != null) nestsFill.fillAmount = nest01;
            SetText(nestsLabel, s.Pipeline.NestsFull ? "Nests FULL - collect!" : $"Nests: {BigDoubleFormatter.Format(BigDouble.Floor(run.Nests.Count))}");
            SetText(trayLabel, $"Tray: {BigDoubleFormatter.Format(BigDouble.Floor(run.Tray.Count))} eggs");
            SetText(cartonsLabel, $"{(snap.ActiveCarton != null ? snap.ActiveCarton.displayName : "Cartons")}: {BigDoubleFormatter.Format(BigDouble.Floor(run.Cartons.Count))}");

            SetText(collectLabel, StageButtonText("Collect", PipelineStage.Collect, snap.CollectRate));
            SetText(packLabel, StageButtonText("Pack", PipelineStage.Pack, snap.PackRate));
            SetText(sellLabel, StageButtonText("Sell", PipelineStage.Sell, snap.SellEggRate));

            SetText(bottleneckLabel, snap.Bottleneck.HasValue
                ? $"Bottleneck: {StatNames.StageName(snap.Bottleneck.Value)} - tap it or upgrade it in Coops"
                : "Pipeline flowing smoothly - add more chickens!");

            // Grain & boost.
            var grainCost = s.Purchases.GrainFillCost();
            if (buyGrainButton != null) buyGrainButton.interactable = grainCost.IsPositive && s.Wallet.CanAfford(grainCost);
            SetText(buyGrainLabel, grainCost.IsPositive ? $"Fill Silo {BigDoubleFormatter.Cash(grainCost)}" : "Silo Full");

            bool grainAdVisible = s.Boosts.IsGrainLow;
            if (grainAdButton != null)
            {
                if (grainAdButton.gameObject.activeSelf != grainAdVisible) grainAdButton.gameObject.SetActive(grainAdVisible);
                grainAdButton.interactable = s.Boosts.IsUtilityAdReady && Ctx.Monetization.IsAdAvailable(AdPlacement.GrainRefill);
                SetText(grainAdLabel, s.Boosts.IsUtilityAdReady ? AdLabel("Free Grain") : $"Free Grain in {BigDoubleFormatter.Duration(s.Boosts.UtilityAdCooldownRemaining)}");
            }

            if (boostAdButton != null)
            {
                boostAdButton.interactable = !s.Boosts.IsBoostAtCap && Ctx.Monetization.IsAdAvailable(AdPlacement.ProductionBoost);
                SetText(boostAdLabel, s.Boosts.IsBoostActive
                    ? $"2x Boost {BigDoubleFormatter.Duration(s.Boosts.BoostSecondsRemaining)}  {AdLabel("+30m")}"
                    : AdLabel("2x Eggs & Stall 30m"));
            }

            // Orders.
            for (int i = 0; i < orderCards.Length; i++)
            {
                var card = orderCards[i];
                if (card == null) continue;
                var order = OrderAt(i);
                if (card.gameObject.activeSelf != (order != null)) card.gameObject.SetActive(order != null);
                if (order == null) continue;

                float p = order.Quantity.IsPositive ? (order.Progress / order.Quantity).ToFloatClamped() : 0f;
                double left = order.ExpiresAtRunTime - run.RunSeconds;
                string reward = "+" + BigDoubleFormatter.Cash(order.CashReward) + (order.GemReward > 0 ? $"  +{order.GemReward} Gems" : "");
                bool rushable = s.Boosts.IsUtilityAdReady && Ctx.Monetization.IsAdAvailable(AdPlacement.OrderRush);
                card.Render(s.Orders.CustomerOf(order), s.Orders.DescribeRequest(order), reward,
                    order.IsReady ? "Ready!" : BigDoubleFormatter.Duration(left), p, order.IsReady, rushable,
                    s.Boosts.IsUtilityAdReady ? AdLabel("Rush") : BigDoubleFormatter.Duration(s.Boosts.UtilityAdCooldownRemaining));
            }
            if (noOrdersLabel != null)
            {
                bool none = run.Orders.Count == 0;
                if (noOrdersLabel.gameObject.activeSelf != none) noOrdersLabel.gameObject.SetActive(none);
                if (none) SetText(noOrdersLabel, $"No orders yet. Next customer in ~{BigDoubleFormatter.Duration(run.NextOrderAtRunTime - run.RunSeconds)}");
            }
        }

        private string StageButtonText(string verb, PipelineStage stage, BigDouble rate)
        {
            string auto = Session.Production.HasManager(stage) ? "Auto" : "Manual";
            return $"{verb}\n<size=70%>{BigDoubleFormatter.Format(rate)}/s {auto}</size>";
        }

        private string AdLabel(string reward) => Ctx.Monetization.HasNoAds ? reward : reward + " (Ad)";

        private string CurrentEstateName()
        {
            var db = Session.Database;
            string name = "Starter Farm";
            foreach (var e in db.estates)
                if (e != null && Session.State.Prestige.OwnedEstates.Contains(e.id)) name = e.displayName;
            return name;
        }

        private void Float(string text, Transform anchor, Color color)
        {
            if (floatingTextPrefab == null || floatingRoot == null) return;
            FloatingText ft = null;
            foreach (var f in floatingPool) if (!f.gameObject.activeSelf) { ft = f; break; }
            if (ft == null) { ft = Instantiate(floatingTextPrefab, floatingRoot); floatingPool.Add(ft); }
            ft.transform.position = anchor.position;
            ft.Play(text, color);
        }
    }
}
