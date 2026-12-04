using System;
using System.Collections.Generic;
using GoldenCoop.Data;

namespace GoldenCoop.Monetization
{
    /// <summary>
    /// Production monetization service: the place where real SDKs plug in.
    ///
    /// It compiles with no SDK installed and fails gracefully (ads "not ready", purchases fail with a
    /// friendly message), so the game is never blocked. Gameplay never depends on monetization.
    ///
    /// Integration checklist:
    ///   ADS (choose one):
    ///     a) Unity LevelPlay (ironSource): install "Ads Mediation" package, add scripting define GOLDENCOOP_LEVELPLAY.
    ///     b) Google Mobile Ads (AdMob): install the GoogleMobileAds Unity plugin, add define GOLDENCOOP_ADMOB.
    ///   IAP (choose one):
    ///     a) Unity IAP (com.unity.purchasing): add define GOLDENCOOP_UNITY_IAP.
    ///     b) RevenueCat (Purchases-Unity): add define GOLDENCOOP_REVENUECAT.
    ///   Then fill in the TODO blocks below. Keep all callbacks routed through the provided Action
    ///   parameters; MonetizationManager handles main-thread marshalling, rewards and the transaction log.
    ///
    /// IMPORTANT for production: validate receipts server-side (or with the IAP package's
    /// CrossPlatformValidator / RevenueCat entitlements) before granting, and only call
    /// ConfirmPendingPurchase after the reward has been persisted (MonetizationManager saves immediately).
    /// </summary>
    public sealed class UnityMonetizationService : IMonetizationService
    {
        // ---- Ad unit ids per platform. TODO: replace with your real ids (keep test ids for dev builds!).
#if UNITY_ANDROID
        private const string RewardedAdUnitId = "ca-app-pub-3940256099942544/5224354917"; // Google's public TEST id
        private const string LevelPlayAppKey = "TODO_ANDROID_APP_KEY";
#elif UNITY_IOS
        private const string RewardedAdUnitId = "ca-app-pub-3940256099942544/1712485313"; // Google's public TEST id
        private const string LevelPlayAppKey = "TODO_IOS_APP_KEY";
#else
        private const string RewardedAdUnitId = "unused";
        private const string LevelPlayAppKey = "unused";
#endif

        private readonly Dictionary<string, StoreProductInfo> products = new Dictionary<string, StoreProductInfo>();
        private Action<AdResult> pendingAdCallback;
        private bool adLoaded;

        public string ProviderName => "Unity (production)";
        public bool IsInitialized { get; private set; }
        public event Action<PurchaseResult> OnDeferredPurchaseResolved;

        public void Initialize(string[] storeProductIds, Action<bool> onComplete)
        {
            foreach (var id in storeProductIds)
                products[id] = new StoreProductInfo { StoreProductId = id, Available = false };

#if GOLDENCOOP_LEVELPLAY
            // TODO(LevelPlay): initialize mediation and register rewarded callbacks.
            // LevelPlay.Init(LevelPlayAppKey);
            // LevelPlay.OnInitSuccess += _ => { CreateRewardedAd(); };
            // rewardedAd = new LevelPlayRewardedAd(RewardedAdUnitId);
            // rewardedAd.OnAdLoaded += _ => adLoaded = true;
            // rewardedAd.OnAdRewarded += (info, reward) => rewardEarned = true;
            // rewardedAd.OnAdClosed += _ => { Complete(rewardEarned ? AdResult.Completed : AdResult.Skipped); rewardEarned = false; rewardedAd.LoadAd(); };
            // rewardedAd.OnAdDisplayFailed += (_, err) => Complete(AdResult.Failed);
#elif GOLDENCOOP_ADMOB
            // TODO(AdMob):
            // MobileAds.Initialize(status => { LoadRewardedAd(AdPlacement.ProductionBoost); });
            // In LoadRewardedAd: RewardedAd.Load(RewardedAdUnitId, new AdRequest(), (ad, error) => { if (error == null) { rewardedAd = ad; adLoaded = true; } });
            // In ShowRewardedAd: rewardedAd.Show(reward => rewardEarned = true);
            //   rewardedAd.OnAdFullScreenContentClosed += () => Complete(rewardEarned ? AdResult.Completed : AdResult.Skipped);
            //   rewardedAd.OnAdFullScreenContentFailed += err => Complete(AdResult.Failed);
            // NOTE: AdMob callbacks can arrive on a background thread on Android; MonetizationManager
            // already marshals them to the main thread, so do not touch Unity objects here.
#endif

#if GOLDENCOOP_UNITY_IAP
            // TODO(Unity IAP v5):
            // var store = UnityIAPServices.StoreController();
            // store.OnProductsFetched += fetched => { foreach (var p in fetched) products[p.definition.id] = new StoreProductInfo {
            //     StoreProductId = p.definition.id, LocalizedPrice = p.metadata.localizedPriceString, LocalizedTitle = p.metadata.localizedTitle, Available = true }; };
            // store.OnPurchasePending += order => { /* validate receipt, then */ pendingPurchaseCallback?.Invoke(ToResult(order)); store.ConfirmPurchase(order); };
            // store.OnPurchaseFailed += failed => pendingPurchaseCallback?.Invoke(PurchaseResult.Fail(id, PurchaseStatus.Failed, failed.Details));
            // await store.Connect(); store.FetchProducts(storeProductIds.Select(id => new ProductDefinition(id, IsConsumable(id) ? ProductType.Consumable : ProductType.NonConsumable)).ToList());
#elif GOLDENCOOP_REVENUECAT
            // TODO(RevenueCat): configure Purchases with your public SDK key, then:
            // purchases.GetProducts(storeProductIds, (list, error) => { /* fill products dictionary */ });
#endif

            // Without SDKs we still report success so the UI shows "unavailable" states instead of hanging.
            IsInitialized = true;
            onComplete?.Invoke(true);
        }

        public void Update(float deltaTime)
        {
            // SDKs drive their own callbacks; nothing to tick here.
        }

        // ------------------------------------------------------------------ ads

        public bool IsRewardedAdReady(AdPlacement placement)
        {
#if GOLDENCOOP_LEVELPLAY || GOLDENCOOP_ADMOB
            return adLoaded; // TODO: return rewardedAd != null && rewardedAd.IsAdReady() / CanShowAd()
#else
            return false;
#endif
        }

        public void LoadRewardedAd(AdPlacement placement)
        {
            // TODO: rewardedAd.LoadAd() (LevelPlay) or RewardedAd.Load(...) (AdMob).
            // Placement names can be passed to the SDK for per-placement analytics/capping:
            // placement.ToString() -> "ProductionBoost", "GrainRefill", "OrderRush", "OfflineDouble".
        }

        public void ShowRewardedAd(AdPlacement placement, Action<AdResult> onComplete)
        {
            if (!IsRewardedAdReady(placement))
            {
                LoadRewardedAd(placement);
                onComplete?.Invoke(AdResult.NotReady);
                return;
            }
            pendingAdCallback = onComplete;
            adLoaded = false;
            // TODO: rewardedAd.ShowAd(placement.ToString()); then call Complete(...) from SDK callbacks.
            Complete(AdResult.Failed);
        }

        private void Complete(AdResult result)
        {
            var cb = pendingAdCallback;
            pendingAdCallback = null;
            cb?.Invoke(result);
        }

        // ------------------------------------------------------------------ IAP

        public StoreProductInfo GetProductInfo(string storeProductId)
            => products.TryGetValue(storeProductId, out var info) ? info : new StoreProductInfo { StoreProductId = storeProductId };

        public void Purchase(string storeProductId, Action<PurchaseResult> onComplete)
        {
#if GOLDENCOOP_UNITY_IAP || GOLDENCOOP_REVENUECAT
            // TODO: store.PurchaseProduct(storeProductId) / purchases.PurchaseProduct(storeProductId, callback)
            // and invoke onComplete from the store callbacks with a filled PurchaseResult (incl. TransactionId + Receipt).
            // Deferred (Ask to Buy / slow card) purchases must be reported through OnDeferredPurchaseResolved.
#endif
            onComplete?.Invoke(PurchaseResult.Fail(storeProductId, PurchaseStatus.Failed, "The store isn't available in this build."));
        }

        public void RestorePurchases(Action<RestoreResult> onComplete)
        {
            // TODO(Unity IAP): store.RestoreTransactions((ok, msg) => ...) — iOS only; Google Play restores automatically on Connect.
            // TODO(RevenueCat): purchases.RestorePurchases((customerInfo, error) => ...) and map active entitlements to product ids.
            onComplete?.Invoke(new RestoreResult { Success = false, Message = "Restore isn't available in this build." });
        }

        /// <summary>Call from SDK listeners for purchases completed outside Purchase() (deferred / app restarted mid-purchase).</summary>
        private void RaiseDeferred(PurchaseResult result) => OnDeferredPurchaseResolved?.Invoke(result);
    }
}
