using System;
using System.Collections.Generic;
using GoldenCoop.Data;

namespace GoldenCoop.Monetization
{
    public enum MockAdOutcome { Complete, Skip, Fail, NoFill, Random }
    public enum MockPurchaseOutcome { Succeed, Cancel, Fail, Pending }

    /// <summary>Live-editable settings for the mock (exposed in the Debug Panel and the bootstrapper inspector).</summary>
    [Serializable]
    public sealed class MockMonetizationSettings
    {
        public MockAdOutcome adOutcome = MockAdOutcome.Complete;
        public MockPurchaseOutcome purchaseOutcome = MockPurchaseOutcome.Succeed;
        public float initializeDelay = 0.5f;
        public float adLoadDelay = 1.0f;
        public float adShowDuration = 1.5f;
        public float purchaseDelay = 1.2f;
        public float restoreDelay = 1.0f;
        /// <summary>Seconds after a Pending purchase until it resolves via OnDeferredPurchaseResolved.</summary>
        public float pendingResolveDelay = 5f;
        /// <summary>Shows the Privacy Settings button, as if the player were in a region with consent laws.</summary>
        public bool simulatePrivacyOptionsRequired;
    }

    /// <summary>
    /// Simulates an ad network + app store with realistic delays and configurable outcomes.
    /// Everything runs on the main thread via Update(), with no coroutines or SDKs needed.
    /// </summary>
    public sealed class MockMonetizationService : IMonetizationService
    {
        private sealed class Scheduled { public float Time; public Action Action; }

        private readonly List<Scheduled> scheduled = new List<Scheduled>();
        private readonly HashSet<AdPlacement> loadedAds = new HashSet<AdPlacement>();
        private readonly HashSet<string> ownedNonConsumables = new HashSet<string>();
        private readonly Dictionary<string, string> prices = new Dictionary<string, string>();
        private readonly Func<string, bool> isConsumable;
        private readonly Random rng = new Random();
        private float now;
        private int transactionCounter;

        public MockMonetizationSettings Settings { get; }
        public string ProviderName => "Mock (Editor)";
        public bool IsInitialized { get; private set; }
        public event Action<PurchaseResult> OnDeferredPurchaseResolved;
        public event Action<string[]> OnOwnedProductsFetched;

        /// <summary>Transaction ids the manager has finished (confirmed). Lets tests check grant-then-confirm.</summary>
        public List<string> FinishedTransactions { get; } = new List<string>();

        /// <param name="isConsumable">Tells the mock which products are consumable (non-consumables are restorable).</param>
        /// <param name="priceLabels">Optional storeId -> price label map (from ShopProductDefinitions).</param>
        public MockMonetizationService(MockMonetizationSettings settings, Func<string, bool> isConsumable, IDictionary<string, string> priceLabels = null)
        {
            Settings = settings ?? new MockMonetizationSettings();
            this.isConsumable = isConsumable ?? (_ => true);
            if (priceLabels != null) foreach (var kv in priceLabels) prices[kv.Key] = kv.Value;
        }

        private void After(float delay, Action action) => scheduled.Add(new Scheduled { Time = now + Math.Max(0f, delay), Action = action });

        public void Update(float deltaTime)
        {
            now += deltaTime;
            for (int i = 0; i < scheduled.Count; i++)
            {
                if (scheduled[i].Time > now) continue;
                var action = scheduled[i].Action;
                scheduled.RemoveAt(i--);
                action();
            }
        }

        public void Initialize(string[] storeProductIds, Action<bool> onComplete)
        {
            After(Settings.initializeDelay, () =>
            {
                IsInitialized = true;
                foreach (AdPlacement p in Enum.GetValues(typeof(AdPlacement))) LoadRewardedAd(p);
                onComplete?.Invoke(true);
            });
        }

        // ------------------------------------------------------------------ ads

        public bool IsRewardedAdReady(AdPlacement placement)
            => IsInitialized && Settings.adOutcome != MockAdOutcome.NoFill && loadedAds.Contains(placement);

        public void LoadRewardedAd(AdPlacement placement)
        {
            if (Settings.adOutcome == MockAdOutcome.NoFill) return;
            After(Settings.adLoadDelay, () => loadedAds.Add(placement));
        }

        public void ShowRewardedAd(AdPlacement placement, Action<AdResult> onComplete)
        {
            if (!IsRewardedAdReady(placement))
            {
                LoadRewardedAd(placement);
                onComplete?.Invoke(AdResult.NotReady);
                return;
            }
            loadedAds.Remove(placement);
            var outcome = Settings.adOutcome;
            if (outcome == MockAdOutcome.Random)
                outcome = rng.NextDouble() < 0.7 ? MockAdOutcome.Complete : (rng.NextDouble() < 0.5 ? MockAdOutcome.Skip : MockAdOutcome.Fail);

            After(Settings.adShowDuration, () =>
            {
                LoadRewardedAd(placement); // pre-load the next one, like real SDKs
                switch (outcome)
                {
                    case MockAdOutcome.Complete: onComplete?.Invoke(AdResult.Completed); break;
                    case MockAdOutcome.Skip: onComplete?.Invoke(AdResult.Skipped); break;
                    default: onComplete?.Invoke(AdResult.Failed); break;
                }
            });
        }

        // ------------------------------------------------------------------ IAP

        public StoreProductInfo GetProductInfo(string storeProductId)
        {
            prices.TryGetValue(storeProductId, out var price);
            return new StoreProductInfo { StoreProductId = storeProductId, LocalizedPrice = price, Available = IsInitialized };
        }

        public void Purchase(string storeProductId, Action<PurchaseResult> onComplete)
        {
            if (!IsInitialized) { onComplete?.Invoke(PurchaseResult.Fail(storeProductId, PurchaseStatus.Failed, "Store is not ready yet.")); return; }
            var outcome = Settings.purchaseOutcome;
            After(Settings.purchaseDelay, () =>
            {
                switch (outcome)
                {
                    case MockPurchaseOutcome.Succeed:
                        onComplete?.Invoke(Succeed(storeProductId));
                        break;
                    case MockPurchaseOutcome.Cancel:
                        onComplete?.Invoke(PurchaseResult.Fail(storeProductId, PurchaseStatus.Cancelled, "Purchase cancelled."));
                        break;
                    case MockPurchaseOutcome.Pending:
                        onComplete?.Invoke(PurchaseResult.Fail(storeProductId, PurchaseStatus.Pending, "Purchase is pending approval."));
                        After(Settings.pendingResolveDelay, () => OnDeferredPurchaseResolved?.Invoke(Succeed(storeProductId)));
                        break;
                    default:
                        onComplete?.Invoke(PurchaseResult.Fail(storeProductId, PurchaseStatus.Failed, "Payment failed (simulated)."));
                        break;
                }
            });
        }

        private PurchaseResult Succeed(string storeProductId)
        {
            if (!isConsumable(storeProductId)) ownedNonConsumables.Add(storeProductId);
            return new PurchaseResult
            {
                Status = PurchaseStatus.Succeeded,
                StoreProductId = storeProductId,
                TransactionId = $"MOCK-{DateTime.UtcNow:yyyyMMddHHmmss}-{++transactionCounter}",
                Receipt = "{\"Store\":\"fake\"}",
            };
        }

        public void RestorePurchases(Action<RestoreResult> onComplete)
        {
            After(Settings.restoreDelay, () =>
            {
                var ids = new string[ownedNonConsumables.Count];
                ownedNonConsumables.CopyTo(ids);
                onComplete?.Invoke(new RestoreResult
                {
                    Success = true,
                    RestoredProductIds = ids,
                    Message = ids.Length > 0 ? $"Restored {ids.Length} purchase(s)." : "No previous purchases found.",
                });
            });
        }

        public void FinishTransaction(PurchaseResult result)
        {
            if (result != null && !string.IsNullOrEmpty(result.TransactionId)) FinishedTransactions.Add(result.TransactionId);
        }

        public bool IsPrivacyOptionsRequired => Settings.simulatePrivacyOptionsRequired;
        public void ShowPrivacyOptions(Action onClosed) => After(0.3f, () => onClosed?.Invoke());

        /// <summary>Debug helper: pretend the account already owns a non-consumable (to test Restore on a fresh install).</summary>
        public void DebugGrantOwnership(string storeProductId) => ownedNonConsumables.Add(storeProductId);

        /// <summary>Debug helper: simulate the store reporting owned products at launch (e.g. after a reinstall).</summary>
        public void DebugReportOwnedProducts()
        {
            var ids = new string[ownedNonConsumables.Count];
            ownedNonConsumables.CopyTo(ids);
            OnOwnedProductsFetched?.Invoke(ids);
        }
    }
}
