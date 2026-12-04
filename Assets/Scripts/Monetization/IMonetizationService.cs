using System;
using System.Threading.Tasks;
using GoldenCoop.Data;

namespace GoldenCoop.Monetization
{
    /// <summary>
    /// SDK-agnostic ads + IAP surface. Implementations:
    ///  - MockMonetizationService: Editor/dev builds; outcomes controlled from the Debug Panel.
    ///  - UnityMonetizationService: production stub with TODOs for AdMob / LevelPlay and Unity IAP / RevenueCat.
    /// Callbacks may arrive on any thread; MonetizationManager marshals them to the main thread.
    /// </summary>
    public interface IMonetizationService
    {
        string ProviderName { get; }
        bool IsInitialized { get; }

        void Initialize(string[] storeProductIds, Action<bool> onComplete);

        // ---- Rewarded ads
        bool IsRewardedAdReady(AdPlacement placement);
        void LoadRewardedAd(AdPlacement placement);
        void ShowRewardedAd(AdPlacement placement, Action<AdResult> onComplete);

        // ---- IAP
        StoreProductInfo GetProductInfo(string storeProductId);
        void Purchase(string storeProductId, Action<PurchaseResult> onComplete);
        void RestorePurchases(Action<RestoreResult> onComplete);

        /// <summary>Raised for purchases that complete outside a Purchase() call (deferred / interrupted on last launch).</summary>
        event Action<PurchaseResult> OnDeferredPurchaseResolved;

        /// <summary>Called every frame by the owner (lets mocks/SDK wrappers run timers on the main thread).</summary>
        void Update(float deltaTime);
    }

    /// <summary>async/await wrappers over the callback API, for callers that prefer Tasks.</summary>
    public static class MonetizationServiceAsyncExtensions
    {
        public static Task<bool> InitializeAsync(this IMonetizationService s, string[] ids)
        {
            var tcs = new TaskCompletionSource<bool>();
            s.Initialize(ids, ok => tcs.TrySetResult(ok));
            return tcs.Task;
        }

        public static Task<AdResult> ShowRewardedAdAsync(this IMonetizationService s, AdPlacement placement)
        {
            var tcs = new TaskCompletionSource<AdResult>();
            s.ShowRewardedAd(placement, r => tcs.TrySetResult(r));
            return tcs.Task;
        }

        public static Task<PurchaseResult> PurchaseAsync(this IMonetizationService s, string storeProductId)
        {
            var tcs = new TaskCompletionSource<PurchaseResult>();
            s.Purchase(storeProductId, r => tcs.TrySetResult(r));
            return tcs.Task;
        }

        public static Task<RestoreResult> RestorePurchasesAsync(this IMonetizationService s)
        {
            var tcs = new TaskCompletionSource<RestoreResult>();
            s.RestorePurchases(r => tcs.TrySetResult(r));
            return tcs.Task;
        }
    }
}
