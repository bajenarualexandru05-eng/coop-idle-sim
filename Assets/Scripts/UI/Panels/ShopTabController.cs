using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GoldenCoop.Core;
using GoldenCoop.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoldenCoop.UI
{
    /// <summary>
    /// Shop tab: real-money Gem packs + Starter Pack (IAP), free rewarded-ad boosts, Gem convenience items,
    /// Restore Purchases and the transaction log.
    /// </summary>
    public sealed class ShopTabController : UIPanel
    {
        [SerializeField] private ActionRowView rowPrefab;
        [SerializeField] private TMP_Text gemsLabel;
        [SerializeField] private TMP_Text storeStatusLabel;
        [SerializeField] private RectTransform productList;
        [SerializeField] private RectTransform adRewardList;
        [SerializeField] private RectTransform gemOfferList;
        [SerializeField] private Button restoreButton;
        [SerializeField] private TMP_Text transactionLogLabel;

        private readonly List<(ShopProductDefinition def, ActionRowView row)> productRows = new List<(ShopProductDefinition, ActionRowView)>();
        private readonly List<(GemOfferDefinition def, ActionRowView row)> offerRows = new List<(GemOfferDefinition, ActionRowView)>();
        private ActionRowView boostRow, grainRow, rushRow;
        private int lastLogCount = -1;

        public override void Initialize(GameContext context)
        {
            base.Initialize(context);
            var s = context.Session;
            var m = context.Monetization;

            foreach (var product in s.Database.shopProducts.Where(p => p != null))
            {
                var def = product;
                var row = Instantiate(rowPrefab, productList).Bind(() => m.Purchase(def));
                row.SetIcon(def.icon, def.kind == ShopProductKind.StarterPack ? new Color(0.95f, 0.55f, 0.3f) : new Color(0.45f, 0.75f, 0.95f));
                productRows.Add((def, row));
            }

            boostRow = Instantiate(rowPrefab, adRewardList).Bind(m.WatchAdForProductionBoost);
            grainRow = Instantiate(rowPrefab, adRewardList).Bind(m.WatchAdForGrainRefill);
            rushRow = Instantiate(rowPrefab, adRewardList).Bind(() => m.WatchAdForOrderRush(s.Orders.FirstRushableOrder()));

            foreach (var offer in s.Database.gemOffers.Where(o => o != null))
            {
                var def = offer;
                var row = Instantiate(rowPrefab, gemOfferList).Bind(() => s.GemShop.TryBuy(def));
                row.SetIcon(def.icon, new Color(0.55f, 0.85f, 0.95f));
                offerRows.Add((def, row));
            }

            Listen(restoreButton, () => m.RestorePurchases());
            m.TransactionLogged += _ => lastLogCount = -1;
        }

        public override void Refresh()
        {
            var s = Session;
            var m = Ctx.Monetization;
            var b = s.Database.balance;
            bool busy = m.IsBusy;

            SetText(gemsLabel, $"{s.State.Wallet.Gems:N0} Gems");
            SetText(storeStatusLabel, !m.Service.IsInitialized ? "Connecting to the store..."
                : (m.HasNoAds ? "No Ads active: rewards are instant!" : $"Store: {m.Service.ProviderName}"));

            // IAP products.
            foreach (var (def, row) in productRows)
            {
                bool owned = m.IsOwned(def);
                string extras = (def.grantsNoAds ? "No Ads  " : "") + (def.grantsAutoCollector ? "Auto-Collector  " : "");
                row.SetTexts(def.displayName, def.description, def.gems > 0 ? $"{def.gems:N0} Gems  {extras}" : extras);
                row.SetBadge(owned ? "OWNED" : def.badge);
                row.SetPrimary(owned ? "Owned" : m.PriceLabel(def), !owned && !busy && m.Service.IsInitialized);
                row.SetProgress(-1f);
            }

            // Rewarded ads (always optional).
            string Ad(string reward) => m.HasNoAds ? reward : reward + " (Ad)";
            boostRow.SetTexts("2x Egg & Stall Boost",
                $"Double laying and the whole egg line for {b.boostMinutesPerAd:0} minutes. Stacks up to {BigDoubleFormatter.Duration(b.boostCapMinutes * 60)}.",
                s.Boosts.IsBoostActive ? $"Active: {BigDoubleFormatter.Duration(s.Boosts.BoostSecondsRemaining)} left" : null);
            boostRow.SetPrimary(s.Boosts.IsBoostAtCap ? "Maxed" : Ad("Free"), !busy && !s.Boosts.IsBoostAtCap && m.IsAdAvailable(AdPlacement.ProductionBoost));
            boostRow.SetProgress(s.Boosts.IsBoostActive ? (float)(s.Boosts.BoostSecondsRemaining / s.Boosts.BoostCapSeconds) : -1f);

            bool utilityReady = s.Boosts.IsUtilityAdReady;
            string cooldown = utilityReady ? null : $"Ready in {BigDoubleFormatter.Duration(s.Boosts.UtilityAdCooldownRemaining)}";
            grainRow.SetTexts("Grain Refill", "Fill the silo so your hens stay Well-Fed.", cooldown);
            grainRow.SetPrimary(Ad("Free"), !busy && utilityReady && m.IsAdAvailable(AdPlacement.GrainRefill));
            grainRow.SetProgress(-1f);

            bool hasOrder = s.Orders.HasRushableOrder();
            rushRow.SetTexts("Instant Order Rush", hasOrder ? "Fill your oldest open order instantly." : "No open orders right now.", cooldown);
            rushRow.SetPrimary(Ad("Free"), !busy && hasOrder && utilityReady && m.IsAdAvailable(AdPlacement.OrderRush));
            rushRow.SetProgress(-1f);

            // Gem offers.
            foreach (var (def, row) in offerRows)
            {
                bool can = s.GemShop.CanBuy(def, out string reason);
                string detail = def.kind == GemOfferKind.TimeWarp
                    ? $"= {BigDoubleFormatter.Cash(s.Snapshot.IncomePerSecond * def.amount * 3600)} right now"
                    : null;
                row.SetTexts(def.displayName, def.description, can ? detail : reason);
                row.SetPrimary($"{def.gemCost} Gems", can && !busy);
                row.SetProgress(-1f);
            }

            if (restoreButton != null) restoreButton.interactable = !busy;

            // Transaction log (rebuilt only when it changes).
            var log = s.State.Monetization.TransactionLog;
            if (transactionLogLabel != null && log.Count != lastLogCount)
            {
                lastLogCount = log.Count;
                var sb = new StringBuilder("Recent transactions\n");
                if (log.Count == 0) sb.Append("None yet.");
                foreach (var t in log.Skip(Math.Max(0, log.Count - 8)).Reverse())
                {
                    var time = DateTimeOffset.FromUnixTimeSeconds(t.UnixTime).ToLocalTime().ToString("MMM d HH:mm");
                    sb.AppendLine($"{time}  {t.Status}  {t.ProductId}  {t.Note}");
                }
                transactionLogLabel.text = sb.ToString();
            }
        }
    }
}
