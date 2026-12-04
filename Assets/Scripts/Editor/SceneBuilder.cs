using System;
using GoldenCoop.Core;
using GoldenCoop.Data;
using GoldenCoop.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GoldenCoop.EditorTools
{
    /// <summary>
    /// "Golden Coop > 2. Build Main Scene": generates a complete, wired, portrait (1080x1920) UGUI scene:
    /// Game object (bootstrapper + loop), Canvas with safe area, top bar, four tabs, bottom navigation,
    /// popups, toast, busy overlay, debug panel, and the reusable row/badge/floating-text prefabs.
    /// Everything is plain UGUI + TextMeshPro, so it can be restyled freely afterwards.
    /// </summary>
    public static class SceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string PrefabFolder = "Assets/Prefabs/UI";

        // Warm farm palette.
        private static readonly Color Cream = new Color(0.99f, 0.95f, 0.86f);
        private static readonly Color Card = new Color(1f, 0.98f, 0.93f);
        private static readonly Color Brown = new Color(0.36f, 0.24f, 0.15f);
        private static readonly Color DarkBrown = new Color(0.27f, 0.18f, 0.11f);
        private static readonly Color Ink = new Color(0.25f, 0.17f, 0.1f);
        private static readonly Color Green = new Color(0.42f, 0.66f, 0.3f);
        private static readonly Color Gold = new Color(0.96f, 0.72f, 0.2f);
        private static readonly Color Sky = new Color(0.45f, 0.7f, 0.9f);
        private static readonly Color Red = new Color(0.85f, 0.35f, 0.28f);
        private static readonly Color Purple = new Color(0.55f, 0.45f, 0.85f);
        private static readonly Color Dim = new Color(0f, 0f, 0f, 0.6f);

        private static Sprite roundedSprite;
        private static Sprite plainSprite;

        [MenuItem("Golden Coop/2. Build Main Scene", priority = 2)]
        public static void BuildMainScene()
        {
            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("Golden Coop",
                    "TextMeshPro resources are missing.\n\nUse Window > TextMeshPro > Import TMP Essential Resources, then run this command again.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            roundedSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            plainSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");

            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>($"{GoldenCoopMenu.DataFolder}/GameDatabase.asset");
            if (db == null) db = GoldenCoopMenu.CreateDefaultGameData();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera + EventSystem.
            var camGo = new GameObject("Main Camera", typeof(Camera));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Cream;
            cam.orthographic = true;
            CreateEventSystem();

            // Prefabs.
            GoldenCoopMenu.EnsureFolder(PrefabFolder);
            var rowPrefab = BuildRowPrefab();
            var badgePrefab = BuildCoopBadgePrefab();
            var floatingPrefab = BuildFloatingTextPrefab();

            // Canvas.
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            var uiRoot = canvasGo.AddComponent<UIRoot>();

            var bg = Img("Background", canvasGo.transform, Cream, plain: true);
            Stretch(bg.rectTransform);

            var safe = Rect("SafeArea", canvasGo.transform);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            const float topH = 230f, navH = 190f;
            var hud = BuildTopBar(safe, topH);
            var content = Rect("TabContent", safe);
            content.anchorMin = Vector2.zero; content.anchorMax = Vector2.one;
            content.offsetMin = new Vector2(0, navH); content.offsetMax = new Vector2(0, -topH);

            var farm = BuildFarmTab(content, badgePrefab, floatingPrefab);
            var coops = BuildCoopsTab(content, rowPrefab);
            var prestige = BuildPrestigeTab(content, rowPrefab);
            var shop = BuildShopTab(content, rowPrefab);
            var nav = BuildBottomNav(safe, navH);

            // Overlays (later siblings draw on top).
            var toast = BuildToast(canvasGo.transform);
            var welcome = BuildWelcomeBack(canvasGo.transform);
            var settings = BuildSettings(canvasGo.transform);
            var debug = BuildDebugPanel(canvasGo.transform);
            var confirm = BuildConfirm(canvasGo.transform);
            var busy = BuildBusyOverlay(canvasGo.transform);

            Wire(uiRoot, "hud", hud);
            Wire(uiRoot, "navigation", nav);
            Wire(uiRoot, "farmTab", farm);
            Wire(uiRoot, "coopsTab", coops);
            Wire(uiRoot, "prestigeTab", prestige);
            Wire(uiRoot, "shopTab", shop);
            Wire(uiRoot, "welcomeBack", welcome);
            Wire(uiRoot, "confirmDialog", confirm);
            Wire(uiRoot, "settings", settings);
            Wire(uiRoot, "debugPanel", debug);
            Wire(uiRoot, "toast", toast);
            Wire(uiRoot, "busyOverlay", busy);

            // Game object: bootstrapper + simulation loop.
            var game = new GameObject("Game");
            var loop = game.AddComponent<SimulationLoop>();
            var boot = game.AddComponent<GameBootstrapper>();
            Wire(boot, "database", db);
            Wire(boot, "simulationLoop", loop);
            Wire(boot, "uiRoot", uiRoot);

            GoldenCoopMenu.EnsureFolder("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);
            ConfigurePlayerSettings();
            Debug.Log("[GoldenCoop] Main scene built at " + ScenePath + ". Press Play!");
        }

        // =============================================================== sections

        private static TopBarHUD BuildTopBar(Transform parent, float height)
        {
            var bar = Img("TopBar", parent, Brown);
            var rt = bar.rectTransform;
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(0, height); rt.anchoredPosition = Vector2.zero;
            var hud = bar.gameObject.AddComponent<TopBarHUD>();

            var cash = Text("Cash", bar.transform, "$0", 72, Color.white, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(cash.rectTransform, new Vector2(0, 1), new Vector2(40, -20), new Vector2(620, 90));
            var income = Text("Income", bar.transform, "$0/s", 38, Gold, TextAlignmentOptions.Left);
            Place(income.rectTransform, new Vector2(0, 1), new Vector2(40, -108), new Vector2(520, 50));

            var gems = Btn("GemsButton", bar.transform, "0", Sky, out var gemsLabel, 40);
            Place((RectTransform)gems.transform, new Vector2(1, 1), new Vector2(-190, -24), new Vector2(250, 80));
            var settingsBtn = Btn("SettingsButton", bar.transform, "Menu", DarkBrown, out _, 34);
            Place((RectTransform)settingsBtn.transform, new Vector2(1, 1), new Vector2(-24, -24), new Vector2(150, 80));

            var grainBar = Bar("Grain", bar.transform, Gold, out var grainFill);
            Place(grainBar, new Vector2(0, 0), new Vector2(40, 22), new Vector2(420, 44));
            var grainLabel = Text("GrainLabel", grainBar, "Grain 100%", 28, Ink, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(grainLabel.rectTransform);

            var tokensRoot = Rect("Tokens", bar.transform);
            Place(tokensRoot, new Vector2(1, 0), new Vector2(-24, 22), new Vector2(300, 50));
            var tokens = Text("TokensLabel", tokensRoot, "0", 32, Gold, TextAlignmentOptions.Right, FontStyles.Bold);
            Stretch(tokens.rectTransform);
            var tokensCaption = Text("TokensCaption", tokensRoot, "Tokens", 22, Cream, TextAlignmentOptions.Right);
            Place(tokensCaption.rectTransform, new Vector2(1, 1), new Vector2(0, 26), new Vector2(300, 30));

            var boostRoot = Img("Boost", bar.transform, Green);
            Place(boostRoot.rectTransform, new Vector2(0.5f, 0), new Vector2(110, 18), new Vector2(240, 52));
            var boostLabel = Text("BoostLabel", boostRoot.transform, "2x", 28, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(boostLabel.rectTransform);

            Wire(hud, "cashLabel", cash); Wire(hud, "incomeLabel", income); Wire(hud, "gemsLabel", gemsLabel);
            Wire(hud, "grainLabel", grainLabel); Wire(hud, "grainFill", grainFill); Wire(hud, "tokensLabel", tokens);
            Wire(hud, "tokensRoot", tokensRoot.gameObject); Wire(hud, "boostLabel", boostLabel); Wire(hud, "boostRoot", boostRoot.gameObject);
            Wire(hud, "settingsButton", settingsBtn); Wire(hud, "gemsButton", gems);
            return hud;
        }

        private static FarmTabController BuildFarmTab(RectTransform parent, CoopBadgeView badgePrefab, FloatingText floatingPrefab)
        {
            var tab = ScrollTab("FarmTab", parent, out var list);
            var c = tab.gameObject.AddComponent<FarmTabController>();

            // Header: estate + prestige progress.
            var header = CardBox("EstateCard", list);
            var estate = Text("Estate", header, "Starter Farm", 46, Ink, TextAlignmentOptions.Left, FontStyles.Bold);
            var progressBar = Bar("PrestigeProgress", header, Gold, out var progressFill);
            Height(progressBar, 34);
            var progressLabel = Text("PrestigeLabel", header, "Next estate: 0%", 28, Ink);
            var shortcut = Btn("PrestigeShortcut", header, "Prestige & Ascend >", Gold, out _, 30);
            Height(shortcut.transform, 70);

            // Coop yard.
            var yard = CardBox("CoopYard", list, "Coop Yard");
            var badges = Rect("CoopBadges", yard);
            var hl = badges.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 12; hl.childAlignment = TextAnchor.MiddleCenter; hl.childForceExpandWidth = false; hl.childControlWidth = false;
            Height(badges, 190);
            var tapCoop = Btn("TapCoop", yard, "Tap the Coop!", Gold, out _, 44);
            Height(tapCoop.transform, 120);
            tapCoop.gameObject.AddComponent<ButtonPunch>();
            var layRate = Text("LayRate", yard, "0 eggs/s", 30, Ink, TextAlignmentOptions.Center);

            // Pipeline.
            var pipeline = CardBox("Pipeline", list, "Egg Line");
            var nestsBar = Bar("NestsBar", pipeline, new Color(0.95f, 0.85f, 0.6f), out var nestsFill);
            Height(nestsBar, 30);
            var columns = Row("Columns", pipeline, 200);
            var collect = PipelineColumn(columns, "Nests", "Collect", Sky, out var nestsLabel, out var collectLabel);
            var pack = PipelineColumn(columns, "Tray", "Pack", Sky, out var trayLabel, out var packLabel);
            var sell = PipelineColumn(columns, "Cartons", "Sell", Green, out var cartonsLabel, out var sellLabel);
            var bottleneck = Text("Bottleneck", pipeline, "", 28, Red, TextAlignmentOptions.Center, FontStyles.Italic);

            // Grain & boost.
            var boosts = CardBox("GrainAndBoost", list, "Grain & Boosts");
            var row1 = Row("GrainRow", boosts, 100);
            var buyGrain = Btn("BuyGrain", row1, "Fill Silo", Green, out var buyGrainLabel, 30);
            var grainAd = Btn("GrainAd", row1, "Free Grain (Ad)", Gold, out var grainAdLabel, 30);
            var boostAd = Btn("BoostAd", boosts, "2x Eggs & Stall 30m (Ad)", Gold, out var boostAdLabel, 34);
            Height(boostAd.transform, 100);

            // Orders.
            var orders = CardBox("Orders", list, "Customer Orders");
            var cards = new OrderCardView[3];
            for (int i = 0; i < 3; i++) cards[i] = BuildOrderCard(orders, i);
            var noOrders = Text("NoOrders", orders, "No orders yet.", 28, Ink, TextAlignmentOptions.Center, FontStyles.Italic);

            // Floating feedback layer.
            var floatRoot = Rect("FloatingTextRoot", tab);
            Stretch(floatRoot);
            floatRoot.SetAsLastSibling();

            Wire(c, "estateLabel", estate); Wire(c, "prestigeProgressLabel", progressLabel); Wire(c, "prestigeProgressFill", progressFill);
            Wire(c, "prestigeShortcutButton", shortcut);
            Wire(c, "coopBadgePrefab", badgePrefab); Wire(c, "coopBadgeRoot", badges); Wire(c, "tapCoopButton", tapCoop); Wire(c, "layRateLabel", layRate);
            Wire(c, "nestsLabel", nestsLabel); Wire(c, "nestsFill", nestsFill); Wire(c, "trayLabel", trayLabel); Wire(c, "cartonsLabel", cartonsLabel);
            Wire(c, "collectButton", collect); Wire(c, "collectLabel", collectLabel);
            Wire(c, "packButton", pack); Wire(c, "packLabel", packLabel);
            Wire(c, "sellButton", sell); Wire(c, "sellLabel", sellLabel);
            Wire(c, "bottleneckLabel", bottleneck);
            Wire(c, "buyGrainButton", buyGrain); Wire(c, "buyGrainLabel", buyGrainLabel);
            Wire(c, "grainAdButton", grainAd); Wire(c, "grainAdLabel", grainAdLabel);
            Wire(c, "boostAdButton", boostAd); Wire(c, "boostAdLabel", boostAdLabel);
            WireArray(c, "orderCards", cards);
            Wire(c, "noOrdersLabel", noOrders);
            Wire(c, "floatingTextPrefab", floatingPrefab); Wire(c, "floatingRoot", floatRoot);
            return c;
        }

        private static Button PipelineColumn(Transform parent, string bufferName, string verb, Color color, out TMP_Text bufferLabel, out TMP_Text buttonLabel)
        {
            var col = Rect(bufferName + "Column", parent);
            var vl = col.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 8; vl.childControlHeight = true; vl.childControlWidth = true; vl.childForceExpandHeight = false;
            bufferLabel = Text(bufferName + "Label", col, bufferName, 26, Ink, TextAlignmentOptions.Center);
            Height(bufferLabel.transform, 64);
            var btn = Btn(verb + "Button", col, verb, color, out buttonLabel, 34);
            Height(btn.transform, 120);
            btn.gameObject.AddComponent<ButtonPunch>();
            return btn;
        }

        private static OrderCardView BuildOrderCard(Transform parent, int index)
        {
            var card = Img("OrderCard" + index, parent, new Color(0.98f, 0.92f, 0.78f));
            Height(card.transform, 230);
            var view = card.gameObject.AddComponent<OrderCardView>();
            var customer = Text("Customer", card.transform, "Customer", 32, Ink, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(customer.rectTransform, new Vector2(0, 1), new Vector2(24, -12), new Vector2(560, 44));
            var timer = Text("Timer", card.transform, "", 28, Brown, TextAlignmentOptions.Right);
            Place(timer.rectTransform, new Vector2(1, 1), new Vector2(-24, -12), new Vector2(300, 44));
            var request = Text("Request", card.transform, "", 28, Ink, TextAlignmentOptions.Left);
            Place(request.rectTransform, new Vector2(0, 1), new Vector2(24, -58), new Vector2(620, 40));
            var reward = Text("Reward", card.transform, "", 28, Green, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(reward.rectTransform, new Vector2(0, 1), new Vector2(24, -100), new Vector2(620, 40));
            var bar = Bar("Progress", card.transform, Green, out var fill);
            Place(bar, new Vector2(0, 0), new Vector2(24, 24), new Vector2(560, 30));
            var deliver = Btn("Deliver", card.transform, "Deliver!", Green, out var deliverLabel, 30);
            Place((RectTransform)deliver.transform, new Vector2(1, 0), new Vector2(-24, 20), new Vector2(240, 80));
            var rush = Btn("Rush", card.transform, "Rush (Ad)", Gold, out var rushLabel, 26);
            Place((RectTransform)rush.transform, new Vector2(1, 0), new Vector2(-24, 110), new Vector2(240, 66));

            Wire(view, "customerLabel", customer); Wire(view, "requestLabel", request); Wire(view, "rewardLabel", reward);
            Wire(view, "timerLabel", timer); Wire(view, "progressFill", fill);
            Wire(view, "deliverButton", deliver); Wire(view, "deliverLabel", deliverLabel);
            Wire(view, "rushButton", rush); Wire(view, "rushLabel", rushLabel);
            return view;
        }

        private static CoopsTabController BuildCoopsTab(RectTransform parent, ActionRowView rowPrefab)
        {
            var tab = ScrollTab("CoopsTab", parent, out var list);
            var c = tab.gameObject.AddComponent<CoopsTabController>();
            var top = Row("BuyAmountRow", list, 90);
            Text("Hint", top, "Upgrade the bottleneck, then add hens!", 28, Ink, TextAlignmentOptions.Left, FontStyles.Italic);
            var amount = Btn("BuyAmount", top, "Buy x1", Brown, out var amountLabel, 32);
            Wire(c, "rowPrefab", rowPrefab);
            Wire(c, "breedList", Section(list, "Coops & Chickens"));
            Wire(c, "stageList", Section(list, "Egg Line & Automation Managers"));
            Wire(c, "cartonList", Section(list, "Cartons"));
            Wire(c, "upgradeList", Section(list, "Farm Upgrades"));
            Wire(c, "buyAmountButton", amount); Wire(c, "buyAmountLabel", amountLabel);
            return c;
        }

        private static PrestigeTabController BuildPrestigeTab(RectTransform parent, ActionRowView rowPrefab)
        {
            var tab = ScrollTab("PrestigeTab", parent, out var list);
            var c = tab.gameObject.AddComponent<PrestigeTabController>();
            Wire(c, "rowPrefab", rowPrefab);

            var pCard = CardBox("PrestigeCard", list, "Relocate to a New Estate (Prestige)");
            var tokens = Text("Tokens", pCard, "0 Prestige Tokens", 40, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            var pBar = Bar("Progress", pCard, Gold, out var pFill); Height(pBar, 34);
            var pSummary = Text("Summary", pCard, "", 30, Ink);
            var pFormula = Text("Formula", pCard, "", 24, Brown, TextAlignmentOptions.Left, FontStyles.Italic);
            var pButton = Btn("PrestigeButton", pCard, "Relocate", Gold, out var pLabel, 40); Height(pButton.transform, 110);
            Wire(c, "tokensBalanceLabel", tokens); Wire(c, "prestigeProgressFill", pFill); Wire(c, "prestigeSummaryLabel", pSummary);
            Wire(c, "prestigeFormulaLabel", pFormula); Wire(c, "prestigeButton", pButton); Wire(c, "prestigeButtonLabel", pLabel);
            Wire(c, "estateList", Section(list, "Estates"));
            Wire(c, "prestigeUpgradeList", Section(list, "Prestige Upgrades"));

            var aCard = CardBox("AscensionCard", list, "Ancient Coop Ascension");
            var locked = Text("Locked", aCard, "", 30, Ink, TextAlignmentOptions.Center, FontStyles.Italic);
            var contentRoot = Rect("AscensionContent", aCard);
            var vl = contentRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 12; vl.childControlHeight = true; vl.childControlWidth = true; vl.childForceExpandHeight = false;
            var shards = Text("Shards", contentRoot, "0 Ascension Shards", 40, Purple, TextAlignmentOptions.Center, FontStyles.Bold);
            var aBar = Bar("Progress", contentRoot, Purple, out var aFill); Height(aBar, 34);
            var aSummary = Text("Summary", contentRoot, "", 30, Ink);
            var aFormula = Text("Formula", contentRoot, "", 24, Brown, TextAlignmentOptions.Left, FontStyles.Italic);
            var aButton = Btn("AscendButton", contentRoot, "Ascend", Purple, out var aLabel, 40); Height(aButton.transform, 110);
            Text("PerksHeader", contentRoot, "Ascension Perks", 36, Ink, TextAlignmentOptions.Left, FontStyles.Bold);
            var perks = ListRoot("PerkList", contentRoot);

            Wire(c, "ascensionLockedRoot", locked.gameObject); Wire(c, "ascensionLockedLabel", locked);
            Wire(c, "ascensionContentRoot", contentRoot.gameObject); Wire(c, "shardsBalanceLabel", shards);
            Wire(c, "ascensionSummaryLabel", aSummary); Wire(c, "ascensionFormulaLabel", aFormula); Wire(c, "ascensionProgressFill", aFill);
            Wire(c, "ascendButton", aButton); Wire(c, "ascendButtonLabel", aLabel); Wire(c, "perkList", perks);
            return c;
        }

        private static ShopTabController BuildShopTab(RectTransform parent, ActionRowView rowPrefab)
        {
            var tab = ScrollTab("ShopTab", parent, out var list);
            var c = tab.gameObject.AddComponent<ShopTabController>();
            var head = CardBox("ShopHeader", list);
            var gems = Text("Gems", head, "0 Gems", 48, Sky, TextAlignmentOptions.Center, FontStyles.Bold);
            var status = Text("Status", head, "", 26, Brown, TextAlignmentOptions.Center, FontStyles.Italic);
            Wire(c, "rowPrefab", rowPrefab);
            Wire(c, "gemsLabel", gems); Wire(c, "storeStatusLabel", status);
            Wire(c, "productList", Section(list, "Gem Packs & Starter Pack"));
            var restore = Btn("Restore", list, "Restore Purchases", Brown, out _, 30); Height(restore.transform, 80);
            Wire(c, "restoreButton", restore);
            Wire(c, "adRewardList", Section(list, "Free Rewards (optional videos)"));
            Wire(c, "gemOfferList", Section(list, "Gem Shop"));
            var log = Text("TransactionLog", list, "Recent transactions", 22, Brown, TextAlignmentOptions.Left);
            Wire(c, "transactionLogLabel", log);
            return c;
        }

        private static BottomNavigation BuildBottomNav(Transform parent, float height)
        {
            var bar = Img("BottomNav", parent, DarkBrown);
            var rt = bar.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = new Vector2(1, 0); rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(0, height); rt.anchoredPosition = Vector2.zero;
            var hl = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(12, 12, 12, 12); hl.spacing = 12;
            hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            var nav = bar.gameObject.AddComponent<BottomNavigation>();

            string[] names = { "Farm", "Coops", "Prestige", "Shop" };
            var buttons = new Button[4]; var backgrounds = new Image[4]; var badges = new GameObject[4]; var labels = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
            {
                buttons[i] = Btn(names[i] + "Tab", bar.transform, names[i], Brown, out labels[i], 36);
                backgrounds[i] = buttons[i].GetComponent<Image>();
                var badge = Img("Badge", buttons[i].transform, Red);
                Place(badge.rectTransform, new Vector2(1, 1), new Vector2(-10, -10), new Vector2(44, 44));
                var bang = Text("!", badge.transform, "!", 30, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                Stretch(bang.rectTransform);
                badge.gameObject.SetActive(false);
                badges[i] = badge.gameObject;
            }
            WireArray(nav, "tabButtons", buttons); WireArray(nav, "tabBackgrounds", backgrounds);
            WireArray(nav, "tabBadges", badges); WireArray(nav, "tabLabels", labels);
            return nav;
        }

        // =============================================================== overlays

        private static ToastView BuildToast(Transform parent)
        {
            var toast = Img("Toast", parent, DarkBrown);
            Place(toast.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -260), new Vector2(980, 110));
            toast.raycastTarget = false;
            toast.gameObject.AddComponent<CanvasGroup>();
            var view = toast.gameObject.AddComponent<ToastView>();
            var label = Text("Label", toast.transform, "", 32, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(label.rectTransform, 20);
            label.raycastTarget = false;
            Wire(view, "label", label); Wire(view, "background", toast);
            return view;
        }

        private static WelcomeBackPopup BuildWelcomeBack(Transform parent)
        {
            var window = Modal("WelcomeBackPopup", parent, out var root, 900, 900);
            var p = root.gameObject.AddComponent<WelcomeBackPopup>();
            var title = Text("Title", window, "Welcome back!", 52, Ink, TextAlignmentOptions.Center, FontStyles.Bold);
            var away = Text("Away", window, "", 32, Brown, TextAlignmentOptions.Center);
            var earnings = Text("Earnings", window, "+$0", 76, Green, TextAlignmentOptions.Center, FontStyles.Bold);
            var detail = Text("Detail", window, "", 26, Brown, TextAlignmentOptions.Center, FontStyles.Italic);
            var doubleBtn = Btn("ClaimDouble", window, "Watch Ad: x2", Gold, out var doubleLabel, 36); Height(doubleBtn.transform, 120);
            var claim = Btn("Claim", window, "Claim", Green, out var claimLabel, 36); Height(claim.transform, 100);
            Wire(p, "titleLabel", title); Wire(p, "awayLabel", away); Wire(p, "earningsLabel", earnings); Wire(p, "detailLabel", detail);
            Wire(p, "claimButton", claim); Wire(p, "claimLabel", claimLabel); Wire(p, "claimDoubleButton", doubleBtn); Wire(p, "claimDoubleLabel", doubleLabel);
            return p;
        }

        private static ConfirmDialog BuildConfirm(Transform parent)
        {
            var window = Modal("ConfirmDialog", parent, out var root, 900, 760);
            var d = root.gameObject.AddComponent<ConfirmDialog>();
            var title = Text("Title", window, "Are you sure?", 46, Ink, TextAlignmentOptions.Center, FontStyles.Bold);
            var message = Text("Message", window, "", 30, Brown, TextAlignmentOptions.Center);
            var row = Row("Buttons", window, 110);
            var cancel = Btn("Cancel", row, "Cancel", Brown, out _, 34);
            var confirm = Btn("Confirm", row, "Confirm", Gold, out var confirmLabel, 34);
            Wire(d, "titleLabel", title); Wire(d, "messageLabel", message); Wire(d, "confirmButton", confirm);
            Wire(d, "confirmLabel", confirmLabel); Wire(d, "cancelButton", cancel);
            return d;
        }

        private static SettingsPopup BuildSettings(Transform parent)
        {
            var window = Modal("SettingsPopup", parent, out var root, 940, 1600);
            var p = root.gameObject.AddComponent<SettingsPopup>();
            Text("Title", window, "Settings", 52, Ink, TextAlignmentOptions.Center, FontStyles.Bold);
            var notation = Btn("Notation", window, "Numbers", Brown, out var notationLabel, 32); Height(notation.transform, 90);
            var toggles = Row("Toggles", window, 90);
            var sound = Btn("Sound", toggles, "Sound", Brown, out var soundLabel, 32);
            var music = Btn("Music", toggles, "Music", Brown, out var musicLabel, 32);

            Text("SaveHeader", window, "Save backup", 34, Ink, TextAlignmentOptions.Left, FontStyles.Bold);
            var inputGo = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources { standard = roundedSprite, inputField = roundedSprite });
            inputGo.name = "SaveString";
            inputGo.transform.SetParent(window, false);
            Height(inputGo.transform, 110);
            var input = inputGo.GetComponent<TMP_InputField>();
            input.lineType = TMP_InputField.LineType.MultiLineNewline;
            if (input.placeholder is TMP_Text ph) ph.text = "Export fills this; paste a save here to import";

            var saveRow = Row("SaveButtons", window, 90);
            var export = Btn("Export", saveRow, "Export (copy)", Green, out _, 30);
            var import = Btn("Import", saveRow, "Import", Sky, out _, 30);
            var restore = Btn("Restore", window, "Restore Purchases", Brown, out _, 30); Height(restore.transform, 90);
            var privacy = Btn("Privacy", window, "Privacy Settings", Brown, out _, 30); Height(privacy.transform, 90);
            var debug = Btn("Debug", window, "Developer Tools", Purple, out _, 30); Height(debug.transform, 90);
            var reset = Btn("HardReset", window, "Hard Reset", Red, out _, 30); Height(reset.transform, 90);
            var info = Text("Info", window, "", 24, Brown, TextAlignmentOptions.Center);
            var close = Btn("Close", window, "Close", Gold, out _, 34); Height(close.transform, 100);

            Wire(p, "closeButton", close); Wire(p, "notationButton", notation); Wire(p, "notationLabel", notationLabel);
            Wire(p, "soundButton", sound); Wire(p, "soundLabel", soundLabel); Wire(p, "musicButton", music); Wire(p, "musicLabel", musicLabel);
            Wire(p, "saveStringField", input); Wire(p, "exportButton", export); Wire(p, "importButton", import);
            Wire(p, "hardResetButton", reset); Wire(p, "restoreButton", restore); Wire(p, "privacyButton", privacy); Wire(p, "debugButton", debug); Wire(p, "infoLabel", info);
            return p;
        }

        private static DebugPanel BuildDebugPanel(Transform parent)
        {
            var window = Modal("DebugPanel", parent, out var root, 980, 1500);
            var d = root.gameObject.AddComponent<DebugPanel>();
            Text("Title", window, "Developer Tools", 46, Ink, TextAlignmentOptions.Center, FontStyles.Bold);
            var status = Text("Status", window, "", 26, Brown, TextAlignmentOptions.Left);

            var grid = Rect("Grid", window);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(290, 100); gl.spacing = new Vector2(12, 12);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 3;
            gl.childAlignment = TextAnchor.UpperCenter;
            Height(grid, 4 * 112 + 112);

            Button G(string name, string label, Color color, out TMP_Text text) => Btn(name, grid, label, color, out text, 26);
            Button G2(string name, string label, Color color) => Btn(name, grid, label, color, out _, 26);

            Wire(d, "ff5mButton", G2("FF5", "+5 min", Green));
            Wire(d, "ff15mButton", G2("FF15", "+15 min", Green));
            Wire(d, "ff1hButton", G2("FF60", "+1 hour", Green));
            Wire(d, "timeScaleButton", G("TimeScale", "Speed x1", Sky, out var tsLabel)); Wire(d, "timeScaleLabel", tsLabel);
            Wire(d, "awayButton", G2("Away", "Away 2h (offline)", Sky));
            Wire(d, "saveButton", G2("Save", "Save Now", Sky));
            Wire(d, "adOutcomeButton", G("AdOutcome", "Ads", Gold, out var adLabel)); Wire(d, "adOutcomeLabel", adLabel);
            Wire(d, "purchaseOutcomeButton", G("IapOutcome", "IAP", Gold, out var iapLabel)); Wire(d, "purchaseOutcomeLabel", iapLabel);
            Wire(d, "grantOwnershipButton", G2("Own", "Store owns packs", Gold));
            Wire(d, "cashButton", G2("Cash", "Cash x10", Brown));
            Wire(d, "gemsButton", G2("Gems", "+100 Gems", Brown));
            Wire(d, "tokensButton", G2("Tokens", "+25 Tokens", Brown));
            Wire(d, "shardsButton", G2("Shards", "+5 Shards", Brown));
            Wire(d, "pacingButton", G2("Pacing", "Pacing report", Purple));
            var close = Btn("Close", window, "Close", Gold, out _, 34); Height(close.transform, 100);
            Wire(d, "closeButton", close); Wire(d, "statusLabel", status);
            return d;
        }

        private static BusyOverlay BuildBusyOverlay(Transform parent)
        {
            var dim = Img("BusyOverlay", parent, Dim, plain: true);
            Stretch(dim.rectTransform);
            var overlay = dim.gameObject.AddComponent<BusyOverlay>();
            var spinner = Img("Spinner", dim.transform, Gold);
            Place(spinner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(120, 120));
            spinner.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var label = Text("Message", dim.transform, "Please wait...", 40, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Place(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(900, 80));
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            Wire(overlay, "messageLabel", label); Wire(overlay, "spinner", spinner.rectTransform);
            dim.gameObject.SetActive(false);
            return overlay;
        }

        // =============================================================== prefabs

        private static ActionRowView BuildRowPrefab()
        {
            var row = Img("ActionRow", null, Card);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(16, 16, 14, 14); hl.spacing = 16;
            hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            row.gameObject.AddComponent<LayoutElement>().minHeight = 190;
            var view = row.gameObject.AddComponent<ActionRowView>();

            var icon = Img("Icon", row.transform, Gold);
            var iconLe = icon.gameObject.AddComponent<LayoutElement>(); iconLe.preferredWidth = 110; iconLe.flexibleWidth = 0;
            var badge = Img("Badge", icon.transform, Red);
            Place(badge.rectTransform, new Vector2(0.5f, 0), new Vector2(0, -6), new Vector2(150, 40));
            badge.rectTransform.pivot = new Vector2(0.5f, 0);
            var badgeLabel = Text("BadgeLabel", badge.transform, "", 22, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(badgeLabel.rectTransform);
            badge.gameObject.SetActive(false);

            var middle = Rect("Texts", row.transform);
            var vl = middle.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 4; vl.childControlHeight = true; vl.childControlWidth = true; vl.childForceExpandHeight = false;
            middle.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var title = Text("Title", middle, "Title", 36, Ink, TextAlignmentOptions.Left, FontStyles.Bold);
            var subtitle = Text("Subtitle", middle, "Subtitle", 26, Brown, TextAlignmentOptions.Left);
            var info = Text("Info", middle, "", 24, Green, TextAlignmentOptions.Left, FontStyles.Italic);
            var progress = Bar("Progress", middle, Gold, out var fill); Height(progress, 16);

            var buttons = Rect("Buttons", row.transform);
            var bl = buttons.gameObject.AddComponent<VerticalLayoutGroup>();
            bl.spacing = 8; bl.childControlHeight = true; bl.childControlWidth = true; bl.childForceExpandHeight = false;
            bl.childAlignment = TextAnchor.MiddleCenter;
            var ble = buttons.gameObject.AddComponent<LayoutElement>(); ble.preferredWidth = 270; ble.flexibleWidth = 0;
            var primary = Btn("Primary", buttons, "Buy", Green, out var primaryLabel, 28); Height(primary.transform, 92);
            primary.gameObject.AddComponent<ButtonPunch>();
            var secondary = Btn("Secondary", buttons, "Hire", Sky, out var secondaryLabel, 24); Height(secondary.transform, 80);
            secondary.gameObject.SetActive(false);

            Wire(view, "background", row); Wire(view, "icon", icon); Wire(view, "title", title); Wire(view, "subtitle", subtitle);
            Wire(view, "info", info); Wire(view, "progressFill", fill); Wire(view, "progressRoot", progress.gameObject);
            Wire(view, "badgeRoot", badge.gameObject); Wire(view, "badgeLabel", badgeLabel);
            Wire(view, "primaryButton", primary); Wire(view, "primaryLabel", primaryLabel);
            Wire(view, "secondaryButton", secondary); Wire(view, "secondaryLabel", secondaryLabel);
            return SavePrefab(row.gameObject, "ActionRow").GetComponent<ActionRowView>();
        }

        private static CoopBadgeView BuildCoopBadgePrefab()
        {
            var root = Rect("CoopBadge", null);
            root.sizeDelta = new Vector2(180, 180);
            var view = root.gameObject.AddComponent<CoopBadgeView>();
            var coop = Img("Coop", root, Gold);
            Place(coop.rectTransform, new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(150, 110));
            coop.rectTransform.pivot = new Vector2(0.5f, 1);
            var count = Text("Count", coop.transform, "0", 40, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(count.rectTransform);
            var name = Text("Name", root, "Breed", 22, Ink, TextAlignmentOptions.Center);
            Place(name.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(180, 64));
            name.rectTransform.pivot = new Vector2(0.5f, 0);
            Wire(view, "coopImage", coop); Wire(view, "nameLabel", name); Wire(view, "countLabel", count);
            return SavePrefab(root.gameObject, "CoopBadge").GetComponent<CoopBadgeView>();
        }

        private static FloatingText BuildFloatingTextPrefab()
        {
            var label = Text("FloatingText", null, "+1", 44, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            label.rectTransform.sizeDelta = new Vector2(500, 70);
            label.raycastTarget = false;
            var ft = label.gameObject.AddComponent<FloatingText>();
            Wire(ft, "label", label);
            return SavePrefab(label.gameObject, "FloatingText").GetComponent<FloatingText>();
        }

        private static GameObject SavePrefab(GameObject go, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabFolder}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        // =============================================================== building blocks

        private static RectTransform ScrollTab(string name, RectTransform parent, out RectTransform content)
        {
            var tab = Rect(name, parent);
            Stretch(tab);
            var scroll = tab.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Elastic; scroll.scrollSensitivity = 30;

            var viewport = Img("Viewport", tab, new Color(1, 1, 1, 0.003f), plain: true);
            Stretch(viewport.rectTransform);
            viewport.gameObject.AddComponent<RectMask2D>();

            content = Rect("Content", viewport.transform);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            var vl = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(24, 24, 24, 40); vl.spacing = 20;
            vl.childControlHeight = true; vl.childControlWidth = true; vl.childForceExpandHeight = false; vl.childForceExpandWidth = true;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport.rectTransform;
            scroll.content = content;
            return tab;
        }

        private static RectTransform CardBox(string name, Transform parent, string title = null)
        {
            var card = Img(name, parent, Card);
            var vl = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(28, 28, 24, 28); vl.spacing = 14;
            vl.childControlHeight = true; vl.childControlWidth = true; vl.childForceExpandHeight = false; vl.childForceExpandWidth = true;
            if (!string.IsNullOrEmpty(title)) Text("Title", card.transform, title, 38, Ink, TextAlignmentOptions.Left, FontStyles.Bold);
            return card.rectTransform;
        }

        /// <summary>Header text followed by an auto-sizing vertical list; returns the list root.</summary>
        private static RectTransform Section(RectTransform parent, string title)
        {
            Text(title + "Header", parent, title, 40, Ink, TextAlignmentOptions.Left, FontStyles.Bold);
            return ListRoot(title + "List", parent);
        }

        private static RectTransform ListRoot(string name, Transform parent)
        {
            var list = Rect(name, parent);
            var vl = list.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 14; vl.childControlHeight = true; vl.childControlWidth = true; vl.childForceExpandHeight = false; vl.childForceExpandWidth = true;
            return list;
        }

        private static RectTransform Row(string name, Transform parent, float height)
        {
            var row = Rect(name, parent);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 14; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            Height(row, height);
            return row;
        }

        private static RectTransform Modal(string name, Transform parent, out RectTransform root, float width, float height)
        {
            var dim = Img(name, parent, Dim, plain: true);
            Stretch(dim.rectTransform);
            root = dim.rectTransform;
            var window = Img("Window", dim.transform, Card);
            var rt = window.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            var vl = window.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(40, 40, 40, 40); vl.spacing = 20; vl.childAlignment = TextAnchor.MiddleCenter;
            vl.childControlHeight = true; vl.childControlWidth = true; vl.childForceExpandHeight = false; vl.childForceExpandWidth = true;
            return rt;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Image Img(string name, Transform parent, Color color, bool plain = false)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = plain ? null : roundedSprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            return img;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align; t.fontStyle = style;
            t.raycastTarget = false;
            return t;
        }

        private static Button Btn(string name, Transform parent, string label, Color color, out TMP_Text text, float fontSize)
        {
            var img = Img(name, parent, color);
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.6f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            btn.colors = colors;
            text = Text("Label", img.transform, label, fontSize, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(text.rectTransform, 8);
            text.enableAutoSizing = true; text.fontSizeMin = 16; text.fontSizeMax = fontSize;
            return btn;
        }

        /// <summary>Background + horizontally filled foreground. Returns the background rect.</summary>
        private static RectTransform Bar(string name, Transform parent, Color color, out Image fill)
        {
            var bg = Img(name, parent, new Color(0.85f, 0.8f, 0.7f));
            fill = Img("Fill", bg.transform, color);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 0f;
            Stretch(fill.rectTransform);
            return bg.rectTransform;
        }

        private static void Height(Component c, float height)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
        }

        private static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>Anchors to a corner/edge point and positions relative to it (pivot follows the anchor).</summary>
        private static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = position;
        }

        private static void CreateEventSystem()
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
            // Projects using the Input System package need its UI module; fall back to the legacy module.
            var inputSystemModule = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
#if ENABLE_INPUT_SYSTEM
            if (inputSystemModule != null) { es.AddComponent(inputSystemModule); return; }
#endif
            es.AddComponent<StandaloneInputModule>();
        }

        // =============================================================== wiring & project settings

        private static void Wire(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) { Debug.LogError($"[SceneBuilder] {target.GetType().Name} has no field '{field}'"); return; }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireArray<T>(Object target, string field, T[] values) where T : Object
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) { Debug.LogError($"[SceneBuilder] {target.GetType().Name} has no field '{field}'"); return; }
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddSceneToBuild(string path)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.productName = "Golden Coop Idle";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.runInBackground = false;
        }
    }
}
