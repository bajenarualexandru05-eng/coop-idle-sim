# Going live with AdMob and Unity IAP

The game ships with working integrations for:

| Part | SDK | Code |
|---|---|---|
| Rewarded videos + consent | Google Mobile Ads for Unity **11.3.0 or newer** (tested against 11.7.0), with Google's User Messaging Platform (UMP) | `Assets/Scripts/Monetization/AdMob/AdMobRewardedAdProvider.cs` |
| In-app purchases | Unity IAP **5.x** (`com.unity.purchasing`, tested against 5.6.1) | `Assets/Scripts/Monetization/UnityIap/UnityIapStoreProvider.cs` |

Both files compile only when their package is installed. `GoldenCoop.Runtime.asmdef` sets the defines `GOLDENCOOP_ADMOB` and `GOLDENCOOP_UNITY_IAP` automatically when the packages are installed through the Package Manager. Without them the game still builds: ads are never ready, purchases fail politely, and prices show their fallback labels.

The Editor and development builds use `MockMonetizationService` by default, so you can test every flow without the SDKs or a store account. See the switches on **GameBootstrapper → Monetization**.

---

## 1. Install the packages

**Unity IAP:** *Window → Package Manager → Unity Registry → In-App Purchasing* (5.0 or newer).

**Google Mobile Ads:** add the OpenUPM scoped registry in *Project Settings → Package Manager*:

| Field | Value |
|---|---|
| Name | `OpenUPM` |
| URL | `https://package.openupm.com` |
| Scopes | `com.google` |

Then *Package Manager → My Registries → Google Mobile Ads for Unity*. The External Dependency Manager comes with it; when it asks, let it resolve the Android dependencies.

> If you import Google Mobile Ads as a `.unitypackage` instead, the asmdef cannot detect it. Add `GOLDENCOOP_ADMOB` under *Project Settings → Player → Scripting Define Symbols* for Android and iOS.

After installing, check the Console for `[GoldenCoop] Monetization provider: AdMob + Unity IAP` in a **release** build.

---

## 2. AdMob

1. In the [AdMob console](https://apps.admob.com), create an app for Android and one for iOS, and a **Rewarded** ad unit in each.
2. **App IDs:** *Assets → Google Mobile Ads → Settings*: paste the Android and iOS **App IDs** (`ca-app-pub-…~…`). The app crashes on launch without them.
3. **Ad unit IDs:** select the `GameBootstrapper` in the Main scene, *Monetization → Production Settings*: paste the rewarded **ad unit IDs** (`ca-app-pub-…/…`). They start as Google's public test units.
4. **Test ads:**
   * With *Use Test Ad Units In Development Builds* (on by default), development builds always use Google's test units.
   * Release builds use your units and log a warning if a test unit is still set.
   * Add your phone's hashed device ID to *Test Device Ids* (the SDK prints it in the device log) to get test ads on a release build too.
   * Never click your own live ads.
5. **Consent (GDPR / US state laws):**
   * In AdMob, open *Privacy & messaging* and create a **GDPR message** and, if you need it, a **US state regulations** message.
   * At startup the game asks UMP for consent and shows the form only where the law requires it. It starts the ads SDK only when `CanRequestAds()` allows.
   * **Settings → Privacy Settings** appears automatically for players who must be able to change their choice.
   * To test the form outside the EEA, set *Consent Debug Region* to `EEA` in a development build and add your test device ID.
6. **Audience:** if the game is aimed at children or teens, set *Audience* to `Child` or `Teen`. This sets AdMob's `AgeRestrictedTreatment` and UMP's under-age-of-consent tag.
7. **iOS:**
   * Configure an **IDFA explainer** message in *Privacy & messaging* if you want the App Tracking Transparency prompt, and add `NSUserTrackingUsageDescription` to the iOS settings.
   * Add the `SKAdNetworkItems` list that the Google Mobile Ads settings window offers.
8. **app-ads.txt:** publish the line from the AdMob console on your developer website. Without it, fill rates drop.

**How ads behave in code:**
* One rewarded ad is kept preloaded and reloaded after every show. Failed loads retry after 2, 4, 8 … up to 64 seconds.
* A reward is granted only if the SDK's reward callback fires; closing early counts as skipped.
* Every SDK callback is moved to the main thread (`MobileAdsEventExecutor.ExecuteInUpdate`).
* No Ads owners never see a video: they get the reward instantly. The game never shows interstitials or forced ads.

---

## 3. Unity IAP

1. **Create the products** with exactly these IDs, in both Google Play Console (*Monetize → In-app products*) and App Store Connect (*In-App Purchases*):

   | ID | Type | Grants |
   |---|---|---|
   | `com.goldencoop.gems.handful` | Consumable | 80 Gems |
   | `com.goldencoop.gems.basket` | Consumable | 500 Gems |
   | `com.goldencoop.gems.chest` | Consumable | 1,200 Gems |
   | `com.goldencoop.starterpack` | **Non-consumable** | No Ads + Auto-Collector + 300 Gems |

   The IDs live in the `ShopProductDefinition` assets (`storeProductId`). Change them there if you use other IDs. The product type follows `ShopProductKind`: `GemPack` is consumable and `StarterPack` is non-consumable.
2. **Google Play:**
   * Upload a signed build to an internal testing track. Products cannot be fetched until the app exists on Play.
   * Add your account under *License testing*.
3. **Apple:**
   * Sign the Paid Applications agreement.
   * Test with a Sandbox account, or a StoreKit configuration file in Xcode.
4. **Restore Purchases** is in Settings. Apple requires it.
   * On iOS it calls `RestoreTransactions`.
   * On Google Play it re-fetches the account's purchases.
   * Owned non-consumables are also re-granted automatically at launch (for example after a reinstall). Restores never re-grant Gems.

**How purchases behave in code:**
1. The player taps *Buy*. The store sheet opens, and the game shows a busy overlay.
2. `OnPurchasePending`: the item is granted, the transaction ID is recorded so it can never be granted twice, and the save is written to disk **synchronously**.
3. Only then does the game call `ConfirmPurchase`. If the app dies before that, the store redelivers the order at the next launch, and it is granted then (or just confirmed, if it was already granted).
4. Ask to Buy / slow payments report *Pending* first; the approved purchase arrives later and is granted on its own.
5. Every step is written to the transaction log (*Recent transactions*, at the bottom of the Shop tab).

---

## 4. Receipt validation (recommended)

* **Google Play, on device:** open *Services → In-App Purchasing → Receipt Validation Obfuscator*, paste your Google Play license key, and press *Obfuscate*. This generates `Assets/Scripts/UnityPurchasing/generated/GooglePlayTangle.cs`. Then add the define `GOLDENCOOP_IAP_LOCAL_VALIDATION` for Android. Purchases whose receipt fails the check are not granted and not confirmed; Google refunds unconfirmed purchases after 3 days.
* **Apple:** StoreKit 2 verifies transactions on the device.
* **Strongest:** send `PurchaseResult.Receipt` to your own server (Google Play Developer API / App Store Server API) before granting. The hook point is `MonetizationManager.Fulfill`.

---

## 5. Release checklist

- [ ] Real AdMob **App IDs** in *Google Mobile Ads → Settings*
- [ ] Real **rewarded ad unit IDs** on the `GameBootstrapper` (no warning in the release log)
- [ ] GDPR (and US states, if needed) message published in AdMob *Privacy & messaging*
- [ ] `app-ads.txt` live on your website
- [ ] Four products created and active in both stores, IDs matching
- [ ] `Force Mock Monetization` is **off** on the `GameBootstrapper`
- [ ] Tested on device: watch an ad, skip an ad, buy each product, cancel a purchase, Restore Purchases, kill the app during a purchase and relaunch
- [ ] Optional: receipt validation enabled

## Other networks or stores

`UnityMonetizationService` combines one `IRewardedAdProvider` with one `IStoreProvider`. To use LevelPlay, RevenueCat or anything else, implement the interface (`Monetization/MonetizationProviders.cs`) and pass it to the `UnityMonetizationService` constructor in `GameBootstrapper.CreateMonetization`. Nothing else in the game changes.
