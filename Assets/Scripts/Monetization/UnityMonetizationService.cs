using System;
using GoldenCoop.Data;

namespace GoldenCoop.Monetization
{
    /// <summary>
    /// Production monetization service: one rewarded-ad provider plus one store provider.
    ///
    ///  - Ads:   AdMobRewardedAdProvider when the Google Mobile Ads package is installed (define GOLDENCOOP_ADMOB).
    ///  - Store: UnityIapStoreProvider when Unity IAP 5 is installed (define GOLDENCOOP_UNITY_IAP).
    ///
    /// Both defines are set automatically by GoldenCoop.Runtime.asmdef (versionDefines) when the packages are
    /// installed through the Package Manager. Without them the No* providers are used: ads are never ready,
    /// purchases fail politely, and the game is unaffected. See Docs/MONETIZATION_SETUP.md.
    ///
    /// To use another network or store (LevelPlay, RevenueCat...), implement IRewardedAdProvider / IStoreProvider
    /// and pass it to the constructor; nothing else changes.
    /// </summary>
    public sealed class UnityMonetizationService : IMonetizationService
    {
        private readonly IRewardedAdProvider ads;
        private readonly IStoreProvider store;
        private readonly Func<string, bool> isConsumable;

        public UnityMonetizationService(ProductionMonetizationSettings settings, bool developmentBuild, Func<string, bool> isConsumable)
            : this(CreateDefaultAds(settings, developmentBuild), CreateDefaultStore(settings), isConsumable)
        {
        }

        public UnityMonetizationService(IRewardedAdProvider ads, IStoreProvider store, Func<string, bool> isConsumable)
        {
            this.ads = ads ?? new NoRewardedAdProvider();
            this.store = store ?? new NoStoreProvider();
            this.isConsumable = isConsumable ?? (_ => true);
        }

        public static IRewardedAdProvider CreateDefaultAds(ProductionMonetizationSettings settings, bool developmentBuild)
        {
#if GOLDENCOOP_ADMOB
            return new AdMobRewardedAdProvider(settings, developmentBuild);
#else
            return new NoRewardedAdProvider();
#endif
        }

        public static IStoreProvider CreateDefaultStore(ProductionMonetizationSettings settings)
        {
#if GOLDENCOOP_UNITY_IAP
            return new UnityIapStoreProvider(settings);
#else
            return new NoStoreProvider();
#endif
        }

        public string ProviderName => $"{ads.Name} + {store.Name}";
        public bool IsInitialized { get; private set; }

        public event Action<PurchaseResult> OnDeferredPurchaseResolved
        {
            add => store.OnDeferredPurchaseResolved += value;
            remove => store.OnDeferredPurchaseResolved -= value;
        }

        public event Action<string[]> OnOwnedProductsFetched
        {
            add => store.OnOwnedProductsFetched += value;
            remove => store.OnOwnedProductsFetched -= value;
        }

        public void Initialize(string[] storeProductIds, Action<bool> onComplete)
        {
            // Ads start on their own (after consent) and never hold up the store or the game.
            ads.Initialize();
            store.Initialize(storeProductIds ?? Array.Empty<string>(), isConsumable, ok =>
            {
                IsInitialized = true;
                onComplete?.Invoke(ok);
            });
        }

        public void Update(float deltaTime)
        {
            ads.Update(deltaTime);
            store.Update(deltaTime);
        }

        // ------------------------------------------------------------------ ads

        public bool IsRewardedAdReady(AdPlacement placement) => ads.IsReady;
        public void LoadRewardedAd(AdPlacement placement) => ads.Load();
        public void ShowRewardedAd(AdPlacement placement, Action<AdResult> onComplete) => ads.Show(placement.ToString(), onComplete);

        public bool IsPrivacyOptionsRequired => ads.IsPrivacyOptionsRequired;
        public void ShowPrivacyOptions(Action onClosed) => ads.ShowPrivacyOptions(onClosed);

        // ------------------------------------------------------------------ IAP

        public StoreProductInfo GetProductInfo(string storeProductId) => store.GetProductInfo(storeProductId);
        public void Purchase(string storeProductId, Action<PurchaseResult> onComplete) => store.Purchase(storeProductId, onComplete);
        public void RestorePurchases(Action<RestoreResult> onComplete) => store.RestorePurchases(onComplete);
        public void FinishTransaction(PurchaseResult result) => store.FinishTransaction(result);
    }
}
