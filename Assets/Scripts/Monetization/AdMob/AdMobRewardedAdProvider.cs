#if GOLDENCOOP_ADMOB
using System;
using System.Collections.Generic;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace GoldenCoop.Monetization
{
    /// <summary>
    /// Rewarded videos through Google Mobile Ads (AdMob), with Google's User Messaging Platform (UMP) for consent.
    ///
    /// Flow (Google's recommended order):
    ///  1. Update consent info, show the consent form if the region requires it (EEA, UK, regulated US states).
    ///  2. Start the Mobile Ads SDK only once ConsentInformation.CanRequestAds() is true.
    ///  3. Keep one rewarded ad preloaded; reload after every show and retry failed loads with exponential backoff.
    ///
    /// SDK callbacks can arrive on a background thread (Android), so every one is moved to Unity's main thread
    /// with MobileAdsEventExecutor.ExecuteInUpdate before it touches any state.
    /// Requires Google Mobile Ads for Unity 11.3.0 or newer. Compiled only with the GOLDENCOOP_ADMOB define,
    /// which the runtime asmdef sets when com.google.ads.mobile is installed.
    /// </summary>
    public sealed class AdMobRewardedAdProvider : IRewardedAdProvider
    {
        /// <summary>If the reward callback has not arrived this long after the ad closed, the ad counts as skipped.</summary>
        private const float RewardGraceSeconds = 0.5f;

        private readonly ProductionMonetizationSettings settings;
        private readonly bool developmentBuild;
        private readonly string adUnitId;

        private RewardedAd loadedAd;
        private bool sdkStarting;
        private bool sdkReady;
        private bool loading;
        private int consecutiveLoadFailures;
        private float clock;
        private float retryAt = -1f;

        // The ad currently on screen.
        private Action<AdResult> showCallback;
        private bool rewardEarned;
        private bool closed;
        private float closedAt;

        public AdMobRewardedAdProvider(ProductionMonetizationSettings settings, bool developmentBuild)
        {
            this.settings = settings ?? new ProductionMonetizationSettings();
            this.developmentBuild = developmentBuild;
            adUnitId = this.settings.RewardedAdUnitId(developmentBuild);
        }

        public string Name => "AdMob";
        public bool IsReady => loadedAd != null && loadedAd.CanShowAd();

        public bool IsPrivacyOptionsRequired
            => ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

        // ------------------------------------------------------------------ startup

        public void Initialize()
        {
            if (!developmentBuild && settings.UsesGoogleTestUnits(false))
                Debug.LogWarning("[AdMob] Release build is using Google's TEST ad unit. Set your real rewarded ad unit ids on the GameBootstrapper.");

            var request = new ConsentRequestParameters { TagForUnderAgeOfConsent = settings.audience != AdAudience.General };
            if (developmentBuild && settings.consentDebugRegion != ConsentDebugRegion.Off)
            {
                request.ConsentDebugSettings = new ConsentDebugSettings
                {
                    DebugGeography = ToDebugGeography(settings.consentDebugRegion),
                    TestDeviceHashedIds = new List<string>(settings.testDeviceIds),
                };
            }

            // Consent obtained in an earlier session lets ads start right away, in parallel with the update.
            StartSdkIfAllowed();

            ConsentInformation.Update(request, updateError => OnMain(() =>
            {
                if (updateError != null)
                {
                    Debug.LogWarning($"[AdMob] Consent info update failed ({updateError.ErrorCode}): {updateError.Message}");
                    StartSdkIfAllowed();
                    return;
                }

                ConsentForm.LoadAndShowConsentFormIfRequired(formError => OnMain(() =>
                {
                    if (formError != null)
                        Debug.LogWarning($"[AdMob] Consent form error ({formError.ErrorCode}): {formError.Message}");
                    StartSdkIfAllowed();
                }));
            }));
        }

        private void StartSdkIfAllowed()
        {
            if (sdkStarting || !ConsentInformation.CanRequestAds()) return;
            sdkStarting = true;

            var config = new RequestConfiguration();
            if (settings.testDeviceIds.Count > 0) config.TestDeviceIds = new List<string>(settings.testDeviceIds);
            if (settings.audience == AdAudience.Teen) config.AgeRestrictedTreatment = AgeRestrictedTreatment.Teen;
            if (settings.audience == AdAudience.Child) config.AgeRestrictedTreatment = AgeRestrictedTreatment.Child;
            MobileAds.SetRequestConfiguration(config);

            MobileAds.Initialize(_ => OnMain(() =>
            {
                sdkReady = true;
                Debug.Log($"[AdMob] SDK ready. Rewarded unit: {adUnitId}");
                Load();
            }));
        }

        // ------------------------------------------------------------------ loading

        public void Load()
        {
            if (!sdkReady || loading || IsReady || showCallback != null) return;
            loading = true;
            retryAt = -1f;

            RewardedAd.Load(adUnitId, new AdRequest(), (ad, error) => OnMain(() =>
            {
                loading = false;
                if (error != null || ad == null)
                {
                    consecutiveLoadFailures++;
                    float delay = Mathf.Min(settings.loadRetryMaxSeconds,
                        settings.loadRetryBaseSeconds * Mathf.Pow(2f, consecutiveLoadFailures - 1));
                    retryAt = clock + delay;
                    Debug.Log($"[AdMob] Rewarded load failed ({error?.GetCode()}): {error?.GetMessage()}. Retrying in {delay:0}s.");
                    return;
                }

                consecutiveLoadFailures = 0;
                loadedAd?.Destroy();
                loadedAd = ad;
            }));
        }

        // ------------------------------------------------------------------ showing

        public void Show(string placement, Action<AdResult> onComplete)
        {
            if (showCallback != null) { onComplete?.Invoke(AdResult.Failed); return; }
            if (!IsReady) { Load(); onComplete?.Invoke(AdResult.NotReady); return; }

            var ad = loadedAd;
            loadedAd = null;
            showCallback = onComplete;
            rewardEarned = false;
            closed = false;

            ad.OnAdFullScreenContentClosed += () => OnMain(() =>
            {
                closed = true;
                closedAt = clock;
                ad.Destroy();
                // Finished in Update(): on some devices the reward callback arrives just after the close callback.
            });
            ad.OnAdFullScreenContentFailed += adError => OnMain(() =>
            {
                Debug.LogWarning($"[AdMob] Rewarded show failed ({adError?.GetCode()}): {adError?.GetMessage()}");
                ad.Destroy();
                Finish(AdResult.Failed);
            });

            try
            {
                ad.Show(_ => OnMain(() => rewardEarned = true));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                ad.Destroy();
                Finish(AdResult.Failed);
            }
        }

        private void Finish(AdResult result)
        {
            var callback = showCallback;
            showCallback = null;
            closed = false;
            callback?.Invoke(result);
            Load(); // preload the next one
        }

        public void Update(float deltaTime)
        {
            clock += deltaTime;

            if (showCallback != null && closed && (rewardEarned || clock - closedAt >= RewardGraceSeconds))
                Finish(rewardEarned ? AdResult.Completed : AdResult.Skipped);

            if (retryAt >= 0f && clock >= retryAt) Load();
        }

        // ------------------------------------------------------------------ privacy

        public void ShowPrivacyOptions(Action onClosed)
        {
            ConsentForm.ShowPrivacyOptionsForm(error => OnMain(() =>
            {
                if (error != null) Debug.LogWarning($"[AdMob] Privacy options form error ({error.ErrorCode}): {error.Message}");
                StartSdkIfAllowed();
                onClosed?.Invoke();
            }));
        }

        /// <summary>Runs an SDK callback on Unity's main thread, during the next Update.</summary>
        private static void OnMain(Action action) => MobileAdsEventExecutor.ExecuteInUpdate(action);

        private static DebugGeography ToDebugGeography(ConsentDebugRegion region)
        {
            switch (region)
            {
                case ConsentDebugRegion.EEA: return DebugGeography.EEA;
                case ConsentDebugRegion.RegulatedUSState: return DebugGeography.RegulatedUSState;
                case ConsentDebugRegion.Other: return DebugGeography.Other;
                default: return DebugGeography.Disabled;
            }
        }
    }
}
#endif
