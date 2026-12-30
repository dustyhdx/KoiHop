using System;
using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using JungleMomentum.Data;
using JungleMomentum.Player;
using JungleMomentum.UI;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Applies the full VFX + Minimal HUD + Diegetic Smartphone + Restyled Date Scene overhaul
    /// across JungleHub and all 4 route scenes without modifying any locked VRM, Poiyomi material,
    /// physics constant, route collider, or adding any AudioSource.
    /// </summary>
    public static class UiAndVfxPolishBuilder
    {
        private const string HubScenePath = "Assets/_JungleMomentum/Scenes/JungleHub.unity";
        private const string SolanaRoutePath = "Assets/_JungleMomentum/Scenes/Route_Solana_TempleChutes.unity";
        private const string KoraRoutePath = "Assets/_JungleMomentum/Scenes/Route_Kora_EmeraldCanopy.unity";
        private const string VexaRoutePath = "Assets/_JungleMomentum/Scenes/Route_Vexa_SunkenMonolith.unity";
        private const string LumiRoutePath = "Assets/_JungleMomentum/Scenes/Route_Lumi_SpireAscent.unity";

        private const string UiDir = PolishAssetGenerator.UiArtDir;
        private const string PortraitsDir = PolishAssetGenerator.PortraitsDir;
        private const string VfxDir = PolishAssetGenerator.VfxArtDir;

        // Sunlit Anime Sanctuary Glass palette tokens
        private static readonly Color GlassDark = Hex("#111620", 0.80f);
        private static readonly Color GlassDeep = Hex("#0E131C", 0.90f);
        private static readonly Color GlassCard = Hex("#1A2130", 0.92f);
        private static readonly Color GlassSoft = Hex("#222B3D", 0.86f);
        private static readonly Color HairlineRim = new Color(0.97f, 0.94f, 0.88f, 0.16f);
        private static readonly Color TextPrimary = Hex("#F7F6F2");
        private static readonly Color TextSecondary = Hex("#CBD4E4");
        private static readonly Color TextMuted = Hex("#A4B0C6");
        private static readonly Color SunGold = Hex("#F2C44D");
        private static readonly Color ProMint = Hex("#5CE09B");
        private static readonly Color ConAmber = Hex("#F59E56");

        private struct UiSprites
        {
            public Sprite RoundedPanel;
            public Sprite PhoneBezel;
            public Sprite RoundedBorder;
            public Sprite Pill;
            public Sprite PillBorder;
            public Sprite Circle;
            public Sprite StyleRing;
            public Sprite StyleRingTrack;
            public Sprite GradientBottom;
            public Sprite WhitePixel;
        }

        [MenuItem("Jungle Momentum/Apply VFX, Minimal HUD & Smartphone UI Overhaul")]
        public static void ApplyAllMenu() => ApplyOverhaul();

        [CliCommand("apply-ui-vfx-overhaul", "Apply Wind/Slam VFX overhaul, clean minimal HUD, diegetic Smartphone UI, and restyled Date Scene UI across all 5 scenes", MainThreadRequired = true)]
        public static string ApplyOverhaul()
        {
            UiSprites sprites = LoadSprites();
            Material airWaveMat = EnsureSlamAirWaveMaterial();
            Texture2D wispTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{VfxDir}/VFX_WindWispSoft.png");
            Texture2D dustTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{VfxDir}/VFX_DustPuffSoft.png");

            var sb = new System.Text.StringBuilder();

            ProcessScene(HubScenePath, isRoute: false, sprites, airWaveMat, wispTex, dustTex, sb);
            ProcessScene(SolanaRoutePath, isRoute: true, sprites, airWaveMat, wispTex, dustTex, sb);
            ProcessScene(KoraRoutePath, isRoute: true, sprites, airWaveMat, wispTex, dustTex, sb);
            ProcessScene(VexaRoutePath, isRoute: true, sprites, airWaveMat, wispTex, dustTex, sb);
            ProcessScene(LumiRoutePath, isRoute: true, sprites, airWaveMat, wispTex, dustTex, sb);

            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        private static void ProcessScene(
            string scenePath,
            bool isRoute,
            UiSprites sprites,
            Material airWaveMat,
            Texture2D wispTex,
            Texture2D dustTex,
            System.Text.StringBuilder sb)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            string sceneName = System.IO.Path.GetFileNameWithoutExtension(scenePath);

            var player = UnityEngine.Object.FindAnyObjectByType<JunglePlayerController>();
            var runManager = UnityEngine.Object.FindAnyObjectByType<RouteRunManager>();
            var dateCtrl = UnityEngine.Object.FindAnyObjectByType<DateSceneController>();
            var hubCtrl = UnityEngine.Object.FindAnyObjectByType<JungleHubController>();

            // 1. Wire KineticVfxController with soft wisp/dust textures + air-wave shader material & hide flat shockwave rings
            if (player != null)
            {
                var kvfx = player.GetComponent<KineticVfxController>();
                if (kvfx == null) kvfx = player.gameObject.AddComponent<KineticVfxController>();
                var so = new SerializedObject(kvfx);
                so.FindProperty("player").objectReferenceValue = player;
                so.FindProperty("windWispTexture").objectReferenceValue = wispTex;
                so.FindProperty("dustPuffTexture").objectReferenceValue = dustTex;
                so.FindProperty("airWaveBaseMaterial").objectReferenceValue = airWaveMat;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(kvfx);

                foreach (Transform t in player.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.IndexOf("ShockwaveRing", StringComparison.OrdinalIgnoreCase) >= 0)
                        t.gameObject.SetActive(false);
                }
            }

            // 2. Ensure single EventSystem with InputSystemUIInputModule
            EnsureCleanEventSystem();

            // 3. Rebuild Screen-Space Overlay HUD Canvas cleanly
            Canvas canvas = FindOrReplaceOverlayCanvas(isRoute ? "RouteHUDCanvas" : "HubHUDCanvas");
            Transform root = canvas.transform;

            var hudToHideOnDate = new List<GameObject>();

            // A. Minimal Gameplay HUD (SpeedometerHud)
            SpeedometerHud speedHud = canvas.gameObject.AddComponent<SpeedometerHud>();
            BuildMinimalCoreHud(root, speedHud, player, isRoute, sprites, hudToHideOnDate);

            // B. Route-only Compact Timer + Animated DMC Style Rank Badge + Restyled Date Scene UI
            if (isRoute)
            {
                RouteHud routeHud = canvas.gameObject.AddComponent<RouteHud>();
                BuildMinimalRouteHud(root, routeHud, runManager, sprites, hudToHideOnDate);

                DateSceneHud dateHud = canvas.gameObject.AddComponent<DateSceneHud>();
                BuildModernDateSceneHud(root, dateHud, sprites);

                if (dateCtrl == null)
                {
                    dateCtrl = canvas.gameObject.AddComponent<DateSceneController>();
                }

                // Wire every DateSceneController reference cleanly (player, VRM rig, RunManager, CinemachineBrain, CM_DateCamera, DateCameraAnchor, DateSceneHud, HUD elements to hide)
                var vrmRig = player != null ? player.GetComponentInChildren<VrmCharacterRig>(true) : UnityEngine.Object.FindAnyObjectByType<VrmCharacterRig>();
                var brain = UnityEngine.Object.FindAnyObjectByType<CinemachineBrain>();
                GameObject dateCamGo = GameObject.Find("CM_DateCamera");
                CinemachineCamera dateCam = dateCamGo != null ? dateCamGo.GetComponent<CinemachineCamera>() : null;
                GameObject dateAnchorGo = GameObject.Find("DateCameraAnchor");
                Transform dateAnchor = dateAnchorGo != null ? dateAnchorGo.transform : null;

                dateCtrl.Configure(
                    player,
                    vrmRig,
                    runManager,
                    brain,
                    dateCam,
                    dateAnchor,
                    dateHud,
                    hudToHideOnDate.ToArray());
                EditorUtility.SetDirty(dateCtrl);
            }
            else
            {
                // C. Hub Diegetic Smartphone UI (replaces clunky Romance Board)
                SmartphoneHud phoneHud = canvas.gameObject.AddComponent<SmartphoneHud>();
                BuildDiegeticSmartphoneHud(root, phoneHud, sprites);

                if (hubCtrl != null)
                {
                    var hso = new SerializedObject(hubCtrl);
                    hso.FindProperty("smartphoneHud").objectReferenceValue = phoneHud;
                    hso.FindProperty("romanceBoardHud").objectReferenceValue = null;
                    hso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(hubCtrl);
                }
            }

            // Guarantee 0 AudioSources
            int audioCount = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include).Length;

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            sb.AppendLine($"[OK] Overhauled {sceneName} (isRoute={isRoute}, audioSources={audioCount})");
        }

        // =========================================================================
        // 3. CLEAN, MINIMAL, HUMAN-CRAFTED CORE HUD + BUILD-FRIENDLY PAUSE SCREEN
        // =========================================================================

        private static void BuildMinimalCoreHud(
            Transform canvasRoot,
            SpeedometerHud speedHud,
            JunglePlayerController player,
            bool isRoute,
            UiSprites s,
            List<GameObject> hudToHideOnDate)
        {
            // --- TOP-LEFT MINIMAL CORNER IDENTITY & HINT PILL ---
            float cornerW = isRoute ? 188f : 244f;
            RectTransform cornerPill = CreateGlassCard(canvasRoot, "CornerIdentityPill",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -24f), new Vector2(cornerW, 40f), GlassDark, s.Pill, s.PillBorder);
            hudToHideOnDate.Add(cornerPill.gameObject);

            UnityEngine.UI.Image charDot = CreateImg(cornerPill, "AccentDot",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(14f, 0f), new Vector2(10f, 10f), SunGold, s.Circle, raycast: false);

            TMP_Text charNameTxt = CreateTmp(cornerPill, "CharacterName", "Solana",
                17f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextPrimary,
                new Vector2(32f, 0f), new Vector2(100f, 32f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));

            string hintLabel = isRoute ? "ESC" : "TAB  ·  ESC";
            CreateTmp(cornerPill, "CornerKeyHint", hintLabel,
                12f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, TextMuted,
                new Vector2(-14f, 0f), new Vector2(100f, 24f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));

            // --- OPTIONAL F3 DEVELOPER TELEMETRY PANEL (HIDDEN BY DEFAULT!) ---
            RectTransform debugPanel = CreateGlassCard(canvasRoot, "DebugTelemetryPanel",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -74f), new Vector2(436f, 94f), GlassDeep, s.RoundedPanel, s.RoundedBorder);
            hudToHideOnDate.Add(debugPanel.gameObject);

            TMP_Text charStatsTxt = CreateTmp(debugPanel, "DevStats", "BOTTOM-BASED  |  TORSO 0.7  GLUTE 2.0  K 90  D 0.45",
                12f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextSecondary,
                new Vector2(14f, -18f), new Vector2(408f, 20f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            TMP_Text camModeTxt = CreateTmp(debugPanel, "DevCamMode", "CAM: 3RD PERSON [V]  |  [1-4] CAST",
                12f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, TextMuted,
                new Vector2(14f, -38f), new Vector2(240f, 20f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            TMP_Text peakTxt = CreateTmp(debugPanel, "DevPeakSpeed", "PEAK 00.0 m/s",
                12f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, SunGold,
                new Vector2(-14f, -38f), new Vector2(170f, 20f), new Vector2(1f, 1f), new Vector2(1f, 1f));

            CreateTmp(debugPanel, "SpringLbl", "SPRING U / L", 11f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextMuted,
                new Vector2(14f, 16f), new Vector2(96f, 16f), new Vector2(0f, 0f), new Vector2(0f, 0f));
            UnityEngine.UI.Image upperBar = CreateSmoothBar(debugPanel, "UpperSpringBar", new Vector2(114f, 16f), new Vector2(144f, 8f), Hex("#38D9F5"), s.Pill);
            UnityEngine.UI.Image lowerBar = CreateSmoothBar(debugPanel, "LowerSpringBar", new Vector2(272f, 16f), new Vector2(144f, 8f), Hex("#FF5B8E"), s.Pill);
            debugPanel.gameObject.SetActive(false);

            // --- BOTTOM-RIGHT COMPACT CLEAN SPEED READOUT ---
            RectTransform speedCard = CreateGlassCard(canvasRoot, "SpeedReadout",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-32f, 28f), new Vector2(214f, 86f), GlassDark, s.RoundedPanel, s.RoundedBorder);
            hudToHideOnDate.Add(speedCard.gameObject);

            // Subtle state pill (top-left inside speed card; only visible during Slide/WallRun/Air/Slingshot)
            RectTransform statePill = CreatePanel(speedCard, "StatePill",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(14f, -12f), new Vector2(78f, 22f), Hex("#3B82F6", 0.90f), s.Pill, raycast: false);
            UnityEngine.UI.Image stateBg = statePill.GetComponent<UnityEngine.UI.Image>();
            TMP_Text stateTxt = CreateTmp(statePill, "StateLabel", "SLIDE",
                11f, FontStyles.Bold, TextAlignmentOptions.Center, Hex("#0C1018"),
                Vector2.zero, new Vector2(74f, 20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            statePill.gameObject.SetActive(false);

            TMP_Text speedTxt = CreateTmp(speedCard, "SpeedNumeral", "0.0",
                42f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, TextPrimary,
                new Vector2(-60f, -10f), new Vector2(140f, 52f), new Vector2(1f, 1f), new Vector2(1f, 1f));
            CreateTmp(speedCard, "SpeedUnit", "m/s",
                14f, FontStyles.Normal, TextAlignmentOptions.BottomLeft, TextMuted,
                new Vector2(-52f, -34f), new Vector2(38f, 24f), new Vector2(1f, 1f), new Vector2(0f, 1f));

            // Smooth momentum fill bar along bottom of speed readout
            UnityEngine.UI.Image sprintBar = CreateSmoothBar(speedCard, "MomentumBar", new Vector2(16f, 15f), new Vector2(182f, 6f), SunGold, s.Pill);

            // Tiny accent indicator bar on the right edge of speed card
            UnityEngine.UI.Image speedAccent = CreateImg(speedCard, "SpeedAccent",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-4f, 6f), new Vector2(3f, 34f), SunGold, s.Pill, raycast: false);

            // --- MINIMAL CENTER CROSSHAIR, POLE PROMPT, BRIEF TECHNIQUE POP ---
            RectTransform crosshair = CreatePanel(canvasRoot, "CrosshairDot",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(4f, 4f), new Color(1f, 0.99f, 0.95f, 0.65f), s.Circle, raycast: false);
            hudToHideOnDate.Add(crosshair.gameObject);

            RectTransform polePill = CreateGlassCard(canvasRoot, "PolePrompt",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -66f), new Vector2(198f, 34f), GlassDark, s.Pill, s.PillBorder);
            TMP_Text poleTxt = CreateTmp(polePill, "PoleText", "[E]  Pole Slingshot",
                14f, FontStyles.Bold, TextAlignmentOptions.Center, SunGold,
                Vector2.zero, new Vector2(184f, 28f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            polePill.gameObject.SetActive(false);
            hudToHideOnDate.Add(polePill.gameObject);

            TMP_Text techTxt = CreateTmp(canvasRoot, "TechniqueBanner", "",
                20f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, TextPrimary,
                new Vector2(0f, 118f), new Vector2(420f, 34f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            techTxt.gameObject.SetActive(false);
            hudToHideOnDate.Add(techTxt.gameObject);

            // --- CLEAN BUILD-FRIENDLY PAUSE SCREEN + FIRST-PERSON FOV & SENSITIVITY SLIDERS ---
            RectTransform pauseOverlay = CreatePanel(canvasRoot, "PauseOverlay",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.09f, 0.58f), s.WhitePixel, raycast: true);

            float cardH = isRoute ? 388f : 336f;
            RectTransform pauseCard = CreateGlassCard(pauseOverlay, "PauseCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(456f, cardH), GlassDeep, s.RoundedPanel, s.RoundedBorder);

            CreateTmp(pauseCard, "PauseTitle", "Paused",
                30f, FontStyles.Bold, TextAlignmentOptions.Center, TextPrimary,
                new Vector2(0f, -34f), new Vector2(400f, 40f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            CreateTmp(pauseCard, "PauseHint", "Click or Press ESC to Resume",
                14f, FontStyles.Normal, TextAlignmentOptions.Center, TextMuted,
                new Vector2(0f, -66f), new Vector2(400f, 24f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

            // First-Person FOV slider cleanly integrated
            (UnityEngine.UI.Slider fovSlider, TMP_Text fovVal) = CreateModernSliderRow(
                pauseCard, "FirstPersonFovRow", "First-Person FOV", "95°",
                new Vector2(0f, -120f), 392f, SunGold, s);

            // Camera Sensitivity slider
            (UnityEngine.UI.Slider sensSlider, TMP_Text sensVal) = CreateModernSliderRow(
                pauseCard, "SensitivityRow", "Camera Sensitivity", "1.8×",
                new Vector2(0f, -186f), 392f, Hex("#38D9F5"), s);

            UnityEngine.UI.Button resumeBtn = CreatePillButton(
                pauseCard, "ResumeButton", "Resume",
                new Vector2(0f, isRoute ? 96f : 44f), new Vector2(392f, 46f),
                SunGold, Hex("#0E131C"), s.Pill, 17f);

            UnityEngine.UI.Button hubBtn = null;
            if (isRoute)
            {
                hubBtn = CreatePillButton(
                    pauseCard, "ReturnHubButton", "Return to Jungle Hub",
                    new Vector2(0f, 38f), new Vector2(392f, 44f),
                    GlassSoft, TextPrimary, s.Pill, 15f);
            }

            pauseOverlay.gameObject.SetActive(false);

            speedHud.BindElements(
                player,
                speedTxt, peakTxt, stateTxt, stateBg,
                sprintBar, upperBar, lowerBar, speedAccent,
                charNameTxt, charStatsTxt, camModeTxt, charDot,
                poleTxt, techTxt, pauseOverlay.gameObject);

            speedHud.BindMinimalExtras(
                debugPanel.gameObject,
                fovSlider, fovVal,
                sensSlider, sensVal,
                resumeBtn, hubBtn);
        }

        // =========================================================================
        // 3b. COMPACT ROUTE TIMER + STYLISH ANIMATED DMC STYLE RANK BADGE (D -> SSS)
        // =========================================================================

        private static void BuildMinimalRouteHud(
            Transform canvasRoot,
            RouteHud routeHud,
            RouteRunManager runManager,
            UiSprites s,
            List<GameObject> hudToHideOnDate)
        {
            // --- TOP-CENTER COMPACT RUN TIMER ---
            RectTransform timerCard = CreateGlassCard(canvasRoot, "TimerPill",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -22f), new Vector2(296f, 84f), GlassDark, s.RoundedPanel, s.RoundedBorder);
            hudToHideOnDate.Add(timerCard.gameObject);

            TMP_Text timerTxt = CreateTmp(timerCard, "TimerNumeral", "00:00.000",
                30f, FontStyles.Bold, TextAlignmentOptions.Center, TextPrimary,
                new Vector2(0f, -10f), new Vector2(268f, 36f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

            TMP_Text pbParTxt = CreateTmp(timerCard, "PbParTick", "PB --:--.--   ·   PAR 01:02.000",
                12f, FontStyles.Normal, TextAlignmentOptions.Center, TextMuted,
                new Vector2(0f, -46f), new Vector2(276f, 18f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

            // Discrete 3-pip checkpoint indicator along bottom edge (clean breathing room below PB/Par)
            var pips = new UnityEngine.UI.Image[3];
            for (int i = 0; i < 3; i++)
            {
                float px = (i - 1) * 16f;
                pips[i] = CreateImg(timerCard, $"CpPip_{i}",
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(px, 8f), new Vector2(7f, 7f), new Color(1f, 1f, 1f, 0.24f), s.Circle, raycast: false);
            }

            // Floating split delta directly below timer pill
            TMP_Text splitTxt = CreateTmp(canvasRoot, "SplitDeltaPop", "",
                15f, FontStyles.Bold, TextAlignmentOptions.Center, ProMint,
                new Vector2(0f, -114f), new Vector2(260f, 24f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            splitTxt.gameObject.SetActive(false);
            hudToHideOnDate.Add(splitTxt.gameObject);

            // --- RIGHT-SIDE ANIMATED DMC STYLE RANK BADGE (D -> SSS) ---
            RectTransform badgeRoot = CreateEmptyRect(canvasRoot, "StyleBadgeRoot",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-34f, 108f), new Vector2(148f, 174f));
            CanvasGroup badgeGroup = badgeRoot.gameObject.AddComponent<CanvasGroup>();
            badgeGroup.alpha = 0.42f;
            hudToHideOnDate.Add(badgeRoot.gameObject);

            RectTransform punchRoot = CreateEmptyRect(badgeRoot, "StyleBadgePunch",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -58f), new Vector2(114f, 114f));

            // Frosted circular disc behind ring
            CreateImg(punchRoot, "DiscBackdrop", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, GlassDark, s.Circle, raycast: false);

            // Soft dynamic rank tint inside disc
            UnityEngine.UI.Image rankBg = CreateImg(punchRoot, "RankGlow",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(88f, 88f), new Color(0.54f, 0.60f, 0.68f, 0.12f), s.Circle, raycast: false);

            // Subtle ring track
            CreateImg(punchRoot, "RingTrack", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.12f), s.StyleRingTrack, raycast: false);

            // Crisp radial draining ring
            UnityEngine.UI.Image drainRing = CreateImg(punchRoot, "DrainingRing", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, SunGold, s.StyleRing, raycast: false);
            drainRing.type = UnityEngine.UI.Image.Type.Filled;
            drainRing.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            drainRing.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            drainRing.fillClockwise = true;
            drainRing.fillAmount = 0f;

            // Bold Rank letter (D -> SSS)
            TMP_Text rankTxt = CreateTmp(punchRoot, "RankLetter", "D",
                42f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, TextSecondary,
                Vector2.zero, new Vector2(92f, 64f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            rankTxt.enableAutoSizing = true;
            rankTxt.fontSizeMin = 26f;
            rankTxt.fontSizeMax = 44f;

            // Subtle score / combo caption below ring
            TMP_Text scoreTxt = CreateTmp(badgeRoot, "StyleScoreCaption", "STYLE",
                13f, FontStyles.Bold, TextAlignmentOptions.Center, TextPrimary,
                new Vector2(0f, 38f), new Vector2(148f, 20f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));

            // Brief skill pop pill (e.g. "Whip × Slam") with clean dark glass backing for sky legibility
            RectTransform skillPopPill = CreatePanel(badgeRoot, "SkillPopPill",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 4f), new Vector2(174f, 28f), GlassDark, s.Pill, raycast: false);
            TMP_Text skillPopTxt = CreateTmp(skillPopPill, "SkillPopLabel", "",
                14f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, SunGold,
                Vector2.zero, new Vector2(162f, 24f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            skillPopPill.gameObject.SetActive(false);

            routeHud.BindElements(
                runManager,
                sectionTxt: null,
                timerTxt, pbParTxt, splitTxt,
                scoreTxt, drainRing, rankTxt, rankBg, skillPopTxt,
                finishRoot: null, finishTitle: null, finishStats: null, finishRank: null);

            routeHud.BindMinimalExtras(badgeGroup, punchRoot, pips);
        }

        // =========================================================================
        // 4. DIEGETIC SMARTPHONE INTERFACE (HUB CONTACTS, GALLERY, PROFILE, SETTINGS)
        // =========================================================================

        private static void BuildDiegeticSmartphoneHud(
            Transform canvasRoot,
            SmartphoneHud phoneHud,
            UiSprites s)
        {
            // Clean Hub interaction prompt pill (bottom-center, zero skew)
            RectTransform promptPill = CreateGlassCard(canvasRoot, "InteractPrompt",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 44f), new Vector2(410f, 46f), GlassDeep, s.Pill, s.PillBorder);
            TMP_Text promptTxt = CreateTmp(promptPill, "PromptText", "[E]  Open Sanctuary Phone  ·  [TAB]",
                15f, FontStyles.Bold, TextAlignmentOptions.Center, SunGold,
                Vector2.zero, new Vector2(384f, 34f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            promptPill.gameObject.SetActive(false);

            // Full-screen soft dimmed overlay
            RectTransform overlayRoot = CreatePanel(canvasRoot, "SmartphoneOverlay",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.03f, 0.05f, 0.08f, 0.44f), s.WhitePixel, raycast: true);
            CanvasGroup phoneCg = overlayRoot.gameObject.AddComponent<CanvasGroup>();

            // Clicking outside phone closes cleanly
            UnityEngine.UI.Button backdropBtn = overlayRoot.gameObject.AddComponent<UnityEngine.UI.Button>();
            backdropBtn.transition = Selectable.Transition.None;

            // --- SLEEK ROUNDED SMARTPHONE BEZEL (436 x 826) ---
            RectTransform bezel = CreatePanel(overlayRoot, "PhoneBezel",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(436f, 826f), Hex("#0B0E16", 0.98f), s.PhoneBezel, raycast: true);

            // Outer titanium sheen hairline
            CreateImg(bezel, "BezelRim", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.95f, 0.96f, 1f, 0.18f), s.RoundedBorder, raycast: false);

            // Inner frosted glass screen (inset 10px)
            RectTransform screen = CreatePanel(bezel, "PhoneScreen",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-20f, -20f), Hex("#141926", 0.97f), s.RoundedPanel, raycast: true);
            screen.gameObject.AddComponent<RectMask2D>();

            // Subtle warm atmospheric top glow inside screen
            CreateImg(screen, "ScreenTopGlow",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 180f), new Color(0.96f, 0.80f, 0.44f, 0.06f), s.WhitePixel, raycast: false);

            // Dynamic Island speaker pill
            CreateImg(screen, "DynamicIsland",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(104f, 22f), Hex("#090B10"), s.Pill, raycast: false);

            // Top Status Bar (time left, Hearts & battery right)
            CreateTmp(screen, "StatusTime", "9:41", 13f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextPrimary,
                new Vector2(22f, -23f), new Vector2(70f, 22f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            TMP_Text statusHearts = CreateTmp(screen, "StatusHearts", "<color=#FF5B8E>♥</color> 0/12",
                13f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, TextPrimary,
                new Vector2(-22f, -23f), new Vector2(110f, 22f), new Vector2(1f, 1f), new Vector2(1f, 1f));

            // Content Viewport (between Status Bar at top 48px and Bottom Dock at bottom 72px)
            RectTransform contentViewport = CreateEmptyRect(screen, "ContentViewport",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 12f), new Vector2(-28f, -124f));

            // =====================================================
            // PAGE 1: CONTACTS / GALLERY GRID (2x2 PORTRAIT CARDS)
            // =====================================================
            RectTransform contactsPage = CreateEmptyRect(contentViewport, "ContactsPage",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            CreateTmp(contactsPage, "ContactsTitle", "Sanctuary Contacts",
                24f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextPrimary,
                new Vector2(2f, -20f), new Vector2(360f, 32f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            CreateTmp(contactsPage, "ContactsSub", "Tap a partner to open gallery & start a date",
                13f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, TextMuted,
                new Vector2(2f, -44f), new Vector2(360f, 20f), new Vector2(0f, 1f), new Vector2(0f, 1f));

            SmartphoneContactMeta[] metas = BuildContactMetadata();
            var gridCards = new SmartphoneGridCardRefs[4];

            float cardW = 186f;
            float cardH = 286f;
            float gapX = 12f;
            float gapY = 14f;
            float gridTopY = -66f;

            for (int i = 0; i < 4; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float x = col == 0 ? 0f : (cardW + gapX);
                float y = gridTopY - row * (cardH + gapY);

                SmartphoneContactMeta m = metas[i];
                RectTransform card = CreatePanel(contactsPage, $"ContactCard_{m.displayName}",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x, y), new Vector2(cardW, cardH), GlassCard, s.RoundedPanel, raycast: true);
                card.gameObject.AddComponent<RectMask2D>();

                UnityEngine.UI.Button cardBtn = card.gameObject.AddComponent<UnityEngine.UI.Button>();
                cardBtn.targetGraphic = card.GetComponent<UnityEngine.UI.Image>();
                ColorBlock cb = cardBtn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
                cb.pressedColor = new Color(0.88f, 0.88f, 0.92f, 1f);
                cardBtn.colors = cb;

                // Full-bleed in-engine Poiyomi portrait!
                UnityEngine.UI.Image portImg = CreateImg(card, "PortraitPhoto",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, Color.white,
                    m.galleryPhotos != null && m.galleryPhotos.Length > 0 ? m.galleryPhotos[0] : s.WhitePixel, raycast: false);

                // Soft dark gradient along bottom 46% for crystal-clear typography
                CreateImg(card, "BottomFade",
                    new Vector2(0f, 0f), new Vector2(1f, 0.52f), new Vector2(0.5f, 0f),
                    Vector2.zero, Vector2.zero, new Color(0.05f, 0.07f, 0.11f, 0.92f), s.GradientBottom, raycast: false);

                // Subtle rounded border rim
                CreateImg(card, "CardRim", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, HairlineRim, s.RoundedBorder, raycast: false);

                // Character accent dot/bar top-left
                UnityEngine.UI.Image accBar = CreateImg(card, "AccentBar",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(10f, -10f), new Vector2(26f, 5f), m.accentColor, s.Pill, raycast: false);

                // Top-right mini rank pill
                RectTransform rankPill = CreatePanel(card, "RankPill",
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-10f, -10f), new Vector2(44f, 22f), Hex("#1D2433", 0.92f), s.Pill, raycast: false);
                TMP_Text rankTxt = CreateTmp(rankPill, "RankTxt", "NEW",
                    11f, FontStyles.Bold, TextAlignmentOptions.Center, TextPrimary,
                    Vector2.zero, new Vector2(42f, 20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

                // Bottom-left Name + Archetype + Hearts
                TMP_Text nameTxt = CreateTmp(card, "Name", m.displayName,
                    20f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextPrimary,
                    new Vector2(12f, 44f), new Vector2(162f, 26f), new Vector2(0f, 0f), new Vector2(0f, 0f));
                TMP_Text subTxt = CreateTmp(card, "Subtitle", m.archetypeSubtitle,
                    12f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, TextSecondary,
                    new Vector2(12f, 26f), new Vector2(162f, 18f), new Vector2(0f, 0f), new Vector2(0f, 0f));
                TMP_Text heartsTxt = CreateTmp(card, "Hearts", DateSceneHud.FormatHeartsRichText(0, 3),
                    15f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextPrimary,
                    new Vector2(12f, 8f), new Vector2(120f, 18f), new Vector2(0f, 0f), new Vector2(0f, 0f));

                gridCards[i] = new SmartphoneGridCardRefs
                {
                    characterId = m.characterId,
                    cardButton = cardBtn,
                    portraitImage = portImg,
                    accentBar = accBar,
                    nameText = nameTxt,
                    subtitleText = subTxt,
                    heartsText = heartsTxt,
                    rankBadgeText = rankTxt,
                    rankBadgeBg = rankPill.GetComponent<UnityEngine.UI.Image>()
                };
            }

            // =====================================================
            // PAGE 2: CHARACTER PROFILE + PHOTO GALLERY + START DATE
            // =====================================================
            RectTransform profilePage = CreateEmptyRect(contentViewport, "ProfilePage",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Top bar: Back pill + Name + Route
            UnityEngine.UI.Button backBtn = CreatePillButton(profilePage, "BackButton", "‹ Cast",
                new Vector2(44f, -18f), new Vector2(88f, 32f), GlassSoft, TextPrimary, s.Pill, 14f,
                anchorMin: new Vector2(0f, 1f), anchorMax: new Vector2(0f, 1f));

            UnityEngine.UI.Image profAccentDot = CreateImg(profilePage, "ProfileAccentDot",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(102f, -18f), new Vector2(10f, 10f), SunGold, s.Circle, raycast: false);

            TMP_Text profNameTxt = CreateTmp(profilePage, "ProfileName", "Solana",
                22f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextPrimary,
                new Vector2(120f, -14f), new Vector2(160f, 26f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            TMP_Text profRouteTxt = CreateTmp(profilePage, "ProfileRoute", "Cascading Temple Chutes",
                12f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, TextMuted,
                new Vector2(120f, -34f), new Vector2(260f, 18f), new Vector2(0f, 1f), new Vector2(0f, 1f));

            // Hero Photo Viewer (384 x 256) with clean aspect-envelope framing (zero pillarboxes, zero stretch)
            RectTransform heroFrame = CreatePanel(profilePage, "HeroPhotoFrame",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -50f), new Vector2(384f, 256f), GlassCard, s.RoundedPanel, raycast: false);
            heroFrame.gameObject.AddComponent<RectMask2D>();

            UnityEngine.UI.Image heroImg = CreateImg(heroFrame, "HeroPhotoImage",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.62f),
                new Vector2(0f, 24f), new Vector2(384f, 480f), Color.white, metas[0].galleryPhotos[0], raycast: false);
            heroImg.preserveAspect = false;

            CreateImg(heroFrame, "HeroCaptionFade",
                new Vector2(0f, 0f), new Vector2(1f, 0.30f), new Vector2(0.5f, 0f),
                Vector2.zero, Vector2.zero, new Color(0.05f, 0.07f, 0.11f, 0.90f), s.GradientBottom, raycast: false);
            CreateImg(heroFrame, "HeroRim", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, HairlineRim, s.RoundedBorder, raycast: false);

            TMP_Text heroCaption = CreateTmp(heroFrame, "HeroCaption", "Sunlit Sanctuary Courtyard",
                13f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextPrimary,
                new Vector2(14f, 14f), new Vector2(356f, 22f), new Vector2(0f, 0f), new Vector2(0f, 0f));

            // Optional Lock Overlay for photo #3 before first date clear
            RectTransform lockOverlay = CreatePanel(heroFrame, "PhotoLockOverlay",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.06f, 0.08f, 0.13f, 0.55f), s.WhitePixel, raycast: false);
            TMP_Text lockLbl = CreateTmp(lockOverlay, "LockLabel", "Complete 1 Date to Unlock Snapshot",
                14f, FontStyles.Bold, TextAlignmentOptions.Center, SunGold,
                Vector2.zero, new Vector2(320f, 36f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            lockOverlay.gameObject.SetActive(false);

            // 3 Clickable Gallery Thumbnails (clean head-centered crop, hollow accent border!)
            var thumbBtns = new UnityEngine.UI.Button[3];
            var thumbImgs = new UnityEngine.UI.Image[3];
            var thumbBorders = new UnityEngine.UI.Image[3];
            for (int i = 0; i < 3; i++)
            {
                float tx = (i - 1) * 130f;
                RectTransform tCard = CreatePanel(profilePage, $"GalleryThumb_{i}",
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(tx, -314f), new Vector2(122f, 64f), GlassCard, s.RoundedPanel, raycast: true);
                tCard.gameObject.AddComponent<RectMask2D>();
                thumbBtns[i] = tCard.gameObject.AddComponent<UnityEngine.UI.Button>();
                thumbImgs[i] = CreateImg(tCard, "ThumbImg",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.65f),
                    new Vector2(0f, 12f), new Vector2(122f, 152f), Color.white, metas[0].galleryPhotos[i], raycast: false);
                thumbBorders[i] = CreateImg(tCard, "ThumbBorder", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, HairlineRim, s.RoundedBorder, raycast: false);
            }

            // Mastery & Records Strip (Hearts | Best Time | Top Style)
            RectTransform statsStrip = CreateGlassCard(profilePage, "StatsStrip",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -388f), new Vector2(384f, 62f), GlassCard, s.RoundedPanel, s.RoundedBorder);

            CreateTmp(statsStrip, "HeartsCap", "MASTERY", 10f, FontStyles.Bold, TextAlignmentOptions.Center, TextMuted,
                new Vector2(-124f, -14f), new Vector2(116f, 16f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            TMP_Text profHeartsTxt = CreateTmp(statsStrip, "HeartsVal", DateSceneHud.FormatHeartsRichText(0, 3),
                20f, FontStyles.Bold, TextAlignmentOptions.Center, TextPrimary,
                new Vector2(-124f, -38f), new Vector2(116f, 26f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

            CreateTmp(statsStrip, "TimeCap", "BEST TIME", 10f, FontStyles.Bold, TextAlignmentOptions.Center, TextMuted,
                new Vector2(0f, -14f), new Vector2(130f, 16f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            TMP_Text profTimeTxt = CreateTmp(statsStrip, "TimeVal", "--:--.---",
                16f, FontStyles.Bold, TextAlignmentOptions.Center, TextPrimary,
                new Vector2(0f, -38f), new Vector2(130f, 24f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

            CreateTmp(statsStrip, "StyleCap", "TOP STYLE", 10f, FontStyles.Bold, TextAlignmentOptions.Center, TextMuted,
                new Vector2(124f, -14f), new Vector2(116f, 16f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            TMP_Text profStyleTxt = CreateTmp(statsStrip, "StyleVal", "—",
                20f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, SunGold,
                new Vector2(124f, -38f), new Vector2(116f, 26f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

            // Playstyle Tags Row (2 clean pills, zero raw spring constants!)
            RectTransform tag1Pill = CreatePanel(profilePage, "Tag1Pill",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(2f, -460f), new Vector2(186f, 28f), new Color(1f, 0.82f, 0.30f, 0.16f), s.Pill, raycast: false);
            TMP_Text tag1Txt = CreateTmp(tag1Pill, "Tag1Txt", "Slide Specialist",
                13f, FontStyles.Bold, TextAlignmentOptions.Center, TextPrimary,
                Vector2.zero, new Vector2(174f, 24f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

            RectTransform tag2Pill = CreatePanel(profilePage, "Tag2Pill",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-2f, -460f), new Vector2(186f, 28f), new Color(1f, 0.82f, 0.30f, 0.16f), s.Pill, raycast: false);
            TMP_Text tag2Txt = CreateTmp(tag2Pill, "Tag2Txt", "Slam-Bounce",
                13f, FontStyles.Bold, TextAlignmentOptions.Center, TextPrimary,
                Vector2.zero, new Vector2(174f, 24f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

            // 2 Short Human-Readable Pro / Con Rows
            RectTransform proConCard = CreateGlassCard(profilePage, "ProConCard",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -498f), new Vector2(384f, 84f), GlassCard, s.RoundedPanel, s.RoundedBorder);

            RectTransform proBadge = CreatePanel(proConCard, "ProIcon",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(12f, -24f), new Vector2(22f, 22f), new Color(0.36f, 0.88f, 0.60f, 0.22f), s.Circle, raycast: false);
            CreateTmp(proBadge, "Plus", "+", 15f, FontStyles.Bold, TextAlignmentOptions.Center, ProMint,
                Vector2.zero, new Vector2(20f, 20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            TMP_Text proTxt = CreateTmp(proConCard, "ProText", "Glued downhill slides & huge rebound bounces",
                13f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, TextPrimary,
                new Vector2(44f, -24f), new Vector2(328f, 28f), new Vector2(0f, 1f), new Vector2(0f, 0.5f));

            RectTransform conBadge = CreatePanel(proConCard, "ConIcon",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(12f, -60f), new Vector2(22f, 22f), new Color(0.96f, 0.62f, 0.34f, 0.22f), s.Circle, raycast: false);
            CreateTmp(conBadge, "Minus", "−", 15f, FontStyles.Bold, TextAlignmentOptions.Center, ConAmber,
                Vector2.zero, new Vector2(20f, 20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            TMP_Text conTxt = CreateTmp(proConCard, "ConText", "Heavier recovery on steep uphill climbs",
                13f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, TextSecondary,
                new Vector2(44f, -60f), new Vector2(328f, 28f), new Vector2(0f, 1f), new Vector2(0f, 0.5f));

            // Bold "Start Date" Button!
            UnityEngine.UI.Button startDateBtn = CreatePillButton(profilePage, "StartDateButton", "Start Date  ·  Solana",
                new Vector2(0f, 32f), new Vector2(384f, 52f), SunGold, Hex("#0D1119"), s.Pill, 18f);
            UnityEngine.UI.Image startDateBg = startDateBtn.GetComponent<UnityEngine.UI.Image>();
            TMP_Text startDateLbl = startDateBtn.GetComponentInChildren<TMP_Text>();

            profilePage.gameObject.SetActive(false);

            // =====================================================
            // PAGE 3: SETTINGS APP (FOV, SENSITIVITY, F3 DEBUG HUD)
            // =====================================================
            RectTransform settingsPage = CreateEmptyRect(contentViewport, "SettingsPage",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            CreateTmp(settingsPage, "SettingsTitle", "Settings",
                24f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextPrimary,
                new Vector2(2f, -20f), new Vector2(360f, 32f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            CreateTmp(settingsPage, "SettingsSub", "Camera, feel & developer telemetry options",
                13f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, TextMuted,
                new Vector2(2f, -44f), new Vector2(360f, 20f), new Vector2(0f, 1f), new Vector2(0f, 1f));

            RectTransform camCard = CreateGlassCard(settingsPage, "CameraSettingsCard",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -74f), new Vector2(384f, 176f), GlassCard, s.RoundedPanel, s.RoundedBorder);

            (UnityEngine.UI.Slider setFovSlider, TMP_Text setFovVal) = CreateModernSliderRow(
                camCard, "SettingsFovRow", "First-Person FOV", "95°",
                new Vector2(0f, -44f), 344f, SunGold, s);
            (UnityEngine.UI.Slider setSensSlider, TMP_Text setSensVal) = CreateModernSliderRow(
                camCard, "SettingsSensRow", "Camera Sensitivity", "1.8×",
                new Vector2(0f, -118f), 344f, Hex("#38D9F5"), s);

            // Debug Telemetry Toggle Row
            RectTransform devCard = CreateGlassCard(settingsPage, "DebugHudCard",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -264f), new Vector2(384f, 76f), GlassCard, s.RoundedPanel, s.RoundedBorder);
            CreateTmp(devCard, "DevTitle", "Developer Telemetry HUD",
                15f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextPrimary,
                new Vector2(18f, -24f), new Vector2(250f, 22f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            CreateTmp(devCard, "DevSub", "Show spring & physics readout  [F3]",
                12f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, TextMuted,
                new Vector2(18f, -48f), new Vector2(250f, 18f), new Vector2(0f, 1f), new Vector2(0f, 1f));

            UnityEngine.UI.Button debugBtn = CreatePillButton(devCard, "DebugToggleBtn", "OFF",
                new Vector2(-46f, 0f), new Vector2(68f, 34f), Hex("#2B3345"), TextPrimary, s.Pill, 13f,
                anchorMin: new Vector2(1f, 0.5f), anchorMax: new Vector2(1f, 0.5f));
            UnityEngine.UI.Image debugBg = debugBtn.GetComponent<UnityEngine.UI.Image>();
            TMP_Text debugTxt = debugBtn.GetComponentInChildren<TMP_Text>();

            // Clean Compact Controls Card (tucked cleanly inside Settings instead of cluttering gameplay HUD!)
            RectTransform ctrlCard = CreateGlassCard(settingsPage, "ControlsRefCard",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -356f), new Vector2(384f, 226f), GlassCard, s.RoundedPanel, s.RoundedBorder);
            CreateTmp(ctrlCard, "CtrlHeader", "MOVEMENT CONTROLS",
                11f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, SunGold,
                new Vector2(18f, -20f), new Vector2(340f, 18f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            TMP_Text ctrlBody = CreateTmp(ctrlCard, "CtrlBody",
                "WASD  ·  Move & Air-Strafe\n" +
                "Shift  ·  Hold to Sprint\n" +
                "C / Ctrl  ·  Crouch & Downhill Slide\n" +
                "Space  ·  Jump / Wall-Kick / Slam-Bounce\n" +
                "E  ·  Speed Pole Slingshot & Interact\n" +
                "V  ·  Toggle 1st / 3rd Person Camera\n" +
                "R / H  ·  Quick Restart / Return to Hub",
                13f, FontStyles.Normal, TextAlignmentOptions.TopLeft, TextSecondary,
                new Vector2(18f, -44f), new Vector2(348f, 170f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            ctrlBody.lineSpacing = 12f;

            settingsPage.gameObject.SetActive(false);

            // =====================================================
            // BOTTOM NAVIGATION DOCK + HOME INDICATOR BAR
            // =====================================================
            RectTransform dock = CreatePanel(screen, "BottomDock",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(-28f, 52f), Hex("#0F131D", 0.94f), s.Pill, raycast: true);
            CreateImg(dock, "DockRim", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, HairlineRim, s.PillBorder, raycast: false);

            UnityEngine.UI.Button navCastBtn = CreatePillButton(dock, "NavContacts", "Cast",
                new Vector2(-120f, 0f), new Vector2(114f, 38f), new Color(0.95f, 0.78f, 0.32f, 0.22f), TextPrimary, s.Pill, 14f,
                anchorMin: new Vector2(0.5f, 0.5f), anchorMax: new Vector2(0.5f, 0.5f));
            UnityEngine.UI.Button navSetBtn = CreatePillButton(dock, "NavSettings", "Settings",
                new Vector2(0f, 0f), new Vector2(114f, 38f), new Color(1f, 1f, 1f, 0.04f), TextPrimary, s.Pill, 14f,
                anchorMin: new Vector2(0.5f, 0.5f), anchorMax: new Vector2(0.5f, 0.5f));
            UnityEngine.UI.Button navCloseBtn = CreatePillButton(dock, "NavClose", "Close",
                new Vector2(120f, 0f), new Vector2(114f, 38f), new Color(1f, 1f, 1f, 0.08f), TextSecondary, s.Pill, 14f,
                anchorMin: new Vector2(0.5f, 0.5f), anchorMax: new Vector2(0.5f, 0.5f));

            // Sleek iOS-style home indicator pill
            CreateImg(screen, "HomeIndicator",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(124f, 4f), new Color(1f, 1f, 1f, 0.28f), s.Pill, raycast: false);

            overlayRoot.gameObject.SetActive(false);

            phoneHud.BindAll(
                promptPill.gameObject, promptTxt,
                overlayRoot.gameObject, phoneCg, bezel, statusHearts, backdropBtn,
                contactsPage.gameObject, profilePage.gameObject, settingsPage.gameObject,
                metas, gridCards,
                backBtn, profNameTxt, profRouteTxt, profAccentDot,
                heroImg, heroCaption, lockOverlay.gameObject, lockLbl,
                thumbBtns, thumbImgs, thumbBorders,
                profHeartsTxt, profTimeTxt, profStyleTxt,
                tag1Txt, tag2Txt, tag1Pill.GetComponent<UnityEngine.UI.Image>(), tag2Pill.GetComponent<UnityEngine.UI.Image>(),
                proTxt, conTxt,
                startDateBtn, startDateBg, startDateLbl,
                setFovSlider, setFovVal, setSensSlider, setSensVal,
                debugBtn, debugBg, debugTxt,
                navCastBtn, navCastBtn.GetComponent<UnityEngine.UI.Image>(),
                navSetBtn, navSetBtn.GetComponent<UnityEngine.UI.Image>(),
                navCloseBtn);
        }

        // =========================================================================
        // 4b. RESTYLED MODERN-ANIME / SMARTPHONE DATE SCENE PRESENTATION
        // =========================================================================

        private static void BuildModernDateSceneHud(
            Transform canvasRoot,
            DateSceneHud dateHud,
            UiSprites s)
        {
            // Subtle bottom cinematic framing gradient (leaves live Poiyomi character crystal clear!)
            RectTransform vignetteRoot = CreateImg(canvasRoot, "DateFramingVignette",
                new Vector2(0f, 0f), new Vector2(1f, 0.48f), new Vector2(0.5f, 0f),
                Vector2.zero, Vector2.zero, new Color(0.05f, 0.07f, 0.11f, 0.72f), s.GradientBottom, raycast: false).rectTransform;
            vignetteRoot.gameObject.SetActive(false);

            // 1. Clean Translucent DATE CLEAR! Ribbon
            RectTransform clearBanner = CreateGlassCard(canvasRoot, "DateClearBanner",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 120f), new Vector2(640f, 124f), GlassDeep, s.RoundedPanel, s.RoundedBorder);
            TMP_Text clearTitle = CreateTmp(clearBanner, "ClearTitle", "Date Clear",
                28f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextPrimary,
                new Vector2(36f, 20f), new Vector2(440f, 38f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            TMP_Text clearSub = CreateTmp(clearBanner, "ClearSub", "Solana  ·  00:54.210  ·  Style 2,840",
                15f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, TextSecondary,
                new Vector2(36f, -20f), new Vector2(440f, 26f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            TMP_Text clearRank = CreateTmp(clearBanner, "ClearRank", "S",
                68f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, SunGold,
                new Vector2(-58f, 0f), new Vector2(96f, 96f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f));
            clearBanner.gameObject.SetActive(false);

            // 2. Intimate Frosted-Glass Dialogue Frame (bottom-anchored, sleek & compact, zero skew!)
            RectTransform vnRoot = CreateGlassCard(canvasRoot, "DateDialogueFrame",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 32f), new Vector2(1140f, 168f), GlassDeep, s.RoundedPanel, s.RoundedBorder);

            UnityEngine.UI.Button advanceBtn = vnRoot.gameObject.AddComponent<UnityEngine.UI.Button>();
            advanceBtn.transition = Selectable.Transition.None;

            // Floating speaker pill overlapping top-left corner of dialogue card
            RectTransform speakerPill = CreatePanel(vnRoot, "SpeakerPill",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(28f, 0f), new Vector2(174f, 38f), SunGold, s.Pill, raycast: false);
            UnityEngine.UI.Image speakerBg = speakerPill.GetComponent<UnityEngine.UI.Image>();
            TMP_Text speakerTxt = CreateTmp(speakerPill, "SpeakerName", "Solana",
                18f, FontStyles.Bold, TextAlignmentOptions.Center, Hex("#0D1119"),
                Vector2.zero, new Vector2(160f, 32f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

            // Subtle run summary pill top-right
            RectTransform summaryPill = CreatePanel(vnRoot, "RunSummaryPill",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-28f, 0f), new Vector2(300f, 30f), GlassCard, s.Pill, raycast: false);
            TMP_Text runBadgeTxt = CreateTmp(summaryPill, "RunSummaryText", "Rank S  ·  00:54.210  ·  2,840 Style",
                12f, FontStyles.Bold, TextAlignmentOptions.Center, TextSecondary,
                Vector2.zero, new Vector2(284f, 24f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

            TMP_Text bodyTxt = CreateTmp(vnRoot, "DialogueBody", "",
                23f, FontStyles.Normal, TextAlignmentOptions.TopLeft, TextPrimary,
                new Vector2(36f, -34f), new Vector2(1068f, 114f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            bodyTxt.textWrappingMode = TextWrappingModes.Normal;
            bodyTxt.lineSpacing = 8f;

            TMP_Text hintTxt = CreateTmp(vnRoot, "ContinueHint", "Continue  ▸",
                13f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, SunGold,
                new Vector2(-32f, 18f), new Vector2(180f, 24f), new Vector2(1f, 0f), new Vector2(1f, 0f));
            vnRoot.gameObject.SetActive(false);

            // 3. Sleek Choice Pills (right-aligned so character on left-third is completely unobstructed)
            RectTransform choicesRoot = CreateEmptyRect(canvasRoot, "DateChoicesContainer",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-56f, 68f), new Vector2(560f, 300f));

            var choiceBtns = new UnityEngine.UI.Button[3];
            var choiceLabels = new TMP_Text[3];
            var choiceSubs = new TMP_Text[3];

            for (int i = 0; i < 3; i++)
            {
                float cy = 96f - i * 98f;
                RectTransform cCard = CreateGlassCard(choicesRoot, $"ChoicePill_{i}",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, cy), new Vector2(552f, 84f), GlassDeep, s.RoundedPanel, s.RoundedBorder);

                UnityEngine.UI.Button cBtn = cCard.gameObject.AddComponent<UnityEngine.UI.Button>();
                cBtn.targetGraphic = cCard.GetComponent<UnityEngine.UI.Image>();
                ColorBlock cb = cBtn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.22f, 1.18f, 1.06f, 1f);
                cb.pressedColor = new Color(0.88f, 0.85f, 0.78f, 1f);
                cBtn.colors = cb;

                TMP_Text cSub = CreateTmp(cCard, "ChoiceTone", $"[{i + 1}]  Sincere · Devoted",
                    11f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, SunGold,
                    new Vector2(22f, -14f), new Vector2(508f, 18f), new Vector2(0f, 1f), new Vector2(0f, 1f));
                TMP_Text cLbl = CreateTmp(cCard, "ChoiceLabel", "",
                    16f, FontStyles.Normal, TextAlignmentOptions.TopLeft, TextPrimary,
                    new Vector2(22f, -34f), new Vector2(508f, 44f), new Vector2(0f, 1f), new Vector2(0f, 1f));
                cLbl.textWrappingMode = TextWrappingModes.Normal;

                choiceBtns[i] = cBtn;
                choiceLabels[i] = cLbl;
                choiceSubs[i] = cSub;
            }
            choicesRoot.gameObject.SetActive(false);

            // 4. Refined Ending & Photo-Unlock Card (right half, keeping smiling live character visible on left!)
            RectTransform endCard = CreateGlassCard(canvasRoot, "DateEndingCard",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-64f, 0f), new Vector2(520f, 468f), GlassDeep, s.RoundedPanel, s.RoundedBorder);

            CreateTmp(endCard, "EndTag", "DATE COMPLETE",
                12f, FontStyles.Bold, TextAlignmentOptions.Center, SunGold,
                new Vector2(0f, -30f), new Vector2(440f, 20f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            TMP_Text endTitle = CreateTmp(endCard, "EndingTitle", "S-Rank Soulmate",
                34f, FontStyles.Bold, TextAlignmentOptions.Center, TextPrimary,
                new Vector2(0f, -64f), new Vector2(468f, 44f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            TMP_Text endSub = CreateTmp(endCard, "EndingSubtitle", "Solana · Quiet Sanctuary Pact",
                14f, FontStyles.Normal, TextAlignmentOptions.Center, TextSecondary,
                new Vector2(0f, -104f), new Vector2(460f, 22f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

            TMP_Text endHearts = CreateTmp(endCard, "EndingHearts", DateSceneHud.FormatHeartsRichText(3, 3),
                44f, FontStyles.Bold, TextAlignmentOptions.Center, TextPrimary,
                new Vector2(0f, -154f), new Vector2(360f, 54f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));

            // Photo-Unlock Feedback Pill
            RectTransform photoUnlock = CreatePanel(endCard, "PhotoUnlockPill",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -206f), new Vector2(420f, 36f), new Color(1.00f, 0.36f, 0.56f, 0.16f), s.Pill, raycast: false);
            TMP_Text photoUnlockTxt = CreateTmp(photoUnlock, "PhotoUnlockText", "★  Gallery Snapshot Unlocked on Phone",
                13f, FontStyles.Bold, TextAlignmentOptions.Center, Hex("#FF8FB2"),
                Vector2.zero, new Vector2(400f, 28f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

            // Clean Stats Box
            RectTransform endStatsBox = CreateGlassCard(endCard, "EndStatsBox",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -258f), new Vector2(440f, 76f), GlassCard, s.RoundedPanel, s.RoundedBorder);
            TMP_Text endStats = CreateTmp(endStatsBox, "EndingStats", "",
                15f, FontStyles.Normal, TextAlignmentOptions.Center, TextSecondary,
                Vector2.zero, new Vector2(420f, 62f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            endStats.lineSpacing = 6f;

            // Return to Hub + Run Again Buttons
            UnityEngine.UI.Button hubBtn = CreatePillButton(endCard, "ReturnHubButton", "Return to Hub",
                new Vector2(-112f, 52f), new Vector2(210f, 48f), SunGold, Hex("#0D1119"), s.Pill, 16f);
            UnityEngine.UI.Button retryBtn = CreatePillButton(endCard, "RunAgainButton", "Run Again",
                new Vector2(112f, 52f), new Vector2(210f, 48f), GlassSoft, TextPrimary, s.Pill, 16f);

            endCard.gameObject.SetActive(false);

            dateHud.BindElements(
                clearBanner.gameObject, clearTitle, clearRank, clearSub,
                vnRoot.gameObject, speakerTxt, runBadgeTxt, bodyTxt, hintTxt, advanceBtn,
                choicesRoot.gameObject, choiceBtns, choiceLabels, choiceSubs,
                endCard.gameObject, endTitle, endSub, endHearts, endStats, hubBtn, retryBtn);

            dateHud.BindModernExtras(vignetteRoot.gameObject, speakerBg, photoUnlock.gameObject, photoUnlockTxt);
        }

        // =========================================================================
        // CHARACTER METADATA & REAL IN-ENGINE PORTRAIT LOADING
        // =========================================================================

        private static SmartphoneContactMeta[] BuildContactMetadata()
        {
            Sprite LoadPhoto(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{PortraitsDir}/{name}");

            return new[]
            {
                new SmartphoneContactMeta
                {
                    characterId = "solana",
                    displayName = "Solana",
                    archetypeSubtitle = "Slide & Bounce",
                    routeId = "cascading-temple-chutes",
                    routeDisplayName = "Cascading Temple Chutes",
                    accentColor = Hex("#F5C842"),
                    tag1 = "Slide Specialist",
                    tag2 = "Slam-Bounce",
                    proText = "Glued downhill slides & massive rebound bounces",
                    conText = "Heavier recovery on steep uphill climbs",
                    galleryPhotos = new[]
                    {
                        LoadPhoto("Portrait_Solana_01.png"),
                        LoadPhoto("Portrait_Solana_02.png"),
                        LoadPhoto("Portrait_Solana_03.png")
                    },
                    photoCaptions = new[]
                    {
                        "Sunlit Sanctuary Courtyard",
                        "Cascading Temple Chutes",
                        "Quiet Smile · Date Snapshot"
                    }
                },
                new SmartphoneContactMeta
                {
                    characterId = "kora",
                    displayName = "Kora",
                    archetypeSubtitle = "Drift Sprinter",
                    routeId = "emerald-canopy-run",
                    routeDisplayName = "Emerald Canopy Run",
                    accentColor = Hex("#38D9F5"),
                    tag1 = "Inertia Whip",
                    tag2 = "Air Carry",
                    proText = "Explosive lateral whips & effortless canopy carry",
                    conText = "Wide drift arcs require smooth early steering",
                    galleryPhotos = new[]
                    {
                        LoadPhoto("Portrait_Kora_01.png"),
                        LoadPhoto("Portrait_Kora_02.png"),
                        LoadPhoto("Portrait_Kora_03.png")
                    },
                    photoCaptions = new[]
                    {
                        "Sunlit Sanctuary Courtyard",
                        "Emerald Canopy Run",
                        "Cloud-Gazing · Date Snapshot"
                    }
                },
                new SmartphoneContactMeta
                {
                    characterId = "vexa",
                    displayName = "Vexa",
                    archetypeSubtitle = "Juggernaut",
                    routeId = "sunken-monolith-abyss",
                    routeDisplayName = "Sunken Monolith Abyss",
                    accentColor = Hex("#FF4D8D"),
                    tag1 = "Balanced Power",
                    tag2 = "Wall-Kick Chain",
                    proText = "Unstoppable momentum & rock-solid heavy landings",
                    conText = "Slower acceleration from a complete standstill",
                    galleryPhotos = new[]
                    {
                        LoadPhoto("Portrait_Vexa_01.png"),
                        LoadPhoto("Portrait_Vexa_02.png"),
                        LoadPhoto("Portrait_Vexa_03.png")
                    },
                    photoCaptions = new[]
                    {
                        "Sunlit Sanctuary Courtyard",
                        "Sunken Monolith Abyss",
                        "Rival's Grin · Date Snapshot"
                    }
                },
                new SmartphoneContactMeta
                {
                    characterId = "lumi",
                    displayName = "Lumi",
                    archetypeSubtitle = "Acrobat",
                    routeId = "spire-vine-ascent",
                    routeDisplayName = "Spire Vine Ascent",
                    accentColor = Hex("#B8EC36"),
                    tag1 = "Featherweight",
                    tag2 = "Air Acrobat",
                    proText = "Razor-sharp air-strafes & instant burst agility",
                    conText = "Lighter slam rebound & quicker coast bleed",
                    galleryPhotos = new[]
                    {
                        LoadPhoto("Portrait_Lumi_01.png"),
                        LoadPhoto("Portrait_Lumi_02.png"),
                        LoadPhoto("Portrait_Lumi_03.png")
                    },
                    photoCaptions = new[]
                    {
                        "Sunlit Sanctuary Courtyard",
                        "Spire Vine Ascent",
                        "Summit Victory · Date Snapshot"
                    }
                }
            };
        }

        // =========================================================================
        // HELPERS
        // =========================================================================

        private static UiSprites LoadSprites()
        {
            return new UiSprites
            {
                RoundedPanel = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/UI_RoundedPanel_24.png"),
                PhoneBezel = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/UI_PhoneBezel_34.png"),
                RoundedBorder = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/UI_RoundedBorder_24.png"),
                Pill = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/UI_RoundedPill.png"),
                PillBorder = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/UI_PillBorder.png"),
                Circle = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/UI_Circle.png"),
                StyleRing = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/UI_StyleRing.png"),
                StyleRingTrack = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/UI_StyleRingTrack.png"),
                GradientBottom = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/UI_GradientBottom.png"),
                WhitePixel = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/WhitePixel.png")
            };
        }

        private static Material EnsureSlamAirWaveMaterial()
        {
            string matPath = $"{VfxDir}/SlamAirWave.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader sh = Shader.Find("JungleMomentum/VFX/SlamAirWaveURP");
            if (mat == null && sh != null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat != null && sh != null && mat.shader != sh)
            {
                mat.shader = sh;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static void EnsureCleanEventSystem()
        {
            EventSystem[] systems = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include);
            for (int i = 1; i < systems.Length; i++)
                UnityEngine.Object.DestroyImmediate(systems[i].gameObject);

            EventSystem es = systems.Length > 0 ? systems[0] : new GameObject("EventSystem").AddComponent<EventSystem>();
            if (es.GetComponent<InputSystemUIInputModule>() == null)
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            var standalone = es.GetComponent<StandaloneInputModule>();
            if (standalone != null)
                UnityEngine.Object.DestroyImmediate(standalone);
        }

        private static Canvas FindOrReplaceOverlayCanvas(string canvasName)
        {
            Canvas preserved = null;
            Canvas[] existing = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] == null || existing[i].renderMode != RenderMode.ScreenSpaceOverlay) continue;
                if (preserved == null)
                    preserved = existing[i];
                else
                    UnityEngine.Object.DestroyImmediate(existing[i].gameObject);
            }

            GameObject go;
            Canvas c;
            if (preserved != null)
            {
                go = preserved.gameObject;
                go.name = canvasName;
                c = preserved;

                // Clear old UI children cleanly without destroying non-HUD scene controllers (like DateSceneController)
                for (int i = go.transform.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(go.transform.GetChild(i).gameObject);

                foreach (var oldHud in go.GetComponents<SpeedometerHud>()) UnityEngine.Object.DestroyImmediate(oldHud);
                foreach (var oldHud in go.GetComponents<RouteHud>()) UnityEngine.Object.DestroyImmediate(oldHud);
                foreach (var oldHud in go.GetComponents<DateSceneHud>()) UnityEngine.Object.DestroyImmediate(oldHud);
                foreach (var oldHud in go.GetComponents<RomanceBoardHud>()) UnityEngine.Object.DestroyImmediate(oldHud);
                foreach (var oldHud in go.GetComponents<SmartphoneHud>()) UnityEngine.Object.DestroyImmediate(oldHud);
            }
            else
            {
                go = new GameObject(canvasName);
                c = go.AddComponent<Canvas>();
            }

            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 10;

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (go.GetComponent<GraphicRaycaster>() == null)
                go.AddComponent<GraphicRaycaster>();
            return c;
        }

        private static RectTransform CreateEmptyRect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static RectTransform CreatePanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color col, Sprite sprite, bool raycast)
        {
            RectTransform rt = CreateEmptyRect(parent, name, aMin, aMax, pivot, pos, size);
            var img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = col;
            img.type = sprite != null && sprite.border.sqrMagnitude > 0.1f ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.raycastTarget = raycast;
            return rt;
        }

        private static RectTransform CreateGlassCard(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color fill, Sprite fillSprite, Sprite borderSprite)
        {
            RectTransform rt = CreatePanel(parent, name, aMin, aMax, pivot, pos, size, fill, fillSprite, raycast: false);
            if (borderSprite != null)
                CreateImg(rt, "Rim", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, HairlineRim, borderSprite, raycast: false);
            return rt;
        }

        private static UnityEngine.UI.Image CreateImg(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color col, Sprite sprite, bool raycast)
        {
            RectTransform rt = CreatePanel(parent, name, aMin, aMax, pivot, pos, size, col, sprite, raycast);
            return rt.GetComponent<UnityEngine.UI.Image>();
        }

        private static TMP_Text CreateTmp(
            Transform parent,
            string name,
            string text,
            float size,
            FontStyles style,
            TextAlignmentOptions align,
            Color col,
            Vector2 pos,
            Vector2 sizeDelta,
            Vector2 anchor,
            Vector2? pivotOverride = null)
        {
            RectTransform rt = CreateEmptyRect(parent, name, anchor, anchor, pivotOverride ?? anchor, pos, sizeDelta);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = col;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static UnityEngine.UI.Image CreateSmoothBar(Transform parent, string name, Vector2 pos, Vector2 size, Color fillCol, Sprite pillSprite)
        {
            RectTransform bg = CreatePanel(parent, name + "_Bg", Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), pos, size, new Color(1f, 1f, 1f, 0.12f), pillSprite, raycast: false);
            UnityEngine.UI.Image fill = CreateImg(bg, name, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, fillCol, pillSprite, raycast: false);
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            fill.fillAmount = 0f;
            return fill;
        }

        private static UnityEngine.UI.Button CreatePillButton(
            Transform parent,
            string name,
            string label,
            Vector2 pos,
            Vector2 size,
            Color bgColor,
            Color textColor,
            Sprite pillSprite,
            float fontSize,
            Vector2? anchorMin = null,
            Vector2? anchorMax = null)
        {
            Vector2 aMin = anchorMin ?? new Vector2(0.5f, 0f);
            Vector2 aMax = anchorMax ?? new Vector2(0.5f, 0f);
            RectTransform rt = CreatePanel(parent, name, aMin, aMax, new Vector2(0.5f, 0.5f), pos, size, bgColor, pillSprite, raycast: true);
            var btn = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = rt.GetComponent<UnityEngine.UI.Image>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            cb.pressedColor = new Color(0.88f, 0.88f, 0.90f, 1f);
            btn.colors = cb;

            CreateTmp(rt, "Label", label, fontSize, FontStyles.Bold, TextAlignmentOptions.Center, textColor,
                Vector2.zero, size - new Vector2(16f, 4f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            return btn;
        }

        private static (UnityEngine.UI.Slider, TMP_Text) CreateModernSliderRow(
            Transform parent,
            string name,
            string title,
            string initialVal,
            Vector2 pos,
            float width,
            Color fillCol,
            UiSprites s)
        {
            RectTransform row = CreateEmptyRect(parent, name,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                pos, new Vector2(width, 54f));

            CreateTmp(row, "Label", title, 14f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, TextPrimary,
                new Vector2(0f, -10f), new Vector2(width * 0.7f, 22f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            TMP_Text valTxt = CreateTmp(row, "Value", initialVal, 14f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, fillCol,
                new Vector2(0f, -10f), new Vector2(width * 0.3f, 22f), new Vector2(1f, 1f), new Vector2(1f, 1f));

            RectTransform sliderRt = CreateEmptyRect(row, "Slider",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(0f, 22f));
            var slider = sliderRt.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;

            // Track
            CreatePanel(sliderRt, "Background",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 6f), new Color(1f, 1f, 1f, 0.14f), s.Pill, raycast: false);

            // Fill Area
            RectTransform fillArea = CreateEmptyRect(sliderRt, "FillArea",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-12f, 6f));
            RectTransform fillRect = CreatePanel(fillArea, "Fill",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, fillCol, s.Pill, raycast: false);

            // Handle Area (exact 18x18 circle — sizeDelta.y = 0 because Slider sets anchorMin.y=0, anchorMax.y=1!)
            RectTransform handleArea = CreateEmptyRect(sliderRt, "HandleSlideArea",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-18f, 18f));
            RectTransform handleRect = CreatePanel(handleArea, "Handle",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(18f, 0f), TextPrimary, s.Circle, raycast: true);

            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleRect.GetComponent<UnityEngine.UI.Image>();

            return (slider, valTxt);
        }

        private static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            c.a = alpha;
            return c;
        }
    }
}
