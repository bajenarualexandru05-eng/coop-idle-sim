# Golden Coop Idle

A cozy, mobile-first (portrait 9:16) idle game for **Unity (Android & iOS)**. Chickens lay eggs, eggs are collected, packed into cartons and sold at a roadside stall, and customers place orders. Above the run sit two meta layers: **Prestige** ("Relocate to a New Estate") and **Ascension** ("Ancient Coop Ascension").

* All player-facing text is in English. Code, identifiers and comments are in English too.
* All economy numbers (Cash, rates, costs, carton values, offline earnings, tokens, shards) use `BigDouble`: a double mantissa with a long exponent, range about 10^±9.2e18.
* **First Prestige in about 20–30 minutes.** This is measured by a bot that plays the real game code (see [Docs/BALANCE.md](Docs/BALANCE.md)) and enforced by an EditMode test.

---

## 1. Quick start (about 5 minutes)

1. Create a new **Unity 6 (6000.0 LTS)** project with the *2D (URP)* or *Universal 2D* template. Unity 2022.3 LTS also works; there, add the *TextMeshPro* package.
2. Copy this repository's `Assets/` folder into the project.
3. **Window → TextMeshPro → Import TMP Essential Resources.**
4. **Golden Coop → 1. Create Default Game Data.** This writes every tuned ScriptableObject to `Assets/GameData/`.
5. **Golden Coop → 2. Build Main Scene.** This generates `Assets/Scenes/Main.unity` with the complete, wired UI, row prefabs in `Assets/Prefabs/UI/`, portrait orientation and the build-settings entry.
6. Set the Game view to **1080×1920 (portrait)** and press **Play**.

You can skip step 4: if no `GameDatabase` is assigned, the bootstrapper falls back to the same defaults built in code (`DefaultGameContent`).

**Developer tools**: tap **Menu → Developer Tools**. This works in the Editor and in development builds only. It has:
* fast-forward +5m / +15m / +1h,
* speed x1–x30,
* "Away 2h", which shows the offline popup,
* ad outcome (Complete / Skip / Fail / NoFill / Random) and IAP outcome (Succeed / Cancel / Fail / Pending),
* "Store owns packs", to test Restore,
* currency grants and a pacing report.

---

## 2. Folder structure

```
Assets/
├─ Scripts/                          GoldenCoop.Runtime.asmdef
│  ├─ Core/                          Engine-independent model (unit-testable)
│  │  ├─ BigDouble.cs                mantissa/exponent number, operators, Pow/Log10/Floor/Round, geometric costs
│  │  ├─ BigDoubleFormatter.cs       1.20K 3.45M 1.20B 1.50T 1.00aa 1.25ab … zz → scientific; durations
│  │  ├─ GameState.cs                complete mutable state (wallet, run, prestige, ascension, boosts, IAP, stats)
│  │  ├─ GameSession.cs              composition root of all gameplay systems; Tick/Advance
│  │  ├─ GameEvents.cs               instance event hub (UI listens, systems raise)
│  │  ├─ GameClock.cs                UTC clock (+debug offset) and ManualClock for tests
│  │  └─ Unity/                      Unity composition root
│  │     ├─ GameBootstrapper.cs      load/create save → offline → monetization → UI
│  │     ├─ SimulationLoop.cs        fixed-step ticks, throttled autosave, pause/resume/quit, fast-forward
│  │     ├─ GameContext.cs           what the UI receives
│  │     └─ MainThreadQueue.cs       marshals SDK callbacks to the main thread
│  ├─ Data/
│  │  ├─ GameEnums.cs                StatType, StatModifier, breed traits, perks, ad placements…
│  │  ├─ DefaultGameContent.cs       the tuned content in code (assets, fallback, simulation)
│  │  └─ ScriptableObjects/          GameDatabase, BalanceConfig, Breed, Carton, PipelineStage, Upgrade,
│  │                                 PrestigeUpgrade, Estate, AscensionPerk, OrderTemplate, ShopProduct, GemOffer
│  ├─ Economy/                       StatSheet, ProductionModel, PipelineSystem, PurchaseService, Wallet,
│  │                                 OrderSystem, BoostService, GemShopService
│  ├─ Progression/                   PrestigeAscensionSystem, OfflineProgressCalculator, PacingSimulator
│  ├─ Monetization/                  IMonetizationService, MockMonetizationService, UnityMonetizationService,
│  │  │                              MonetizationManager (rewards, fulfillment, transaction log), types
│  │  ├─ AdMob/                      AdMobRewardedAdProvider (rewarded ads + UMP consent)
│  │  └─ UnityIap/                   UnityIapStoreProvider (Unity IAP 5 purchases, restore)
│  ├─ Persistence/                   SaveData (DTOs), SaveMapper, SaveSystem (atomic write + backup, export/import)
│  ├─ UI/                            UIRoot, TopBarHUD, BottomNavigation, ToastView, BusyOverlay, ConfirmDialog
│  │  ├─ Panels/                     Farm / Coops / Prestige / Shop tabs, WelcomeBack, Settings, Debug
│  │  └─ Views/                      ActionRowView, OrderCardView, CoopBadgeView, FloatingText, ButtonPunch, SafeAreaFitter
│  └─ Editor/                        GoldenCoop.Editor.asmdef: menu, SceneBuilder, BigDouble property drawer
├─ Tests/EditMode/                   62 NUnit tests (BigDouble, formatter, economy, progression, saves, monetization, pacing)
├─ GameData/                         generated ScriptableObject assets (step 4)
├─ Prefabs/UI/                       generated: ActionRow, CoopBadge, FloatingText (step 5)
└─ Scenes/Main.unity                 generated (step 5)
Docs/BALANCE.md                      pacing results, formulas and tuning knobs
```

**Dependency direction:** `Data` ← `Core` model ← `Economy`/`Progression` ← `Persistence`/`Monetization` ← `Core/Unity` + `UI`. Gameplay code never references UI or SDKs. The same `GameSession` runs in the Editor, on device, in the EditMode tests and in the headless pacing simulation.

---

## 3. Scene & UI wiring plan

`Golden Coop → 2. Build Main Scene` produces this hierarchy and wires every serialized field. It is a single scene with no runtime `Find` calls.

```
Main Camera                     solid cream background
EventSystem                     InputSystemUIInputModule if the Input System package is active, else StandaloneInputModule
Game                            GameBootstrapper (database, simulationLoop, uiRoot) + SimulationLoop
Canvas                          Screen Space Overlay, CanvasScaler 1080×1920 match 0.5, UIRoot
├─ Background
├─ SafeArea                     SafeAreaFitter (notches / home indicator)
│  ├─ TopBar (230px)            TopBarHUD: Cash, $/s, Gems button → Shop, Menu, grain bar, tokens, 2x timer
│  ├─ TabContent                each tab = ScrollRect → Content (VerticalLayoutGroup + ContentSizeFitter)
│  │  ├─ FarmTab                FarmTabController
│  │  │    EstateCard (estate name, Prestige progress bar, shortcut) · Coop Yard (CoopBadge per breed, TAP THE COOP)
│  │  │    Egg Line (nest fill, Nests/Tray/Cartons + Collect/Pack/Sell tap buttons, bottleneck hint)
│  │  │    Grain & Boosts (Fill Silo, Free Grain (Ad) when low, 2x Boost (Ad)) · Customer Orders (3 OrderCards)
│  │  ├─ CoopsTab               CoopsTabController: Buy x1/x10/x100/MAX · Coops & Chickens · Egg Line & Managers · Cartons · Farm Upgrades
│  │  ├─ PrestigeTab            PrestigeTabController: Prestige card (live preview + formula) · Estates · Prestige Upgrades · Ascension card · Perks
│  │  └─ ShopTab                ShopTabController: Gem Packs & Starter Pack (IAP) · Restore · Free Rewards (ads) · Gem Shop · transaction log
│  └─ BottomNav (190px)         BottomNavigation: Farm | Coops | Prestige | Shop (+ "!" badges)
├─ Toast                        ToastView (queued, non-blocking)
├─ WelcomeBackPopup             Claim (1x) / Watch Ad: x2
├─ SettingsPopup                notation, sound, export/import (clipboard + text field), restore, developer tools, hard reset
├─ DebugPanel                   dev builds only
├─ ConfirmDialog                Prestige / Ascend / Import / Hard Reset (two-step)
└─ BusyOverlay                  blocks input while an ad plays or the store is busy
```

**Rows:** one generic `ActionRowView` prefab renders breeds, stages, cartons, upgrades, estates, perks, IAP products, ad rewards and gem offers. It has an icon, title, subtitle, info line, progress bar, badge, a primary button and an optional secondary button. To restyle the game, edit `Assets/Prefabs/UI/ActionRow.prefab` and the colours in `SceneBuilder`.

**Refresh model:** `SimulationLoop` ticks the game 10×/s. `UIRoot` refreshes only *visible* panels 5×/s, and labels are assigned only when their text changes, which keeps GC and TMP rebuilds low on mobile.

**Wiring by hand instead:** every controller exposes `[SerializeField]` fields with descriptive names (e.g. `FarmTabController.collectButton`). `UIRoot` needs the 4 tabs + HUD + navigation + overlays. `GameBootstrapper` needs `SimulationLoop` and `UIRoot`; `database` is optional.

---

## 4. Gameplay systems

| System | What it does |
|---|---|
| `ProductionModel` | Pure rate calculation: lay rate per breed (milestones x2 at 25/50/100…, Well-Fed x1.5, boost x2, traits), Golden/Exotic egg expected value, stage capacities, steady-state flow = min(lay, collect, pack, sell), **bottleneck**, income/s. Used by the tick, offline progress, orders, UI and the pacing bot. |
| `PipelineSystem` | Per tick: grain regrow/eat → lay into nests (hens pause when nests are full) → collect → pack (best carton) → sell. Taps: coop (bonus eggs) and stage taps (instantly process 1 s of full capacity). |
| Stages & managers | Collect / Pack / Stall run at 50% without their **Automation Manager**, 100% with one. Stall capacity is in cartons/s, so bigger cartons sell more eggs per sale. |
| Grain | Optional booster, never a blocker: an empty silo only removes the Well-Fed bonus. It regrows passively; Fill Silo costs about 20 s of income; free refill via an ad when low. |
| `OrderSystem` | Up to 3 orders (any eggs / a specific breed / Golden eggs). Sizes and rewards are in "seconds of current production", so they scale forever. Tap Deliver for Cash (+ sometimes Gems). Optional Rush ad. |
| Breeds | Rustic Brown (grain-efficient), Early Bird (fast layer), Jumbo Speckled (heavy eggs), Golden Crest (12% Golden eggs), Phoenix Mystic (unlocked after the first Prestige; +10% value per other milestone). |
| `PrestigeAscensionSystem` | Tokens = ⌊10·(runCash/$3M)^0.5⌋; each lifetime token +2% All Income. Estates (Grain Valley → Orchard Hill → Golden Plains) and 11 Prestige upgrades. Ascension (6 Prestiges + 1,500 tokens): Shards = ⌊3·(tokens/1500)^0.5⌋, +10% All Income per lifetime shard, 8 perks (keep managers, Exotic eggs, offline boost, Flock Harmony synergy, start with Grain Valley, keep cartons, x2 income, more tokens). |
| `StatSheet` | Folds every modifier source into `(base + additive) × multiplicative` per `StatType`; rebuilt lazily on `StatsInvalidated`. |

---

## 5. Persistence & offline progress

* `SaveSystem` writes JSON to `Application.persistentDataPath/goldencoop_save.json`. It writes a temp file first, then copies the previous save to `.bak.json`, then replaces the primary. If the primary is unreadable, loading falls back to the backup.
* **BigDouble precision:** every BigDouble is stored as a round-trip string (`"1.2345678901234567e4321"`). This is tested bit-for-bit.
* **When it saves:** autosave every 30 s; immediately after purchases, Prestige, Ascension and settings changes; on `OnApplicationPause(true)` and `OnApplicationQuit`.
* **Export / Import:** `GCI1:` + base64(gzip(json)), copied to the clipboard. Imports are validated, and saves from a newer game version are rejected. `SaveMigrations` is the hook for future format versions.
* **Hard reset:** two-step confirmation. Purchases come back through Restore Purchases.
* **Offline progress:** uses UTC unix timestamps, so time-zone changes don't matter, and a clock set backwards earns nothing. The steady-state model is split into a Well-Fed phase and a hungry phase. The cap is 8 h, extendable to 24 h by *Sweet Dreams* and *Dreaming Coop*; efficiency is 50% base, up to 100% with *Dreaming Coop*. The Welcome Back popup offers Claim (1x) or an optional ad for x2. Absences under 60 s, and resumes right after an ad, are credited silently. Backgrounding the app with the popup open auto-claims 1x, so nothing is lost.

---

## 6. Monetization architecture

```
UI ──▶ MonetizationManager ──▶ IMonetizationService
        (rewards, NoAds,          ├─ MockMonetizationService   Editor / dev builds; outcomes from the Debug Panel
         dedupe, log, save)       └─ UnityMonetizationService  release builds
                                       ├─ IRewardedAdProvider: AdMobRewardedAdProvider (GOLDENCOOP_ADMOB)
                                       └─ IStoreProvider:      UnityIapStoreProvider   (GOLDENCOOP_UNITY_IAP)
                                       (defines set automatically when the packages are installed)
```

* **Rewarded ads** (`AdPlacement`): **2x Egg & Stall Boost** (+30 min, stacks to 4 h). **Grain Refill** (when grain < 25%). **Instant Order Rush**. **Offline x2**. Grain Refill and Order Rush share a 2-minute cooldown.
* **IAP:** Handful of Gems (80), Basket of Gems (500), Farmer's Chest (1,200), and the one-time **Starter Pack: No Ads + Auto-Collector + 300 Gems**.
* **No Ads:** the reward buttons grant their reward instantly, without a video.
* **Auto-Collector:** a permanent Collector Manager that survives every reset.
* **Purchase flow:** busy overlay → store callback → `MainThreadQueue` → fulfill → save to disk → `FinishTransaction` (the store's confirm). Each transaction id is granted only once, and a purchase is never confirmed before it is saved, so a crash mid-purchase can't lose it. Pending (Ask-to-Buy) purchases are granted later through `OnDeferredPurchaseResolved`. Restore, and the automatic check at launch, re-grant entitlements (No Ads, Auto-Collector) but never consumable Gems.
* **Consent:** AdMob starts only after Google's UMP consent flow allows it; **Settings → Privacy Settings** appears where the law requires it.
* **Player-safety rules (enforced in code):**
  * Ads only play when the player taps an opt-in reward button. There are no interstitials.
  * Failed or skipped ads show a friendly toast and grant nothing, and gameplay continues.
  * Every paid item is a convenience: the pacing tests reach Prestige with zero Gems or ads.
* **Going live:** follow [`Docs/MONETIZATION_SETUP.md`](Docs/MONETIZATION_SETUP.md):
  1. Install Unity IAP 5 and Google Mobile Ads 11.3+ from the Package Manager.
  2. Set the AdMob App IDs and rewarded ad unit IDs (the defaults are Google's public *test* units).
  3. Publish the consent messages in AdMob.
  4. Create the four products in both stores.
  5. Optionally enable receipt validation.

---

## 7. Tests & tools

* **Unity Test Runner → EditMode:** 62 tests:
  * `BigDouble` math, round-trip and formatting,
  * economy, Prestige, Ascension and perks,
  * offline caps and the clock set backwards,
  * save round-trip, backup fallback, export/import,
  * mock ads, purchases, pending purchases, Restore, and the real-store contract (grant, save, then confirm),
  * the **pacing contract**: a casual player reaches the first Prestige in 20–30 min.
* **Without Unity / in CI:** `dotnet test Tools/HeadlessTests` runs the same EditMode tests with the .NET 8 SDK. It compiles the engine-independent code against a small `UnityEngine` stand-in (`UnityShim.cs`); MonoBehaviours, UI and Editor code are only checked in Unity. GitHub Actions (`.github/workflows/tests.yml`) runs it on every push to `main` and every pull request, and uploads the results as a `.trx` file.
* **Golden Coop → Run Pacing Report:** simulates Active, Mixed, Idle and Casual players and logs a timeline (coop unlocks, managers, cartons, income every 2 min). Run it after changing any balance number.
* **Inspector:** `BigDouble` fields are edited as text (`2.5e6`, `1e300`), with a formatted preview next to them.
