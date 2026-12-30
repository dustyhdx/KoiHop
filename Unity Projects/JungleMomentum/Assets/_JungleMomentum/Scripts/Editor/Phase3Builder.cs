using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.Cinemachine;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using JungleMomentum.Data;
using JungleMomentum.Physics;
using JungleMomentum.Player;
using JungleMomentum.UI;

namespace JungleMomentum.Editor
{
    public static class Phase3Builder
    {
        private const string RootDir = "Assets/_JungleMomentum";
        private const string MaterialsDir = RootDir + "/Art/Materials/Hub";
        private const string WhiteSpritePath = RootDir + "/Art/UI/WhitePixel.png";
        private const string HubScenePath = RootDir + "/Scenes/JungleHub.unity";

        [MenuItem("Jungle Momentum/Phase 3/Build Walkable Jungle Hub")]
        public static void BuildMenu()
        {
            BuildPhase3();
        }

        [CliCommand("build-phase3", "Build walkable Jungle Hub scene with Solana portal, Romance Board, and Build Settings order", MainThreadRequired = true)]
        public static string BuildPhase3()
        {
            EnsureFolder(MaterialsDir);

            Sprite whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
            HubPalette pal = CreateHubMaterials();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupSunlitSanctuaryLighting();

            ArenaGeometry arena = BuildHubArenaGeometry();
            GameObject hubRoot = new GameObject("JungleHubSanctuary");
            ArenaGeometryProvider provider = hubRoot.AddComponent<ArenaGeometryProvider>();
            provider.SetArenaData(arena, new Vector3(0f, 0f, -10f), 0f);

            BuildHubArchitecture(
                hubRoot.transform,
                arena,
                pal,
                out Transform solanaPortalAnchor,
                out Transform romanceBoardAnchor,
                out TextMeshPro worldBoardSummaryText);

            JunglePlayerController player = Phase2Builder.BuildSolanaPlayerRigForScene(
                provider,
                out _,
                out _,
                out _,
                out _);

            RomanceBoardHud romanceBoardHud = BuildHubHudCanvas(player, whiteSprite);

            JungleHubController hubController = hubRoot.AddComponent<JungleHubController>();
            hubController.Configure(player, solanaPortalAnchor, romanceBoardAnchor, worldBoardSummaryText, romanceBoardHud);

            EditorSceneManager.SaveScene(scene, HubScenePath);
            Phase2Builder.EnsureBuildScenesOrder();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string msg =
                $"Phase 3 Jungle Hub built successfully:\n" +
                $"- Scene: {HubScenePath}\n" +
                $"- Solana Stand & Route Portal: Cascading Temple Chutes at {solanaPortalAnchor.position}\n" +
                $"- Romance Board Kiosk + Skewed ZZZ Overlay at {romanceBoardAnchor.position}\n" +
                $"- Build Settings updated with JungleHub (0), Route_Solana_TempleChutes (1), GreyboxArena (2)";
            Debug.Log(msg);
            return msg;
        }

        private struct HubPalette
        {
            public Material CourtyardStone;
            public Material TempleWall;
            public Material MossFloor;
            public Material GoldAccent;
            public Material SolanaPortalGlow;
            public Material KoraAccent;
            public Material VexaAccent;
            public Material LumiAccent;
            public Material BoardSlate;
            public Material Foliage;
            public Material SpeedPole;
        }

        private static HubPalette CreateHubMaterials()
        {
            return new HubPalette
            {
                CourtyardStone = UpsertUrpMat("Mat_HubStone", Hex("#4E5663"), 0.22f, Color.black),
                TempleWall = UpsertUrpMat("Mat_HubTempleWall", Hex("#363D4A"), 0.16f, Color.black),
                MossFloor = UpsertUrpMat("Mat_HubMoss", Hex("#2A5E42"), 0.14f, Color.black),
                GoldAccent = UpsertUrpMat("Mat_HubGold", Hex("#E8A419"), 0.45f, Hex("#8C5500") * 0.4f),
                SolanaPortalGlow = UpsertUrpMat("Mat_HubSolanaPortal", Hex("#FFD000"), 0.65f, Hex("#FFD000") * 1.75f),
                KoraAccent = UpsertUrpMat("Mat_HubKora", Hex("#FF3B7F"), 0.45f, Hex("#FF3B7F") * 0.8f),
                VexaAccent = UpsertUrpMat("Mat_HubVexa", Hex("#00E5FF"), 0.45f, Hex("#00E5FF") * 0.8f),
                LumiAccent = UpsertUrpMat("Mat_HubLumi", Hex("#A855F7"), 0.45f, Hex("#A855F7") * 0.8f),
                BoardSlate = UpsertUrpMat("Mat_HubBoardSlate", Hex("#141923"), 0.30f, Color.black),
                Foliage = UpsertUrpMat("Mat_HubFoliage", Hex("#1D6240"), 0.12f, Color.black),
                SpeedPole = UpsertUrpMat("Mat_HubPole", Hex("#FF2A85"), 0.55f, Hex("#FF2A85") * 1.3f)
            };
        }

        private static ArenaGeometry BuildHubArenaGeometry()
        {
            var arena = new ArenaGeometry
            {
                BoundsHalfSize = 26f,
                HasFloorPlane = true,
                WallRunnableBounds = false,
                HasBoundsRect = true,
                BoundsRect = new BoundsRect { MinX = -24.5f, MaxX = 24.5f, MinZ = -24.5f, MaxZ = 24.5f }
            };

            // Main sanctuary courtyard deck (Y = 0)
            arena.Boxes.Add(new ArenaBox { Id = "HubCourtyardFloor", MinX = -26f, MaxX = 26f, MinY = -2f, MaxY = 0f, MinZ = -26f, MaxZ = 26f, WallRunnable = false });

            // Perimeter sanctuary walls
            arena.Boxes.Add(new ArenaBox { Id = "WallNorth", MinX = -26f, MaxX = 26f, MinY = 0f, MaxY = 4.5f, MinZ = 24.5f, MaxZ = 26f, WallRunnable = true });
            arena.Boxes.Add(new ArenaBox { Id = "WallSouth", MinX = -26f, MaxX = 26f, MinY = 0f, MaxY = 4.5f, MinZ = -26f, MaxZ = -24.5f, WallRunnable = true });
            arena.Boxes.Add(new ArenaBox { Id = "WallWest", MinX = -26f, MaxX = -24.5f, MinY = 0f, MaxY = 4.5f, MinZ = -26f, MaxZ = 26f, WallRunnable = true });
            arena.Boxes.Add(new ArenaBox { Id = "WallEast", MinX = 24.5f, MaxX = 26f, MinY = 0f, MaxY = 4.5f, MinZ = -26f, MaxZ = 26f, WallRunnable = true });

            // Solana Stand dais (North center)
            arena.Boxes.Add(new ArenaBox { Id = "SolanaStandDais", MinX = -5.5f, MaxX = 5.5f, MinY = 0f, MaxY = 0.35f, MinZ = 12.5f, MaxZ = 20.5f, WallRunnable = false });

            // Warm-up parkour platform on East side
            arena.Boxes.Add(new ArenaBox { Id = "WarmupDeck", MinX = 15f, MaxX = 22f, MinY = 0f, MaxY = 2.2f, MinZ = -6f, MaxZ = 6f, WallRunnable = true });
            arena.Ramps.Add(new ArenaRamp { Id = "WarmupRampSouth", MinX = 15f, MaxX = 22f, MinZ = -12f, MaxZ = -6f, BaseY = 0f, TopY = 2.2f, RiseDir = RampRiseDir.PosZ });
            arena.Ramps.Add(new ArenaRamp { Id = "WarmupRampNorth", MinX = 15f, MaxX = 22f, MinZ = 6f, MaxZ = 12f, BaseY = 0f, TopY = 2.2f, RiseDir = RampRiseDir.NegZ });
            arena.Poles.Add(new SpeedPole { Id = "HubWarmupPole", X = 11.5f, Y = 0f, Z = 0f, Radius = 0.38f, Height = 6.2f });

            return arena;
        }

        private static void BuildHubArchitecture(
            Transform parent,
            ArenaGeometry arena,
            HubPalette pal,
            out Transform solanaPortalAnchor,
            out Transform romanceBoardAnchor,
            out TextMeshPro worldBoardSummaryText)
        {
            // Collidable boxes from ArenaGeometry
            foreach (var b in arena.Boxes)
            {
                Vector3 center = new Vector3((b.MinX + b.MaxX) * 0.5f, (b.MinY + b.MaxY) * 0.5f, (b.MinZ + b.MaxZ) * 0.5f);
                Vector3 size = new Vector3(b.MaxX - b.MinX, b.MaxY - b.MinY, b.MaxZ - b.MinZ);
                Material mat = b.Id == "HubCourtyardFloor" ? pal.CourtyardStone :
                               b.Id == "SolanaStandDais" ? pal.GoldAccent : pal.TempleWall;
                CreateProBuilderCube(parent, b.Id, center, size, mat, addCollider: true);
            }

            // Warm-up ramps
            foreach (var r in arena.Ramps)
                CreateProBuilderRamp(parent, r, pal.GoldAccent);

            // Warm-up speed pole
            foreach (var p in arena.Poles)
            {
                ProBuilderMesh pb = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 16, p.Radius, p.Height, 1, 0);
                pb.gameObject.name = p.Id;
                pb.transform.SetParent(parent, false);
                pb.transform.position = new Vector3(p.X, p.Y + p.Height * 0.5f, p.Z);
                FinalizePb(pb, pal.SpeedPole, false);
            }

            // Decorative central golden inlay & moss borders
            CreateProBuilderCube(parent, "CentralRunwayInlay", new Vector3(0f, 0.015f, 2f), new Vector3(4.2f, 0.03f, 20f), pal.GoldAccent, false);
            CreateProBuilderCube(parent, "MossStripWest", new Vector3(-21f, 0.015f, 0f), new Vector3(5.5f, 0.03f, 44f), pal.MossFloor, false);
            CreateProBuilderCube(parent, "MossStripEast", new Vector3(21f, 0.015f, -18f), new Vector3(5.5f, 0.03f, 10f), pal.MossFloor, false);

            // --- SOLANA CHARACTER STAND & ROUTE PORTAL (NORTH) ---
            GameObject portalRoot = new GameObject("SolanaRoutePortal");
            portalRoot.transform.SetParent(parent, false);
            portalRoot.transform.position = new Vector3(0f, 0.35f, 16.5f);
            solanaPortalAnchor = portalRoot.transform;

            CreateProBuilderCube(portalRoot.transform, "PortalPillarL", new Vector3(-4.2f, 3.4f, 0f), new Vector3(1.0f, 6.8f, 1.0f), pal.TempleWall, false);
            CreateProBuilderCube(portalRoot.transform, "PortalPillarR", new Vector3(4.2f, 3.4f, 0f), new Vector3(1.0f, 6.8f, 1.0f), pal.TempleWall, false);
            CreateProBuilderCube(portalRoot.transform, "PortalTopBeam", new Vector3(0f, 7.1f, 0f), new Vector3(9.8f, 1.0f, 1.3f), pal.SolanaPortalGlow, false);
            CreateProBuilderCube(portalRoot.transform, "PortalFloorGlow", new Vector3(0f, 0.04f, 0f), new Vector3(7.6f, 0.08f, 1.4f), pal.SolanaPortalGlow, false);

            CreateWorldLabel(
                portalRoot.transform,
                "PortalTitle",
                "<color=#FFD000>SOLANA · CASCADING TEMPLE CHUTES</color>\n<size=66%>SLIDE & BOUNCE ROUTE  |  WALK UP & PRESS [E]</size>",
                new Vector3(0f, 8.6f, 0f),
                Quaternion.identity,
                6.2f);

            // --- PHYSICAL ROMANCE BOARD KIOSK (WEST COURTYARD) ---
            GameObject boardRoot = new GameObject("RomanceBoardKiosk");
            boardRoot.transform.SetParent(parent, false);
            boardRoot.transform.position = new Vector3(-11.5f, 0f, 5.5f);
            boardRoot.transform.rotation = Quaternion.Euler(0f, -58f, 0f);
            romanceBoardAnchor = boardRoot.transform;

            CreateProBuilderCube(boardRoot.transform, "BoardPlinth", new Vector3(0f, 0.45f, 0f), new Vector3(5.8f, 0.9f, 1.4f), pal.TempleWall, false);
            CreateProBuilderCube(boardRoot.transform, "BoardFrame", new Vector3(0f, 2.7f, 0f), new Vector3(5.6f, 3.8f, 0.45f), pal.BoardSlate, false);
            CreateProBuilderCube(boardRoot.transform, "BoardGoldCap", new Vector3(0f, 4.7f, 0f), new Vector3(5.9f, 0.28f, 0.62f), pal.SolanaPortalGlow, false);
            CreateProBuilderCube(boardRoot.transform, "BoardGoldBase", new Vector3(0f, 0.95f, 0f), new Vector3(5.9f, 0.16f, 0.62f), pal.GoldAccent, false);

            worldBoardSummaryText = CreateWorldLabel(
                boardRoot.transform,
                "RomanceBoardWorldReadout",
                "<color=#FFD000>ROMANCE BOARD</color>\nSOLANA  |  RANK —\nPB: --:--.---   STYLE: 0\nHEARTS: ♥ ♥ ♥",
                new Vector3(0f, 2.75f, -0.28f),
                Quaternion.identity,
                3.6f);

            // --- UPCOMING PHASE 4 CAST PEDESTALS ---
            BuildLockedStand(parent, "Stand_Kora", new Vector3(-15f, 0f, 16.5f), -25f, "KORA\n<size=64%>TOP-BASED · PHASE 4</size>", pal.TempleWall, pal.KoraAccent);
            BuildLockedStand(parent, "Stand_Vexa", new Vector3(13.5f, 0f, 16.5f), 25f, "VEXA\n<size=64%>BALANCED · PHASE 4</size>", pal.TempleWall, pal.VexaAccent);
            BuildLockedStand(parent, "Stand_Lumi", new Vector3(-15f, 0f, -8.5f), -75f, "LUMI\n<size=64%>MINIMAL · PHASE 4</size>", pal.TempleWall, pal.LumiAccent);

            // --- CORNER JUNGLE COLUMNS & CANOPY ---
            Vector3[] corners =
            {
                new Vector3(-22f, 0f, 22f),
                new Vector3(22f, 0f, 22f),
                new Vector3(-22f, 0f, -22f),
                new Vector3(22f, 0f, -22f),
                new Vector3(-22f, 0f, 0f),
                new Vector3(22f, 0f, 0f)
            };
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 c = corners[i];
                CreateProBuilderCube(parent, $"SanctuaryColumn_{i}", c + Vector3.up * 7f, new Vector3(2.8f, 14f, 2.8f), pal.TempleWall, false);
                CreateProBuilderCube(parent, $"SanctuaryCanopy_{i}", c + Vector3.up * 15.2f, new Vector3(8.5f, 3.6f, 8.5f), pal.Foliage, false);
            }
        }

        private static void BuildLockedStand(Transform parent, string name, Vector3 pos, float yawDeg, string label, Material stoneMat, Material accentMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            CreateProBuilderCube(go.transform, "Base", new Vector3(0f, 0.35f, 0f), new Vector3(3.4f, 0.7f, 3.4f), stoneMat, false);
            CreateProBuilderCube(go.transform, "Trim", new Vector3(0f, 0.74f, 0f), new Vector3(3.6f, 0.12f, 3.6f), accentMat, false);
            CreateWorldLabel(go.transform, "Label", label, new Vector3(0f, 2.3f, 0f), Quaternion.identity, 3.4f);
        }

        private static TextMeshPro CreateWorldLabel(Transform parent, string name, string text, Vector3 localPos, Quaternion localRot, float fontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(10f, 4f);
            return tmp;
        }

        private static RomanceBoardHud BuildHubHudCanvas(JunglePlayerController player, Sprite whiteSprite)
        {
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            GameObject canvasGo = new GameObject("HubHUDCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            SpeedometerHud speedHud = canvasGo.AddComponent<SpeedometerHud>();
            RomanceBoardHud boardHud = canvasGo.AddComponent<RomanceBoardHud>();

            // --- TOP-LEFT CHARACTER CARD ---
            RectTransform charPanel = CreatePanel(canvasGo.transform, "CharacterCard", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(490f, 110f), Hex("#0F131A", 0.90f), whiteSprite);
            charPanel.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
            AddOutline(charPanel.gameObject, Color.black, 3f);

            UnityEngine.UI.Image charStripe = CreateImage(charPanel, "AccentStripe", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, 0f), Hex("#FFD000"), whiteSprite);
            TMP_Text charNameTxt = CreateTmp(charPanel, "CharacterName", "SOLANA  SLIDE & BOUNCE", 28f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(24f, 22f), new Vector2(455f, 38f), new Vector2(0f, 0.5f));
            TMP_Text charStatsTxt = CreateTmp(charPanel, "CharacterStats", "BOTTOM-BASED  |  TORSO 0.7  GLUTE 2.0", 15f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#CBD5E1"), new Vector2(24f, -10f), new Vector2(455f, 24f), new Vector2(0f, 0.5f));
            TMP_Text camModeTxt = CreateTmp(charPanel, "CameraMode", "CAM: 3RD PERSON [V]  |  JUNGLE HUB", 14f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#94A3B8"), new Vector2(24f, -34f), new Vector2(455f, 22f), new Vector2(0f, 0.5f));

            // --- TOP-CENTER HUB BANNER ---
            RectTransform hubHeader = CreatePanel(canvasGo.transform, "HubHeader", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(480f, 54f), Hex("#0F131A", 0.90f), whiteSprite);
            AddOutline(hubHeader.gameObject, Color.black, 3f);
            CreateImage(hubHeader, "HubStripe", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 4f), Hex("#FFD000"), whiteSprite);
            CreateTmp(hubHeader, "HubTitle", "JUNGLE HUB · SANCTUARY COURTYARD", 20f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#FFD000"), Vector2.zero, new Vector2(460f, 38f), new Vector2(0.5f, 0.5f));

            // --- BOTTOM-RIGHT SPEEDOMETER CARD ---
            RectTransform speedPanel = CreatePanel(canvasGo.transform, "SpeedometerCard", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 24f), new Vector2(416f, 196f), Hex("#0F131A", 0.92f), whiteSprite);
            speedPanel.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
            AddOutline(speedPanel.gameObject, Color.black, 3f);
            UnityEngine.UI.Image speedStripe = CreateImage(speedPanel, "SpeedAccentStripe", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(10f, 0f), Hex("#FFD000"), whiteSprite);

            RectTransform stateBadge = CreatePanel(speedPanel, "StateBadge", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(150f, 34f), Hex("#28303D"), whiteSprite);
            AddOutline(stateBadge.gameObject, Color.black, 2f);
            UnityEngine.UI.Image stateBg = stateBadge.GetComponent<UnityEngine.UI.Image>();
            TMP_Text stateTxt = CreateTmp(stateBadge, "StateText", "GROUND", 20f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.white, Vector2.zero, new Vector2(146f, 32f), new Vector2(0.5f, 0.5f));

            TMP_Text peakTxt = CreateTmp(speedPanel, "PeakSpeed", "PEAK 00.0 m/s", 17f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, Hex("#94A3B8"), new Vector2(-24f, -18f), new Vector2(190f, 26f), new Vector2(1f, 1f));
            TMP_Text speedTxt = CreateTmp(speedPanel, "SpeedValue", "00.0", 68f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineRight, Color.white, new Vector2(-92f, -52f), new Vector2(280f, 76f), new Vector2(1f, 1f));
            CreateTmp(speedPanel, "SpeedUnit", "m/s", 24f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.BottomLeft, Hex("#94A3B8"), new Vector2(-22f, -86f), new Vector2(62f, 34f), new Vector2(1f, 1f));

            CreateTmp(speedPanel, "SprintLabel", "PACE", 13f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#CBD5E1"), new Vector2(18f, 35f), new Vector2(56f, 18f), new Vector2(0f, 0f));
            UnityEngine.UI.Image sprintBar = CreateFilledBar(speedPanel, "SprintBar", new Vector2(78f, 44f), new Vector2(310f, 12f), Hex("#FFD000"), whiteSprite);
            CreateTmp(speedPanel, "SpringLabel", "MASS", 13f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#CBD5E1"), new Vector2(18f, 11f), new Vector2(56f, 18f), new Vector2(0f, 0f));
            UnityEngine.UI.Image upperBar = CreateFilledBar(speedPanel, "UpperSpringBar", new Vector2(78f, 20f), new Vector2(148f, 10f), Hex("#00E5FF"), whiteSprite);
            UnityEngine.UI.Image lowerBar = CreateFilledBar(speedPanel, "LowerSpringBar", new Vector2(240f, 20f), new Vector2(148f, 10f), Hex("#FF2A85"), whiteSprite);

            // --- BOTTOM-LEFT CONTROLS STRIP ---
            RectTransform ctrlPanel = CreatePanel(canvasGo.transform, "ControlsStrip", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 24f), new Vector2(900f, 38f), Hex("#0F131A", 0.85f), whiteSprite);
            AddOutline(ctrlPanel.gameObject, Color.black, 2f);
            CreateTmp(ctrlPanel, "ControlsText", "WASD Move  |  SPACE Jump  |  SHIFT Sprint  |  C Slide  |  Q/E Lean & Pole  |  E Interact Portal/Board  |  TAB Romance Board  |  V Cam  |  Esc Pause", 15f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#E2E8F0"), new Vector2(16f, 0f), new Vector2(868f, 32f), new Vector2(0f, 0.5f));

            // --- CROSSHAIR, POLE PROMPT, TECHNIQUE BANNER, PAUSE ---
            CreateImage(canvasGo.transform, "CrosshairDot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.85f), whiteSprite);

            TMP_Text poleTxt = CreateTmp(canvasGo.transform, "PolePrompt", "[E / SPACE] KINETIC SLINGSHOT", 24f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#FFD000"), new Vector2(0f, -64f), new Vector2(460f, 36f), new Vector2(0.5f, 0.5f));
            poleTxt.gameObject.SetActive(false);

            TMP_Text techTxt = CreateTmp(canvasGo.transform, "TechniqueBanner", "SLAM-BOUNCE!", 36f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#FFD000"), new Vector2(0f, 130f), new Vector2(640f, 54f), new Vector2(0.5f, 0.5f));
            techTxt.gameObject.SetActive(false);

            RectTransform pausePanel = CreatePanel(canvasGo.transform, "PauseOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 110f), Hex("#0F131A", 0.92f), whiteSprite);
            AddOutline(pausePanel.gameObject, Color.black, 3f);
            CreateTmp(pausePanel, "PauseTitle", "PAUSED", 34f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#FFD000"), new Vector2(0f, 18f), new Vector2(420f, 42f), new Vector2(0.5f, 0.5f));
            CreateTmp(pausePanel, "PauseHint", "Click Game View or Press ESC to Resume", 18f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, new Vector2(0f, -24f), new Vector2(420f, 30f), new Vector2(0.5f, 0.5f));
            pausePanel.gameObject.SetActive(false);

            speedHud.BindElements(
                player,
                speedTxt, peakTxt, stateTxt, stateBg,
                sprintBar, upperBar, lowerBar, speedStripe,
                charNameTxt, charStatsTxt, camModeTxt, charStripe,
                poleTxt, techTxt, pausePanel.gameObject);

            // --- HUB INTERACTION PROMPT ---
            RectTransform promptPanel = CreatePanel(canvasGo.transform, "InteractPrompt", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(680f, 56f), Hex("#0C1018", 1.0f), whiteSprite);
            promptPanel.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            AddOutline(promptPanel.gameObject, Hex("#FFD000"), 3f);
            TMP_Text promptTxt = CreateTmp(promptPanel, "PromptText", "[E] PLAY CASCADING TEMPLE CHUTES  ·  SOLANA", 22f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#FFD000"), Vector2.zero, new Vector2(650f, 44f), new Vector2(0.5f, 0.5f));
            promptPanel.gameObject.SetActive(false);

            // --- SKEWED ZZZ ROMANCE BOARD OVERLAY ---
            RectTransform boardRoot = CreatePanel(canvasGo.transform, "RomanceBoardOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180f, 700f), Hex("#0B0F17", 1.0f), whiteSprite);
            boardRoot.localRotation = Quaternion.Euler(0f, 0f, -0.8f);
            AddOutline(boardRoot.gameObject, Hex("#FFD000"), 4f);
            CreateImage(boardRoot, "BoardTopStripe", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 8f), Hex("#FFD000"), whiteSprite);

            CreateTmp(boardRoot, "BoardHeader", "JUNGLE ROMANCE BOARD", 34f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Hex("#FFD000"), new Vector2(38f, -44f), new Vector2(620f, 48f), new Vector2(0f, 1f));
            TMP_Text totalHeartsTxt = CreateTmp(boardRoot, "TotalHearts", "TOTAL HEARTS:  0 / 12 ♥", 24f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineRight, Color.white, new Vector2(-38f, -44f), new Vector2(400f, 44f), new Vector2(1f, 1f));

            // Featured Solana Card
            RectTransform solanaCard = CreatePanel(boardRoot, "SolanaCard", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(1100f, 276f), Hex("#141B29", 1.0f), whiteSprite);
            AddOutline(solanaCard.gameObject, Hex("#FFD000"), 3f);
            CreateImage(solanaCard, "SolanaStripe", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(14f, 0f), Hex("#FFD000"), whiteSprite);

            CreateTmp(solanaCard, "SolanaTitle", "SOLANA  <size=64%><color=#CBD5E1>ADULT KUUDERE NUN  ·  BOTTOM-BASED SLIDE & BOUNCE</color></size>", 32f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(34f, -34f), new Vector2(880f, 42f), new Vector2(0f, 1f));

            RectTransform solanaRankBox = CreatePanel(solanaCard, "SolanaRankBadge", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -24f), new Vector2(104f, 104f), Hex("#FFD000"), whiteSprite);
            AddOutline(solanaRankBox.gameObject, Color.black, 3f);
            UnityEngine.UI.Image solanaRankBg = solanaRankBox.GetComponent<UnityEngine.UI.Image>();
            TMP_Text solanaRankTxt = CreateTmp(solanaRankBox, "SolanaRankText", "—", 64f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.black, Vector2.zero, new Vector2(96f, 96f), new Vector2(0.5f, 0.5f));

            TMP_Text solanaHeartsTxt = CreateTmp(solanaCard, "SolanaHearts", "♥  ♥  ♥", 44f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#FF3B7F"), new Vector2(34f, -82f), new Vector2(280f, 52f), new Vector2(0f, 1f));
            TMP_Text solanaEndingTxt = CreateTmp(solanaCard, "SolanaEnding", "BEST ENDING:  NO DATE ENDING RECORDED YET", 20f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Hex("#FFD000"), new Vector2(320f, -84f), new Vector2(620f, 36f), new Vector2(0f, 1f));
            TMP_Text solanaStatsTxt = CreateTmp(solanaCard, "SolanaStats", "ROUTE: CASCADING TEMPLE CHUTES\nBEST TIME (PB): --:--.---\nBEST STYLE: 0 / 1200", 20f, FontStyles.Bold, TextAlignmentOptions.TopLeft, Hex("#CBD5E1"), new Vector2(34f, -142f), new Vector2(630f, 114f), new Vector2(0f, 1f));
            solanaStatsTxt.textWrappingMode = TextWrappingModes.Normal;

            UnityEngine.UI.Button playSolanaBtn = CreateActionButton(solanaCard, "PlaySolanaRouteButton", "PLAY CASCADING TEMPLE CHUTES", new Vector2(326f, 52f), new Vector2(400f, 58f), Hex("#FFD000"), Color.black, whiteSprite);

            // Upcoming Phase 4 Cast Preview Row
            BuildLockedBoardCard(boardRoot, "KoraPreview", new Vector2(-372f, 136f), "KORA", "TOP-BASED · INERTIA WHIP", "COMING IN PHASE 4", Hex("#FF3B7F"), whiteSprite);
            BuildLockedBoardCard(boardRoot, "VexaPreview", new Vector2(0f, 136f), "VEXA", "BALANCED · WALL-KICK & POLE", "COMING IN PHASE 4", Hex("#00E5FF"), whiteSprite);
            BuildLockedBoardCard(boardRoot, "LumiPreview", new Vector2(372f, 136f), "LUMI", "MINIMAL · PURE SPEEDRUNNER", "COMING IN PHASE 4", Hex("#A855F7"), whiteSprite);

            UnityEngine.UI.Button closeBtn = CreateActionButton(boardRoot, "CloseBoardButton", "CLOSE ROMANCE BOARD  [ESC]", new Vector2(0f, 44f), new Vector2(360f, 52f), Hex("#1E293B"), Color.white, whiteSprite);
            boardRoot.gameObject.SetActive(false);

            boardHud.BindElements(
                promptPanel.gameObject, promptTxt,
                boardRoot.gameObject, totalHeartsTxt,
                solanaRankTxt, solanaRankBg, solanaHeartsTxt, solanaStatsTxt, solanaEndingTxt,
                playSolanaBtn, closeBtn);

            return boardHud;
        }

        private static void BuildLockedBoardCard(Transform parent, string name, Vector2 posFromBottomCenter, string title, string sub, string status, Color accent, Sprite whiteSprite)
        {
            RectTransform card = CreatePanel(parent, name, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), posFromBottomCenter, new Vector2(346f, 146f), Hex("#111722", 0.92f), whiteSprite);
            AddOutline(card.gameObject, Color.black, 3f);
            CreateImage(card, "Stripe", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 6f), accent, whiteSprite);
            CreateTmp(card, "Title", title, 28f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(20f, -34f), new Vector2(300f, 34f), new Vector2(0f, 1f));
            CreateTmp(card, "Sub", sub, 15f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#94A3B8"), new Vector2(20f, -68f), new Vector2(306f, 24f), new Vector2(0f, 1f));
            CreateTmp(card, "Status", status, 16f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, accent, new Vector2(20f, -104f), new Vector2(306f, 26f), new Vector2(0f, 1f));
        }

        private static void SetupSunlitSanctuaryLighting()
        {
            var sunGo = new GameObject("SunLight");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.93f, 0.78f);
            sun.intensity = 1.9f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(44f, -34f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.38f, 0.65f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.30f, 0.46f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.22f, 0.16f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.36f, 0.58f, 0.66f);
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 260f;
        }

        private static Material UpsertUrpMat(string name, Color baseColor, float smoothness, Color emission)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CreateProBuilderCube(Transform parent, string name, Vector3 center, Vector3 size, Material mat, bool addCollider)
        {
            ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.localPosition = center;
            FinalizePb(pb, mat, addCollider);
        }

        private static void CreateProBuilderRamp(Transform parent, ArenaRamp r, Material mat)
        {
            float sizeX = r.MaxX - r.MinX;
            float sizeZ = r.MaxZ - r.MinZ;
            float rise = Mathf.Max(0.05f, r.TopY - r.BaseY);

            bool alongX = r.RiseDir == RampRiseDir.PosX || r.RiseDir == RampRiseDir.NegX;
            float width = alongX ? sizeZ : sizeX;
            float run = alongX ? sizeX : sizeZ;
            float hw = width * 0.5f;
            float hr = run * 0.5f;

            var verts = new[]
            {
                new Vector3(-hw, 0f, -hr),
                new Vector3(hw, 0f, -hr),
                new Vector3(hw, 0f, hr),
                new Vector3(-hw, 0f, hr),
                new Vector3(hw, rise, hr),
                new Vector3(-hw, rise, hr)
            };

            var faces = new[]
            {
                new Face(new[] { 0, 5, 4, 0, 4, 1 }),
                new Face(new[] { 3, 2, 4, 3, 4, 5 }),
                new Face(new[] { 0, 3, 5 }),
                new Face(new[] { 1, 4, 2 }),
                new Face(new[] { 0, 1, 2, 0, 2, 3 })
            };

            ProBuilderMesh pb = ProBuilderMesh.Create(verts, faces);
            pb.gameObject.name = r.Id;
            pb.transform.SetParent(parent, false);
            pb.transform.position = new Vector3((r.MinX + r.MaxX) * 0.5f, r.BaseY, (r.MinZ + r.MaxZ) * 0.5f);

            float rotY = r.RiseDir switch
            {
                RampRiseDir.PosZ => 0f,
                RampRiseDir.PosX => 90f,
                RampRiseDir.NegZ => 180f,
                RampRiseDir.NegX => 270f,
                _ => 0f
            };
            pb.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            FinalizePb(pb, mat, true);
        }

        private static void FinalizePb(ProBuilderMesh pb, Material mat, bool addCollider)
        {
            pb.ToMesh();
            pb.Refresh();
            var mr = pb.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            if (addCollider)
            {
                var col = pb.gameObject.GetComponent<MeshCollider>();
                if (col == null) col = pb.gameObject.AddComponent<MeshCollider>();
                var mf = pb.GetComponent<MeshFilter>();
                if (mf != null) col.sharedMesh = mf.sharedMesh;
            }
        }

        private static void EnsureFolder(string dir)
        {
            if (AssetDatabase.IsValidFolder(dir)) return;
            string parent = Path.GetDirectoryName(dir)?.Replace('\\', '/');
            string leaf = Path.GetFileName(dir);
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }

        private static RectTransform CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size, Color color, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private static UnityEngine.UI.Image CreateImage(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size, Color color, Sprite sprite)
        {
            return CreatePanel(parent, name, anchorMin, anchorMax, pivot, anchoredPos, size, color, sprite).GetComponent<UnityEngine.UI.Image>();
        }

        private static UnityEngine.UI.Image CreateFilledBar(Transform parent, string name, Vector2 posFromBottomLeft, Vector2 size, Color fillColor, Sprite sprite)
        {
            RectTransform bg = CreatePanel(parent, name + "_BG", Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), posFromBottomLeft, size, Hex("#1E2530"), sprite);
            RectTransform fillRt = CreatePanel(bg, name + "_Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, fillColor, sprite);
            UnityEngine.UI.Image fillImg = fillRt.GetComponent<UnityEngine.UI.Image>();
            fillImg.type = UnityEngine.UI.Image.Type.Filled;
            fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fillImg.fillOrigin = 0;
            fillImg.fillAmount = 1f;
            return fillImg;
        }

        private static TMP_Text CreateTmp(Transform parent, string name, string text, float fontSize, FontStyles style, TextAlignmentOptions align, Color color, Vector2 anchoredPos, Vector2 size, Vector2 anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        private static UnityEngine.UI.Button CreateActionButton(Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size, Color bgColor, Color textColor, Sprite whiteSprite)
        {
            RectTransform rt = CreatePanel(parent, name, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), anchoredPos, size, bgColor, whiteSprite);
            AddOutline(rt.gameObject, Color.black, 3f);
            UnityEngine.UI.Image img = rt.GetComponent<UnityEngine.UI.Image>();
            img.raycastTarget = true;
            UnityEngine.UI.Button btn = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            CreateTmp(rt, "Label", label, 18f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, textColor, Vector2.zero, size - new Vector2(20f, 8f), new Vector2(0.5f, 0.5f));
            return btn;
        }

        private static void AddOutline(GameObject go, Color color, float thickness)
        {
            var outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(thickness, -thickness);
        }

        private static Color Hex(string hex, float alpha = 1f)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
            {
                c.a = alpha;
                return c;
            }
            return new Color(1f, 1f, 1f, alpha);
        }
    }
}
