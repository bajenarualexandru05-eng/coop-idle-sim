using System;

namespace GoldenCoop.Monetization
{
    /// <summary>
    /// One rewarded-video network (AdMob today; LevelPlay or others can implement this too).
    /// All callbacks must arrive on Unity's main thread or go through MonetizationManager, which marshals them.
    /// </summary>
    public interface IRewardedAdProvider
    {
        string Name { get; }

        /// <summary>Starts consent gathering and the SDK. Never blocks the game: ads simply stay "not ready" until loaded.</summary>
        void Initialize();

        bool IsReady { get; }
        void Load();

        /// <param name="placement">Analytics name of the reward button, e.g. "ProductionBoost".</param>
        void Show(string placement, Action<AdResult> onComplete);

        /// <summary>True when privacy law (e.g. GDPR) requires an in-app way to change ad consent.</summary>
        bool IsPrivacyOptionsRequired { get; }
        void ShowPrivacyOptions(Action onClosed);

        void Update(float deltaTime);
    }

    /// <summary>One app store (Unity IAP today; RevenueCat or others can implement this too).</summary>
    public interface IStoreProvider
    {
        string Name { get; }

        /// <summary>Connects to the store and fetches product metadata. onComplete(false) means the store is unavailable.</summary>
        void Initialize(string[] storeProductIds, Func<string, bool> isConsumable, Action<bool> onComplete);

        StoreProductInfo GetProductInfo(string storeProductId);
        void Purchase(string storeProductId, Action<PurchaseResult> onComplete);
        void RestorePurchases(Action<RestoreResult> onComplete);

        /// <summary>Tells the store the purchase was granted and saved, so it stops redelivering it.</summary>
        void FinishTransaction(PurchaseResult result);

        /// <summary>Purchases completed outside Purchase(): approved Ask to Buy, or interrupted on a previous launch.</summary>
        event Action<PurchaseResult> OnDeferredPurchaseResolved;

        /// <summary>Non-consumables the store account owns, reported after connecting (e.g. after a reinstall).</summary>
        event Action<string[]> OnOwnedProductsFetched;

        void Update(float deltaTime);
    }

    /// <summary>Used when no ad SDK is installed: ads are never ready and the game carries on.</summary>
    public sealed class NoRewardedAdProvider : IRewardedAdProvider
    {
        public string Name => "No ads SDK";
        public void Initialize() { }
        public bool IsReady => false;
        public void Load() { }
        public void Show(string placement, Action<AdResult> onComplete) => onComplete?.Invoke(AdResult.NotReady);
        public bool IsPrivacyOptionsRequired => false;
        public void ShowPrivacyOptions(Action onClosed) => onClosed?.Invoke();
        public void Update(float deltaTime) { }
    }

    /// <summary>Used when no IAP SDK is installed: purchases fail politely and prices show their fallback labels.</summary>
    public sealed class NoStoreProvider : IStoreProvider
    {
        public string Name => "No store SDK";
        public event Action<PurchaseResult> OnDeferredPurchaseResolved { add { } remove { } }
        public event Action<string[]> OnOwnedProductsFetched { add { } remove { } }
        public void Initialize(string[] storeProductIds, Func<string, bool> isConsumable, Action<bool> onComplete) => onComplete?.Invoke(false);
        public StoreProductInfo GetProductInfo(string storeProductId) => new StoreProductInfo { StoreProductId = storeProductId };
        public void Purchase(string storeProductId, Action<PurchaseResult> onComplete)
            => onComplete?.Invoke(PurchaseResult.Fail(storeProductId, PurchaseStatus.Failed, "The store isn't available in this build."));
        public void RestorePurchases(Action<RestoreResult> onComplete)
            => onComplete?.Invoke(new RestoreResult { Success = false, Message = "Restore isn't available in this build." });
        public void FinishTransaction(PurchaseResult result) { }
        public void Update(float deltaTime) { }
    }
}
