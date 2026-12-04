using System;
using System.Linq;
using GoldenCoop.Core;
using GoldenCoop.Data;
using GoldenCoop.Progression;

namespace GoldenCoop.Monetization
{
    /// <summary>
    /// Game-facing monetization facade: turns ad/IAP results into rewards, keeps the transaction log,
    /// prevents double fulfillment, and exposes a busy state for the UI.
    ///
    /// Design rules (player-friendly by construction):
    ///  - Ads are only ever shown in response to a player tap on an opt-in reward button.
    ///  - Nothing in core gameplay requires an ad or a purchase; every reward is a bonus.
    ///  - No Ads owners get every rewarded-ad reward instantly, without watching.
    /// </summary>
    public sealed class MonetizationManager
    {
        private const int MaxLogEntries = 50;

        private readonly GameSession session;
        private readonly IMonetizationService service;
        private readonly Action<Action> runOnMainThread;
        private readonly Action requestSave;

        public IMonetizationService Service => service;
        public MonetizationBusyState BusyState { get; private set; } = MonetizationBusyState.Idle;
        public bool IsBusy => BusyState != MonetizationBusyState.Idle && BusyState != MonetizationBusyState.Initializing;

        public event Action<MonetizationBusyState> BusyStateChanged;
        public event Action<TransactionRecord> TransactionLogged;

        /// <param name="runOnMainThread">Marshals SDK callbacks onto Unity's main thread (MainThreadQueue.Enqueue).</param>
        /// <param name="requestSave">Must save synchronously: it runs right after a purchase is granted, before the store is told to confirm it.</param>
        public MonetizationManager(GameSession session, IMonetizationService service, Action<Action> runOnMainThread, Action requestSave)
        {
            this.session = session;
            this.service = service;
            this.runOnMainThread = runOnMainThread ?? (a => a());
            this.requestSave = requestSave ?? (() => { });
            service.OnDeferredPurchaseResolved += r => this.runOnMainThread(() => HandleDeferred(r));
            service.OnOwnedProductsFetched += ids => this.runOnMainThread(() => HandleOwnedProducts(ids));
        }

        private MonetizationState M => session.State.Monetization;
        private BalanceConfig Balance => session.Database.balance;

        public void Initialize(Action<bool> onComplete = null)
        {
            SetBusy(MonetizationBusyState.Initializing);
            var ids = session.Database.shopProducts.Where(p => p != null).Select(p => p.storeProductId).ToArray();
            service.Initialize(ids, ok => runOnMainThread(() =>
            {
                SetBusy(MonetizationBusyState.Idle);
                onComplete?.Invoke(ok);
            }));
        }

        public void Update(float deltaTime) => service.Update(deltaTime);

        private void SetBusy(MonetizationBusyState state)
        {
            if (BusyState == state) return;
            BusyState = state;
            BusyStateChanged?.Invoke(state);
        }

        // ================================================================== REWARDED ADS

        public bool HasNoAds => M.NoAds;

        /// <summary>True if the reward button for this placement can be pressed right now.</summary>
        public bool IsAdAvailable(AdPlacement placement) => HasNoAds || service.IsRewardedAdReady(placement);

        /// <summary>
        /// Shows a rewarded ad (or skips it for No Ads owners) and calls onRewarded(true) only if the
        /// reward should be granted. Never throws, never blocks gameplay.
        /// </summary>
        public void ShowRewarded(AdPlacement placement, Action<bool> onRewarded)
        {
            if (IsBusy) { onRewarded?.Invoke(false); return; }

            if (HasNoAds)
            {
                M.RewardedAdsWatched++;
                onRewarded?.Invoke(true);
                return;
            }

            if (!service.IsRewardedAdReady(placement))
            {
                service.LoadRewardedAd(placement);
                session.Events.RaiseToast("No video available right now. Please try again in a moment.", ToastKind.Warning);
                onRewarded?.Invoke(false);
                return;
            }

            SetBusy(MonetizationBusyState.ShowingAd);
            service.ShowRewardedAd(placement, result => runOnMainThread(() =>
            {
                SetBusy(MonetizationBusyState.Idle);
                switch (result)
                {
                    case AdResult.Completed:
                        M.RewardedAdsWatched++;
                        onRewarded?.Invoke(true);
                        break;
                    case AdResult.Skipped:
                        session.Events.RaiseToast("Watch the whole video to get the reward.", ToastKind.Info);
                        onRewarded?.Invoke(false);
                        break;
                    default:
                        session.Events.RaiseToast("The video couldn't be played. No worries, try again later.", ToastKind.Warning);
                        onRewarded?.Invoke(false);
                        break;
                }
            }));
        }

        /// <summary>Rewarded: +30 min of 2x production (stacks up to the cap).</summary>
        public void WatchAdForProductionBoost()
        {
            if (session.Boosts.IsBoostAtCap)
            {
                session.Events.RaiseToast($"Boost is already at the {BigDoubleFormatter.Duration(session.Boosts.BoostCapSeconds)} maximum.", ToastKind.Info);
                return;
            }
            ShowRewarded(AdPlacement.ProductionBoost, ok => { if (ok) session.Boosts.AddBoostMinutes(Balance.boostMinutesPerAd); });
        }

        /// <summary>Rewarded: fill the silo. Offered when grain is low; short cooldown shared with Order Rush.</summary>
        public void WatchAdForGrainRefill()
        {
            if (!session.Boosts.IsUtilityAdReady) { CooldownToast(); return; }
            ShowRewarded(AdPlacement.GrainRefill, ok =>
            {
                if (!ok) return;
                session.Purchases.FillGrain();
                session.Boosts.StartUtilityCooldown();
                session.Events.RaiseToast("Grain refilled! Your hens are Well-Fed.", ToastKind.Reward);
            });
        }

        /// <summary>Rewarded: instantly fill an active order.</summary>
        public void WatchAdForOrderRush(OrderState order)
        {
            if (order == null || order.IsReady) return;
            if (!session.Boosts.IsUtilityAdReady) { CooldownToast(); return; }
            ShowRewarded(AdPlacement.OrderRush, ok =>
            {
                if (!ok) return;
                if (session.Orders.Rush(order))
                {
                    session.Boosts.StartUtilityCooldown();
                    session.Events.RaiseToast("Order rushed! Tap Deliver to collect your reward.", ToastKind.Reward);
                }
            });
        }

        /// <summary>Rewarded: claim offline earnings at 2x. On failure the player can still claim 1x.</summary>
        public void WatchAdForOfflineDouble(OfflineReport report, Action<bool> onDone)
        {
            ShowRewarded(AdPlacement.OfflineDouble, ok =>
            {
                if (ok) session.Offline.Claim(report, 2d);
                onDone?.Invoke(ok);
            });
        }

        private void CooldownToast()
            => session.Events.RaiseToast($"Available again in {BigDoubleFormatter.Duration(session.Boosts.UtilityAdCooldownRemaining)}.", ToastKind.Info);

        // ================================================================== IAP

        public string PriceLabel(ShopProductDefinition def)
        {
            var info = service.GetProductInfo(def.storeProductId);
            return info != null && !string.IsNullOrEmpty(info.LocalizedPrice) ? info.LocalizedPrice : def.fallbackPriceLabel;
        }

        public bool IsOwned(ShopProductDefinition def) => !def.IsConsumable && M.OwnedNonConsumables.Contains(def.storeProductId);

        public void Purchase(ShopProductDefinition def, Action<PurchaseResult> onComplete = null)
        {
            if (def == null) return;
            if (IsBusy) { session.Events.RaiseToast("Please wait for the current action to finish.", ToastKind.Info); return; }
            if (IsOwned(def)) { session.Events.RaiseToast("You already own this.", ToastKind.Info); return; }

            SetBusy(MonetizationBusyState.Purchasing);
            service.Purchase(def.storeProductId, result => runOnMainThread(() =>
            {
                SetBusy(MonetizationBusyState.Idle);
                switch (result.Status)
                {
                    case PurchaseStatus.Succeeded:
                        Fulfill(def, result, "Purchased");
                        break;
                    case PurchaseStatus.Pending:
                        Log(def.storeProductId, result.TransactionId, "Pending", result.Message);
                        session.Events.RaiseToast("Purchase pending. Your items will arrive once it's approved.", ToastKind.Info);
                        break;
                    case PurchaseStatus.Cancelled:
                        Log(def.storeProductId, result.TransactionId, "Cancelled", result.Message);
                        break;
                    default:
                        Log(def.storeProductId, result.TransactionId, "Failed", result.Message);
                        session.Events.RaiseToast("Purchase failed: " + result.Message, ToastKind.Warning);
                        break;
                }
                onComplete?.Invoke(result);
            }));
        }

        // ================================================================== PRIVACY

        public bool IsPrivacyOptionsRequired => service.IsPrivacyOptionsRequired;

        /// <summary>Opens the ad network's consent form so the player can change their choice.</summary>
        public void ShowPrivacyOptions()
        {
            if (IsBusy) return;
            service.ShowPrivacyOptions(() => runOnMainThread(() => session.Events.RaiseStateChanged()));
        }

        // ================================================================== RESTORE

        public void RestorePurchases(Action<RestoreResult> onComplete = null)
        {
            if (IsBusy) return;
            SetBusy(MonetizationBusyState.Restoring);
            service.RestorePurchases(result => runOnMainThread(() =>
            {
                SetBusy(MonetizationBusyState.Idle);
                int restored = 0;
                if (result.Success)
                {
                    foreach (var id in result.RestoredProductIds)
                    {
                        var def = session.Database.shopProducts.FirstOrDefault(p => p != null && p.storeProductId == id);
                        if (def == null || def.IsConsumable || M.OwnedNonConsumables.Contains(id)) continue;
                        // Restores re-grant entitlements (No Ads, Auto-Collector), not consumable Gems.
                        GrantEntitlements(def);
                        Log(id, "restore", "Restored", "Entitlements restored");
                        restored++;
                    }
                    if (restored > 0) requestSave();
                }
                session.Events.RaiseToast(result.Success
                    ? (restored > 0 ? $"Restored {restored} purchase(s)." : "Nothing new to restore.")
                    : result.Message, result.Success ? ToastKind.Success : ToastKind.Warning);
                session.Events.RaiseStateChanged();
                onComplete?.Invoke(result);
            }));
        }

        private void HandleDeferred(PurchaseResult result)
        {
            if (result == null || result.Status != PurchaseStatus.Succeeded) return;
            var def = session.Database.shopProducts.FirstOrDefault(p => p != null && p.storeProductId == result.StoreProductId);
            if (def == null)
            {
                // Unknown product (e.g. removed from the game): confirm so the store stops redelivering it.
                Log(result.StoreProductId, result.TransactionId, "Ignored", "Unknown product");
                service.FinishTransaction(result);
                return;
            }
            Fulfill(def, result, "Purchased (deferred)");
        }

        /// <summary>Silently re-grants entitlements the store says the account owns (e.g. after a reinstall). Never grants Gems.</summary>
        private void HandleOwnedProducts(string[] ids)
        {
            if (ids == null) return;
            int restored = 0;
            foreach (var id in ids)
            {
                var def = session.Database.shopProducts.FirstOrDefault(p => p != null && p.storeProductId == id);
                if (def == null || def.IsConsumable || M.OwnedNonConsumables.Contains(id)) continue;
                GrantEntitlements(def);
                Log(id, "store-sync", "Restored", "Owned on this store account");
                restored++;
            }
            if (restored == 0) return;
            requestSave();
            session.Events.RaiseToast($"Restored {restored} purchase(s) from your store account.", ToastKind.Success);
            session.Events.RaiseStateChanged();
        }

        /// <summary>Grants a successful purchase exactly once per transaction id, then saves immediately.</summary>
        private void Fulfill(ShopProductDefinition def, PurchaseResult result, string status)
        {
            // Google Play receipts can be checked on the device (GOLDENCOOP_IAP_LOCAL_VALIDATION); for the strongest
            // protection, send result.Receipt to your own server for verification before this point.
            string txId = string.IsNullOrEmpty(result.TransactionId) ? Guid.NewGuid().ToString("N") : result.TransactionId;
            if (!M.FulfilledTransactions.Add(txId))
            {
                // Already granted (e.g. redelivered after a crash before confirming): just confirm it.
                service.FinishTransaction(result);
                return;
            }

            if (def.gems > 0) session.Wallet.AddGems(def.gems);
            GrantEntitlements(def);
            Log(def.storeProductId, txId, status, def.gems > 0 ? $"+{def.gems} Gems" : null);
            session.Events.RaiseToast($"Thank you! {def.displayName} received.", ToastKind.Reward);
            session.Events.RaiseStateChanged();
            requestSave();
            // Only now, with the reward saved to disk, may the store consider the purchase delivered.
            service.FinishTransaction(result);
        }

        private void GrantEntitlements(ShopProductDefinition def)
        {
            if (!def.IsConsumable) M.OwnedNonConsumables.Add(def.storeProductId);
            if (def.grantsNoAds) M.NoAds = true;
            if (def.grantsAutoCollector) M.AutoCollectorOwned = true;
        }

        private void Log(string productId, string transactionId, string status, string note)
        {
            var record = new TransactionRecord
            {
                UnixTime = session.Clock.UnixSeconds,
                ProductId = productId,
                TransactionId = transactionId,
                Status = status,
                Note = note,
            };
            M.TransactionLog.Add(record);
            while (M.TransactionLog.Count > MaxLogEntries) M.TransactionLog.RemoveAt(0);
            TransactionLogged?.Invoke(record);
        }
    }
}
