using System;
using System.Collections.Generic;
using UnityEngine;

namespace GoldenCoop.Monetization
{
    public enum ConsentDebugRegion { Off, EEA, RegulatedUSState, Other }

    /// <summary>Who the game is for. Anything but General restricts ad personalization (AdMob AgeRestrictedTreatment).</summary>
    public enum AdAudience { General, Teen, Child }

    /// <summary>
    /// Settings for the real SDKs, edited on the GameBootstrapper. The AdMob App IDs are NOT here:
    /// they go in Assets > Google Mobile Ads > Settings, because they are written into the native app manifest.
    /// </summary>
    [Serializable]
    public sealed class ProductionMonetizationSettings
    {
        public const string GoogleTestRewardedAndroid = "ca-app-pub-3940256099942544/5224354917";
        public const string GoogleTestRewardedIos = "ca-app-pub-3940256099942544/1712485313";

        [Header("AdMob rewarded ad units")]
        [Tooltip("Your Android rewarded ad unit id from the AdMob console. Starts as Google's public test unit.")]
        public string androidRewardedAdUnitId = GoogleTestRewardedAndroid;
        [Tooltip("Your iOS rewarded ad unit id from the AdMob console. Starts as Google's public test unit.")]
        public string iosRewardedAdUnitId = GoogleTestRewardedIos;
        [Tooltip("Development builds always use Google's test units, so your own account never serves real ads to you.")]
        public bool useTestAdUnitsInDevelopmentBuilds = true;
        [Tooltip("Hashed device ids (printed in the device log by the Google Mobile Ads SDK) that always get test ads.")]
        public List<string> testDeviceIds = new List<string>();

        [Header("Consent (Google UMP)")]
        [Tooltip("Development builds only: pretend the device is in this region, to test the consent form.")]
        public ConsentDebugRegion consentDebugRegion = ConsentDebugRegion.Off;
        [Tooltip("Set to Teen or Child if the game is directed at minors. This limits ad personalization.")]
        public AdAudience audience = AdAudience.General;

        [Header("Ad loading")]
        [Tooltip("First retry after a failed load, in seconds. Doubles on each failure.")]
        public float loadRetryBaseSeconds = 2f;
        [Tooltip("Longest wait between load retries, in seconds.")]
        public float loadRetryMaxSeconds = 64f;

        [Header("Store")]
        [Tooltip("Seconds to wait for the store to answer a Restore Purchases request.")]
        public float restoreTimeoutSeconds = 30f;

        public string RewardedAdUnitId(bool developmentBuild)
        {
#if UNITY_IOS
            string configured = iosRewardedAdUnitId, test = GoogleTestRewardedIos;
#else
            string configured = androidRewardedAdUnitId, test = GoogleTestRewardedAndroid;
#endif
            if (developmentBuild && useTestAdUnitsInDevelopmentBuilds) return test;
            return string.IsNullOrWhiteSpace(configured) ? test : configured.Trim();
        }

        public bool UsesGoogleTestUnits(bool developmentBuild)
            => RewardedAdUnitId(developmentBuild).StartsWith("ca-app-pub-3940256099942544/", StringComparison.Ordinal);
    }
}
