using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UniVRM10;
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
    /// <summary>
    /// Phase 4 Scene & Cast Builder:
    /// - Builds Kora (Emerald Canopy Run), Vexa (Sunken Monolith Abyss), and Lumi (Spire Vine Ascent)
    ///   route scenes with their VRM 1.0 rigs, custom MToon10 accessories, [1-4] cast switching,
    ///   and bespoke 1-second slow-mo DATE CLEAR! + Visual Novel Date Scene overlays.
    /// - Upgrades JungleHub.unity IN-PLACE (keeping Solana's stand, portal, and finalized veil/headband
    ///   alignment completely intact!) with Kora, Vexa, and Lumi stands/portals, posed VRM 1.0 NPCs,
    ///   4-character Romance Board, and [1-4] cast switching.
    /// - Hard Lock: NEVER touches or regenerates Solana.vrm, SolanaHeadbandMesh.asset, SolanaVeilMesh.asset,
    ///   or Route_Solana_TempleChutes.unity.
    /// </summary>
    public static class Phase4Builder
    {
        private const string RootDir = "Assets/_JungleMomentum";
        private const string ProfilesDir = RootDir + "/Data/Profiles";
        private const string TempleMatsDir = RootDir + "/Art/Materials/Temple";
        private const string Phase4MatsDir = RootDir + "/Art/Materials/Phase4";
        private const string HubMatsDir = RootDir + "/Art/Materials/Hub";
        private const string WhiteSpritePath = RootDir + "/Art/UI/WhitePixel.png";

        private const string SolanaVrmPath = RootDir + "/Art/Characters/Solana/Solana.vrm";
        private const string SolanaHeadbandPath = RootDir + "/Art/Characters/Solana/SolanaHeadbandMesh.asset";
        private const string SolanaVeilPath = RootDir + "/Art/Characters/Solana/SolanaVeilMesh.asset";
        private const string KoraVrmPath = RootDir + "/Art/Characters/Kora/Kora.vrm";
        private const string VexaVrmPath = RootDir + "/Art/Characters/Vexa/Vexa.vrm";
        private const string LumiVrmPath = RootDir + "/Art/Characters/Lumi/Lumi.vrm";

        private const string HubScenePath = RootDir + "/Scenes/JungleHub.unity";
        private const string SolanaRoutePath = RootDir + "/Scenes/Route_Solana_TempleChutes.unity";
        private const string KoraRoutePath = RootDir + "/Scenes/Route_Kora_EmeraldCanopy.unity";
        private const string VexaRoutePath = RootDir + "/Scenes/Route_Vexa_SunkenMonolith.unity";
        private const string LumiRoutePath = RootDir + "/Scenes/Route_Lumi_SpireAscent.unity";
        private const string GreyboxScenePath = RootDir + "/Scenes/GreyboxArena.unity";

        [MenuItem("Jungle Momentum/Phase 4/Build Cast, 3 Routes, Date Scenes & Upgrade Hub")]
        public static void BuildMenu()
        {
            BuildPhase4();
        }

        [CliCommand("build-phase4", "Build Kora/Vexa/Lumi signature route scenes + Date Scenes and upgrade JungleHub in-place with all 4 cast, portals, Romance Board, and [1-4] cast switching", MainThreadRequired = true)]
        public static string BuildPhase4()
        {
            EnsureFolder(Phase4MatsDir);
            EnsureFirstPersonHiddenLayer();

            CharacterPhysicsProfile[] allProfiles = LoadAllProfiles();
            Sprite whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
            AccessoryPalette accPal = CreateAccessoryMaterials();

            // 1. Build Kora — Emerald Canopy Run
            BuildKoraRouteScene(allProfiles, accPal, whiteSprite);

            // 2. Build Vexa — Sunken Monolith Abyss
            BuildVexaRouteScene(allProfiles, accPal, whiteSprite);

            // 3. Build Lumi — Spire Vine Ascent
            BuildLumiRouteScene(allProfiles, accPal, whiteSprite);

            // 4. Upgrade JungleHub.unity IN-PLACE (preserves Solana stand, portal & player rig!)
            UpgradeJungleHubInPlace(allProfiles, accPal, whiteSprite);

            // 5. Register all 6 scenes in Editor Build Settings
            EnsureBuildScenesOrder();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string msg =
                "Phase 4 built successfully:\n" +
                $"- Kora Route: {KoraRoutePath} (Emerald Canopy Run + Date Scene)\n" +
                $"- Vexa Route: {VexaRoutePath} (Sunken Monolith Abyss + Date Scene)\n" +
                $"- Lumi Route: {LumiRoutePath} (Spire Vine Ascent + Date Scene)\n" +
                $"- Hub Upgraded In-Place: {HubScenePath} (Solana stand & alignment untouched; Kora/Vexa/Lumi stands, portals, NPCs, 4-cast Romance Board & [1-4] switching wired)\n" +
                "- Hard Lock Preserved: Solana.vrm, SolanaHeadbandMesh.asset, SolanaVeilMesh.asset, and Route_Solana_TempleChutes.unity untouched.";
            Debug.Log(msg);
            return msg;
        }

        // =========================================================================
        // ROUTE SCENE BUILDERS
        // =========================================================================

        private struct RoutePalette
        {
            public Material StoneDeck;
            public Material ChuteSurface;
            public Material WallRunSurface;
            public Material LintelSurface;
            public Material PillarSurface;
            public Material SpeedPole;
            public Material LaunchPad;
            public Material GateArch;
            public Material FinishGate;
            public Material Foliage;
            public Material Shockwave;
        }

        private struct AccessoryPalette
        {
            public Material KoraHornPale;
            public Material KoraCream;
            public Material KoraEspresso;
            public Material KoraGold;
            public Material KoraPinkInnerEar;
            public Material VexaBandDark;
            public Material VexaGold;
            public Material LumiLime;
            public Material SolanaVeilBlack;
            public Material SolanaVeilWhite;
            public Material SolanaCrossGold;
        }

        private static void BuildKoraRouteScene(CharacterPhysicsProfile[] allProfiles, AccessoryPalette accPal, Sprite whiteSprite)
        {
            RoutePalette pal = new RoutePalette
            {
                StoneDeck = UpsertUrpMat(Phase4MatsDir, "Mat_CanopyBarkDeck", Hex("#3D4B43"), 0.22f, Color.black),
                ChuteSurface = UpsertUrpMat(Phase4MatsDir, "Mat_CanopyCyanSlide", Hex("#00B4D8"), 0.45f, Hex("#007799") * 0.55f),
                WallRunSurface = UpsertUrpMat(Phase4MatsDir, "Mat_CanopyWall", Hex("#00E5FF"), 0.40f, Hex("#0099BB") * 0.85f),
                LintelSurface = UpsertUrpMat(Phase4MatsDir, "Mat_CanopyLintel", Hex("#8B5A2B"), 0.20f, Color.black),
                PillarSurface = UpsertUrpMat(Phase4MatsDir, "Mat_CanopyTrunk", Hex("#4E3524"), 0.14f, Color.black),
                SpeedPole = UpsertUrpMat(Phase4MatsDir, "Mat_CanopyPole", Hex("#00E5FF"), 0.65f, Hex("#00E5FF") * 1.45f),
                LaunchPad = UpsertUrpMat(Phase4MatsDir, "Mat_CanopyPad", Hex("#FFD000"), 0.55f, Hex("#FFD000") * 1.35f),
                GateArch = UpsertUrpMat(Phase4MatsDir, "Mat_CanopyGate", Hex("#00E5FF"), 0.55f, Hex("#00E5FF") * 1.30f),
                FinishGate = UpsertUrpMat(Phase4MatsDir, "Mat_CanopyFinish", Hex("#00E5FF"), 0.70f, Hex("#00E5FF") * 1.85f),
                Foliage = UpsertUrpMat(Phase4MatsDir, "Mat_CanopyLeaves", Hex("#1B7A4B"), 0.15f, Color.black),
                Shockwave = UpsertUrpMat(Phase4MatsDir, "Mat_KoraShockwave", Hex("#00E5FF"), 0.2f, Hex("#00E5FF") * 2.2f)
            };

            KoraCanopyRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out List<RouteBoxSpec> boxSpecs, out List<RouteRampSpec> rampSpecs);

            BuildGenericRouteScene(
                KoraRoutePath,
                "EmeraldCanopyRun",
                "kora",
                KoraCanopyRouteData.SpawnPos,
                KoraCanopyRouteData.SpawnYawDeg,
                new Vector3(0f, 34f, 0f),
                new Vector3(0f, 16f, 262f),
                arena,
                route,
                boxSpecs,
                rampSpecs,
                pal,
                accPal,
                allProfiles,
                whiteSprite,
                new Color(1.00f, 0.96f, 0.84f),
                new Color(0.32f, 0.68f, 0.86f),
                new Color(0.24f, 0.52f, 0.42f),
                new Color(0.34f, 0.62f, 0.72f),
                Hex("#00E5FF"));
        }

        private static void BuildVexaRouteScene(CharacterPhysicsProfile[] allProfiles, AccessoryPalette accPal, Sprite whiteSprite)
        {
            RoutePalette pal = new RoutePalette
            {
                StoneDeck = UpsertUrpMat(Phase4MatsDir, "Mat_AbyssObsidian", Hex("#2C2A35"), 0.28f, Color.black),
                ChuteSurface = UpsertUrpMat(Phase4MatsDir, "Mat_AbyssBronzeChute", Hex("#B87333"), 0.48f, Hex("#6E3D10") * 0.45f),
                WallRunSurface = UpsertUrpMat(Phase4MatsDir, "Mat_AbyssMagentaWall", Hex("#FF2A85"), 0.42f, Hex("#B8145A") * 0.95f),
                LintelSurface = UpsertUrpMat(Phase4MatsDir, "Mat_AbyssLintel", Hex("#5E2238"), 0.25f, Color.black),
                PillarSurface = UpsertUrpMat(Phase4MatsDir, "Mat_AbyssMonolith", Hex("#1E1D26"), 0.20f, Color.black),
                SpeedPole = UpsertUrpMat(Phase4MatsDir, "Mat_AbyssPole", Hex("#FF2A85"), 0.65f, Hex("#FF2A85") * 1.55f),
                LaunchPad = UpsertUrpMat(Phase4MatsDir, "Mat_AbyssPad", Hex("#FFB703"), 0.55f, Hex("#FFB703") * 1.40f),
                GateArch = UpsertUrpMat(Phase4MatsDir, "Mat_AbyssGate", Hex("#FF2A85"), 0.55f, Hex("#FF2A85") * 1.30f),
                FinishGate = UpsertUrpMat(Phase4MatsDir, "Mat_AbyssFinish", Hex("#FF2A85"), 0.70f, Hex("#FF2A85") * 1.85f),
                Foliage = UpsertUrpMat(Phase4MatsDir, "Mat_AbyssMoss", Hex("#194D3B"), 0.14f, Color.black),
                Shockwave = UpsertUrpMat(Phase4MatsDir, "Mat_VexaShockwave", Hex("#FF2A85"), 0.2f, Hex("#FF2A85") * 2.2f)
            };

            VexaMonolithRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out List<RouteBoxSpec> boxSpecs, out List<RouteRampSpec> rampSpecs);

            BuildGenericRouteScene(
                VexaRoutePath,
                "SunkenMonolithAbyss",
                "vexa",
                VexaMonolithRouteData.SpawnPos,
                VexaMonolithRouteData.SpawnYawDeg,
                new Vector3(0f, 36f, 0f),
                new Vector3(0f, 11f, 270f),
                arena,
                route,
                boxSpecs,
                rampSpecs,
                pal,
                accPal,
                allProfiles,
                whiteSprite,
                new Color(1.00f, 0.86f, 0.78f),
                new Color(0.36f, 0.34f, 0.56f),
                new Color(0.28f, 0.22f, 0.30f),
                new Color(0.26f, 0.24f, 0.36f),
                Hex("#FF2A85"));
        }

        private static void BuildLumiRouteScene(CharacterPhysicsProfile[] allProfiles, AccessoryPalette accPal, Sprite whiteSprite)
        {
            RoutePalette pal = new RoutePalette
            {
                StoneDeck = UpsertUrpMat(Phase4MatsDir, "Mat_SpireSlate", Hex("#39464E"), 0.24f, Color.black),
                ChuteSurface = UpsertUrpMat(Phase4MatsDir, "Mat_SpireLimeRamp", Hex("#98CC00"), 0.45f, Hex("#6B9900") * 0.50f),
                WallRunSurface = UpsertUrpMat(Phase4MatsDir, "Mat_SpireVineWall", Hex("#D4FF00"), 0.42f, Hex("#8EB800") * 0.90f),
                LintelSurface = UpsertUrpMat(Phase4MatsDir, "Mat_SpireLintel", Hex("#225E42"), 0.22f, Color.black),
                PillarSurface = UpsertUrpMat(Phase4MatsDir, "Mat_SpireColumn", Hex("#2A353C"), 0.18f, Color.black),
                SpeedPole = UpsertUrpMat(Phase4MatsDir, "Mat_SpirePole", Hex("#D4FF00"), 0.65f, Hex("#D4FF00") * 1.45f),
                LaunchPad = UpsertUrpMat(Phase4MatsDir, "Mat_SpirePad", Hex("#00E5FF"), 0.55f, Hex("#00E5FF") * 1.40f),
                GateArch = UpsertUrpMat(Phase4MatsDir, "Mat_SpireGate", Hex("#D4FF00"), 0.55f, Hex("#D4FF00") * 1.30f),
                FinishGate = UpsertUrpMat(Phase4MatsDir, "Mat_SpireFinish", Hex("#D4FF00"), 0.70f, Hex("#D4FF00") * 1.85f),
                Foliage = UpsertUrpMat(Phase4MatsDir, "Mat_SpireCanopy", Hex("#1E7A48"), 0.15f, Color.black),
                Shockwave = UpsertUrpMat(Phase4MatsDir, "Mat_LumiShockwave", Hex("#D4FF00"), 0.2f, Hex("#D4FF00") * 2.2f)
            };

            LumiSpireRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out List<RouteBoxSpec> boxSpecs, out List<RouteRampSpec> rampSpecs);

            BuildGenericRouteScene(
                LumiRoutePath,
                "SpireVineAscent",
                "lumi",
                LumiSpireRouteData.SpawnPos,
                LumiSpireRouteData.SpawnYawDeg,
                new Vector3(0f, 4f, 0f),
                new Vector3(0f, 42f, 246f),
                arena,
                route,
                boxSpecs,
                rampSpecs,
                pal,
                accPal,
                allProfiles,
                whiteSprite,
                new Color(1.00f, 0.96f, 0.84f),
                new Color(0.36f, 0.68f, 0.88f),
                new Color(0.24f, 0.48f, 0.36f),
                new Color(0.34f, 0.60f, 0.64f),
                Hex("#D4FF00"));
        }

        private static void BuildGenericRouteScene(
            string scenePath,
            string rootName,
            string defaultCharacterId,
            Vector3 spawnPos,
            float spawnYawDeg,
            Vector3 startArchBase,
            Vector3 finishArchBase,
            ArenaGeometry arena,
            RouteDefinition route,
            List<RouteBoxSpec> boxSpecs,
            List<RouteRampSpec> rampSpecs,
            RoutePalette pal,
            AccessoryPalette accPal,
            CharacterPhysicsProfile[] allProfiles,
            Sprite whiteSprite,
            Color sunColor,
            Color skyColor,
            Color equatorColor,
            Color fogColor,
            Color accentColor)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Reload asset references after NewScene so ScriptableObjects/Sprites are never unloaded
            allProfiles = LoadAllProfiles();
            whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
            accPal = CreateAccessoryMaterials();

            // Lighting
            var sunGo = new GameObject("SunLight");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = sunColor;
            sun.intensity = 1.9f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(42f, -38f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = skyColor;
            RenderSettings.ambientEquatorColor = equatorColor;
            RenderSettings.ambientGroundColor = new Color(0.11f, 0.18f, 0.16f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = 120f;
            RenderSettings.fogEndDistance = 390f;

            // Route root + ArenaGeometryProvider
            GameObject routeRoot = new GameObject(rootName);
            ArenaGeometryProvider provider = routeRoot.AddComponent<ArenaGeometryProvider>();
            provider.SetArenaData(arena, spawnPos, spawnYawDeg);

            BuildRouteProBuilderGeometry(routeRoot.transform, arena, route, boxSpecs, rampSpecs, startArchBase, finishArchBase, pal);
            BuildRouteVistaBackdrop(routeRoot.transform, startArchBase.y, finishArchBase.y, pal);

            // Player + All 4 Switchable VRM 1.0 Rigs + Cameras
            CharacterPhysicsProfile defaultProfile = FindProfile(allProfiles, defaultCharacterId);
            JunglePlayerController player = BuildMultiCastPlayerAndCameras(
                provider,
                defaultProfile,
                allProfiles,
                pal.Shockwave,
                accPal,
                out VrmCharacterRig activeRig,
                out CinemachineBrain brain,
                out CinemachineCamera dateCam,
                out Transform dateAnchor);

            RouteRunManager runManager = routeRoot.AddComponent<RouteRunManager>();
            runManager.Configure(player, provider, route);

            BuildRouteAndDateHudCanvas(
                player,
                activeRig,
                runManager,
                brain,
                dateCam,
                dateAnchor,
                whiteSprite,
                defaultProfile,
                route,
                accentColor);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        // =========================================================================
        // UPGRADE JUNGLE HUB IN-PLACE (PRESERVES SOLANA STAND & VEIL ALIGNMENT!)
        // =========================================================================

        private static void UpgradeJungleHubInPlace(
            CharacterPhysicsProfile[] allProfiles,
            AccessoryPalette accPal,
            Sprite whiteSprite)
        {
            Scene hubScene = EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            allProfiles = LoadAllProfiles();
            whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
            accPal = CreateAccessoryMaterials();

            GameObject hubRoot = GameObject.Find("JungleHubSanctuary");
            if (hubRoot == null)
                throw new InvalidOperationException("JungleHubSanctuary not found in JungleHub.unity.");

            JunglePlayerController player = UnityEngine.Object.FindAnyObjectByType<JunglePlayerController>();
            if (player == null)
                throw new InvalidOperationException("JunglePlayerController not found in JungleHub.unity.");

            // Keep Solana's stand, dais, portal, and SolanaVrmRig 100% untouched!
            Transform solanaPortalAnchor = hubRoot.transform.Find("SolanaRoutePortal");
            Transform romanceBoardAnchor = hubRoot.transform.Find("RomanceBoardKiosk");
            TextMeshPro worldBoardSummaryText = romanceBoardAnchor != null
                ? romanceBoardAnchor.Find("RomanceBoardWorldReadout")?.GetComponent<TextMeshPro>()
                : null;

            Material stoneWallMat = AssetDatabase.LoadAssetAtPath<Material>(HubMatsDir + "/Mat_HubTempleWall.mat");
            Material koraGlowMat = UpsertUrpMat(HubMatsDir, "Mat_HubKoraPortal", Hex("#00E5FF"), 0.65f, Hex("#00E5FF") * 1.65f);
            Material vexaGlowMat = UpsertUrpMat(HubMatsDir, "Mat_HubVexaPortal", Hex("#FF2A85"), 0.65f, Hex("#FF2A85") * 1.65f);
            Material lumiGlowMat = UpsertUrpMat(HubMatsDir, "Mat_HubLumiPortal", Hex("#D4FF00"), 0.65f, Hex("#D4FF00") * 1.55f);
            Material shockMat = AssetDatabase.LoadAssetAtPath<Material>(TempleMatsDir + "/Mat_SolanaShockwave.mat");

            // Remove old Phase 3 placeholder stands & any previous Phase 4 portal rebuilds (NEVER touch Solana!)
            DestroyIfExists(hubRoot.transform, "Stand_Kora");
            DestroyIfExists(hubRoot.transform, "Stand_Vexa");
            DestroyIfExists(hubRoot.transform, "Stand_Lumi");
            DestroyIfExists(hubRoot.transform, "KoraRoutePortal");
            DestroyIfExists(hubRoot.transform, "VexaRoutePortal");
            DestroyIfExists(hubRoot.transform, "LumiRoutePortal");

            // Build active glowing Route Portals + posed VRM 1.0 character NPCs for Kora, Vexa, and Lumi!
            Transform koraPortalAnchor = BuildHubCharacterPortalAndNpc(
                hubRoot.transform,
                "KoraRoutePortal",
                new Vector3(-14.5f, 0f, 15.5f),
                -26f,
                "<color=#00E5FF>KORA · EMERALD CANOPY RUN</color>\n<size=66%>TOP-BASED DRIFT SPRINTER  |  PRESS [E]</size>",
                KoraVrmPath,
                "kora",
                stoneWallMat,
                koraGlowMat,
                accPal,
                VrmExpressionMood.Happy,
                0.35f,
                0.4f);

            Transform vexaPortalAnchor = BuildHubCharacterPortalAndNpc(
                hubRoot.transform,
                "VexaRoutePortal",
                new Vector3(14.5f, 0f, 15.5f),
                26f,
                "<color=#FF2A85>VEXA · SUNKEN MONOLITH ABYSS</color>\n<size=66%>BALANCED JUGGERNAUT  |  PRESS [E]</size>",
                VexaVrmPath,
                "vexa",
                stoneWallMat,
                vexaGlowMat,
                accPal,
                VrmExpressionMood.Neutral,
                0.45f,
                1.7f);

            Transform lumiPortalAnchor = BuildHubCharacterPortalAndNpc(
                hubRoot.transform,
                "LumiRoutePortal",
                new Vector3(-14.5f, 0f, -8.5f),
                -74f,
                "<color=#D4FF00>LUMI · SPIRE VINE ASCENT</color>\n<size=66%>MINIMAL ACROBAT  |  PRESS [E]</size>",
                LumiVrmPath,
                "lumi",
                stoneWallMat,
                lumiGlowMat,
                accPal,
                VrmExpressionMood.Happy,
                0.55f,
                3.1f);

            // Wire [1-4] cast switching on JunglePlayer while keeping existing SolanaVrmRig 100% untouched!
            VrmCharacterRig existingSolanaRig = player.transform.Find("SolanaVrmRig")?.GetComponent<VrmCharacterRig>();
            DestroyIfExists(player.transform, "KoraVrmRig");
            DestroyIfExists(player.transform, "VexaVrmRig");
            DestroyIfExists(player.transform, "LumiVrmRig");

            VrmCharacterRig koraRig = BuildSingleCharacterRig(player.transform, "KoraVrmRig", KoraVrmPath, "kora", shockMat, accPal);
            VrmCharacterRig vexaRig = BuildSingleCharacterRig(player.transform, "VexaVrmRig", VexaVrmPath, "vexa", shockMat, accPal);
            VrmCharacterRig lumiRig = BuildSingleCharacterRig(player.transform, "LumiVrmRig", LumiVrmPath, "lumi", shockMat, accPal);

            koraRig.gameObject.SetActive(false);
            vexaRig.gameObject.SetActive(false);
            lumiRig.gameObject.SetActive(false);

            CharacterCastRigManager castMgr = player.GetComponent<CharacterCastRigManager>();
            if (castMgr == null) castMgr = player.gameObject.AddComponent<CharacterCastRigManager>();
            castMgr.Configure(new[]
            {
                new CastRigEntry { characterId = "solana", profile = FindProfile(allProfiles, "solana"), rig = existingSolanaRig },
                new CastRigEntry { characterId = "kora",   profile = FindProfile(allProfiles, "kora"),   rig = koraRig },
                new CastRigEntry { characterId = "vexa",   profile = FindProfile(allProfiles, "vexa"),   rig = vexaRig },
                new CastRigEntry { characterId = "lumi",   profile = FindProfile(allProfiles, "lumi"),   rig = lumiRig }
            });

            // Bind castMgr serialized field on JunglePlayerController via SerializedObject
            var playerSo = new SerializedObject(player);
            var castProp = playerSo.FindProperty("castRigManager");
            if (castProp != null) castProp.objectReferenceValue = castMgr;
            var profilesProp = playerSo.FindProperty("availableProfiles");
            if (profilesProp != null)
            {
                profilesProp.arraySize = allProfiles.Length;
                for (int i = 0; i < allProfiles.Length; i++)
                    profilesProp.GetArrayElementAtIndex(i).objectReferenceValue = allProfiles[i];
            }
            playerSo.ApplyModifiedPropertiesWithoutUndo();

            // Upgrade RomanceBoardOverlay in HubHUDCanvas to full 4-cast live Romance Board
            GameObject canvasGo = GameObject.Find("HubHUDCanvas");
            if (canvasGo != null)
            {
                RomanceBoardHud boardHud = canvasGo.GetComponent<RomanceBoardHud>();
                Transform promptTf = canvasGo.transform.Find("InteractPrompt");
                TMP_Text promptTxt = promptTf != null ? promptTf.Find("PromptText")?.GetComponent<TMP_Text>() : null;
                DestroyIfExists(canvasGo.transform, "RomanceBoardOverlay");

                // Update controls strip hint to include [1-4] Cast Switch
                TMP_Text ctrlTxt = canvasGo.transform.Find("ControlsStrip/ControlsText")?.GetComponent<TMP_Text>();
                if (ctrlTxt != null)
                    ctrlTxt.text = "WASD Move  |  SPACE Jump  |  SHIFT Sprint  |  C Slide  |  [1-4] Switch Cast  |  E Portal/Board  |  TAB Romance Board  |  V Cam  |  Esc Pause";

                BuildFourCastRomanceBoardOverlay(
                    canvasGo.transform,
                    boardHud,
                    promptTf != null ? promptTf.gameObject : null,
                    promptTxt,
                    whiteSprite);

                JungleHubController hubCtrl = hubRoot.GetComponent<JungleHubController>();
                if (hubCtrl != null)
                {
                    hubCtrl.ConfigureAllPortals(
                        player,
                        solanaPortalAnchor,
                        koraPortalAnchor,
                        vexaPortalAnchor,
                        lumiPortalAnchor,
                        romanceBoardAnchor,
                        worldBoardSummaryText,
                        boardHud);
                    EditorUtility.SetDirty(hubCtrl);
                }
            }

            EditorSceneManager.MarkSceneDirty(hubScene);
            EditorSceneManager.SaveScene(hubScene, HubScenePath);
        }

        private static Transform BuildHubCharacterPortalAndNpc(
            Transform parent,
            string portalName,
            Vector3 position,
            float yawDeg,
            string titleText,
            string vrmAssetPath,
            string characterId,
            Material stoneMat,
            Material glowMat,
            AccessoryPalette accPal,
            VrmExpressionMood idleMood,
            float idleMoodWeight,
            float phaseOffset)
        {
            GameObject portalRoot = new GameObject(portalName);
            portalRoot.transform.SetParent(parent, false);
            portalRoot.transform.position = position;
            portalRoot.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Dais base + glowing portal arch
            CreateProBuilderCube(portalRoot.transform, "DaisBase", new Vector3(0f, 0.18f, 0f), new Vector3(6.8f, 0.36f, 5.2f), stoneMat, false);
            CreateProBuilderCube(portalRoot.transform, "PortalPillarL", new Vector3(-3.1f, 3.0f, 1.0f), new Vector3(0.85f, 5.8f, 0.85f), stoneMat, false);
            CreateProBuilderCube(portalRoot.transform, "PortalPillarR", new Vector3(3.1f, 3.0f, 1.0f), new Vector3(0.85f, 5.8f, 0.85f), stoneMat, false);
            CreateProBuilderCube(portalRoot.transform, "PortalTopBeam", new Vector3(0f, 6.1f, 1.0f), new Vector3(7.4f, 0.85f, 1.05f), glowMat, false);
            CreateProBuilderCube(portalRoot.transform, "PortalFloorGlow", new Vector3(0f, 0.38f, 0.2f), new Vector3(5.6f, 0.08f, 1.2f), glowMat, false);

            CreateWorldLabel(
                portalRoot.transform,
                "PortalTitle",
                titleText,
                new Vector3(0f, 7.5f, 1.0f),
                Quaternion.identity,
                4.8f);

            // Spawn poised VRM 1.0 display NPC facing the courtyard center
            GameObject vrmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(vrmAssetPath);
            if (vrmPrefab != null)
            {
                GameObject npcHost = new GameObject($"NPC_{characterId.ToUpperInvariant()}");
                npcHost.transform.SetParent(portalRoot.transform, false);
                npcHost.transform.localPosition = new Vector3(0f, 0.36f, -0.35f);
                npcHost.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // Face toward courtyard!

                GameObject vrmObj = (GameObject)PrefabUtility.InstantiatePrefab(vrmPrefab, npcHost.transform);
                vrmObj.name = $"{characterId}_HubNPC_VRM10";
                vrmObj.transform.localPosition = Vector3.zero;
                vrmObj.transform.localRotation = Quaternion.identity;

                Animator anim = vrmObj.GetComponent<Animator>();
                Vrm10Instance vrmInst = vrmObj.GetComponent<Vrm10Instance>();
                Transform[] tailChain = AttachCharacterAccessories(vrmObj, anim, characterId, accPal, null, out _);

                HubCharacterStandNpc npc = npcHost.AddComponent<HubCharacterStandNpc>();
                npc.Configure(vrmInst, tailChain, idleMood, idleMoodWeight, phaseOffset);
            }

            return portalRoot.transform;
        }

        private static void BuildFourCastRomanceBoardOverlay(
            Transform canvasRoot,
            RomanceBoardHud boardHud,
            GameObject promptRoot,
            TMP_Text promptTxt,
            Sprite whiteSprite)
        {
            RectTransform boardRoot = CreatePanel(canvasRoot, "RomanceBoardOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1380f, 820f), Hex("#0B0F17", 0.98f), whiteSprite);
            boardRoot.localRotation = Quaternion.Euler(0f, 0f, -0.7f);
            AddOutline(boardRoot.gameObject, Hex("#FFD000"), 4f);
            CreateImage(boardRoot, "BoardTopStripe", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 8f), Hex("#FFD000"), whiteSprite);

            CreateTmp(boardRoot, "BoardHeader", "JUNGLE ROMANCE BOARD  ·  ALL 4 ROUTES", 34f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Hex("#FFD000"), new Vector2(36f, -42f), new Vector2(780f, 48f), new Vector2(0f, 1f));
            TMP_Text totalHeartsTxt = CreateTmp(boardRoot, "TotalHearts", "TOTAL HEARTS:  0 / 12 ♥", 26f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineRight, Color.white, new Vector2(-36f, -42f), new Vector2(440f, 44f), new Vector2(1f, 1f));

            var specs = new[]
            {
                (id: "solana", routeId: "cascading-temple-chutes", name: "SOLANA", sub: "KUUDERE NUN · BOTTOM-BASED", routeName: "CASCADING TEMPLE CHUTES", par: 28000, style: 1200, hex: "#FFD000", pos: new Vector2(-334f, 134f)),
                (id: "kora",   routeId: "emerald-canopy-run",      name: "KORA",   sub: "BAKADERE HALF-COW · TOP-BASED", routeName: "EMERALD CANOPY RUN", par: 28000, style: 1200, hex: "#00E5FF", pos: new Vector2(334f, 134f)),
                (id: "vexa",   routeId: "sunken-monolith-abyss",   name: "VEXA",   sub: "TSUNDERE ADVENTURER · BALANCED", routeName: "SUNKEN MONOLITH ABYSS", par: 29000, style: 1200, hex: "#FF2A85", pos: new Vector2(-334f, -158f)),
                (id: "lumi",   routeId: "spire-vine-ascent",       name: "LUMI",   sub: "BOKUKO TOMBOY · MINIMAL", routeName: "SPIRE VINE ASCENT", par: 28000, style: 1200, hex: "#D4FF00", pos: new Vector2(334f, -158f))
            };

            var cards = new RomanceBoardCardElements[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                Color accent = Hex(sp.hex);

                RectTransform card = CreatePanel(boardRoot, $"Card_{sp.name}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), sp.pos, new Vector2(640f, 270f), Hex("#141B29", 1.0f), whiteSprite);
                AddOutline(card.gameObject, accent, 3f);
                CreateImage(card, "Stripe", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(12f, 0f), accent, whiteSprite);

                CreateTmp(card, "Title", $"{sp.name}  <size=56%><color=#CBD5E1>{sp.sub}</color></size>", 28f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(26f, -26f), new Vector2(490f, 36f), new Vector2(0f, 1f));

                RectTransform rankBox = CreatePanel(card, "RankBadge", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -16f), new Vector2(78f, 78f), accent, whiteSprite);
                AddOutline(rankBox.gameObject, Color.black, 3f);
                UnityEngine.UI.Image rankBg = rankBox.GetComponent<UnityEngine.UI.Image>();
                TMP_Text rankTxt = CreateTmp(rankBox, "RankText", "—", 48f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.black, Vector2.zero, new Vector2(72f, 72f), new Vector2(0.5f, 0.5f));

                TMP_Text heartsTxt = CreateTmp(card, "Hearts", "♥  ♥  ♥", 34f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#FF3B7F"), new Vector2(26f, -68f), new Vector2(220f, 40f), new Vector2(0f, 1f));
                TMP_Text endingTxt = CreateTmp(card, "Ending", "BEST ENDING: AWAITING FIRST DATE", 15f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, accent, new Vector2(26f, -110f), new Vector2(580f, 24f), new Vector2(0f, 1f));
                TMP_Text statsTxt = CreateTmp(card, "Stats", $"ROUTE: {sp.routeName}\nPB: --:--.---", 16f, FontStyles.Bold, TextAlignmentOptions.TopLeft, Hex("#CBD5E1"), new Vector2(26f, -138f), new Vector2(580f, 52f), new Vector2(0f, 1f));
                statsTxt.textWrappingMode = TextWrappingModes.Normal;

                UnityEngine.UI.Button playBtn = CreateActionButton(card, $"Play_{sp.name}_Btn", $"PLAY {sp.routeName}", new Vector2(0f, 38f), new Vector2(584f, 48f), accent, Color.black, whiteSprite);

                cards[i] = new RomanceBoardCardElements
                {
                    characterId = sp.id,
                    routeId = sp.routeId,
                    routeDisplayName = sp.routeName,
                    parTimeMs = sp.par,
                    styleTarget = sp.style,
                    rankBadgeText = rankTxt,
                    rankBadgeBg = rankBg,
                    heartsText = heartsTxt,
                    statsText = statsTxt,
                    endingText = endingTxt,
                    playButton = playBtn
                };
            }

            UnityEngine.UI.Button closeBtn = CreateActionButton(boardRoot, "CloseBoardButton", "CLOSE ROMANCE BOARD  [ESC]", new Vector2(0f, 42f), new Vector2(380f, 50f), Hex("#1E293B"), Color.white, whiteSprite);
            boardRoot.gameObject.SetActive(false);

            if (boardHud != null)
            {
                boardHud.BindAllCastElements(promptRoot, promptTxt, boardRoot.gameObject, totalHeartsTxt, cards, closeBtn);
                EditorUtility.SetDirty(boardHud);
            }
        }

        // =========================================================================
        // MULTI-CAST PLAYER RIG & CUSTOM MTOON10 SIGNATURE ACCESSORIES
        // =========================================================================

        private static JunglePlayerController BuildMultiCastPlayerAndCameras(
            ArenaGeometryProvider provider,
            CharacterPhysicsProfile defaultProfile,
            CharacterPhysicsProfile[] allProfiles,
            Material shockwaveMat,
            AccessoryPalette accPal,
            out VrmCharacterRig activeRig,
            out CinemachineBrain brain,
            out CinemachineCamera dateCam,
            out Transform dateAnchor)
        {
            GameObject playerGo = new GameObject("JunglePlayer");
            playerGo.transform.position = provider.SpawnPosition;
            playerGo.layer = 2;

            JunglePlayerController controller = playerGo.AddComponent<JunglePlayerController>();
            CharacterCastRigManager castMgr = playerGo.AddComponent<CharacterCastRigManager>();

            VrmCharacterRig solanaRig = BuildSingleCharacterRig(playerGo.transform, "SolanaVrmRig", SolanaVrmPath, "solana", shockwaveMat, accPal);
            VrmCharacterRig koraRig = BuildSingleCharacterRig(playerGo.transform, "KoraVrmRig", KoraVrmPath, "kora", shockwaveMat, accPal);
            VrmCharacterRig vexaRig = BuildSingleCharacterRig(playerGo.transform, "VexaVrmRig", VexaVrmPath, "vexa", shockwaveMat, accPal);
            VrmCharacterRig lumiRig = BuildSingleCharacterRig(playerGo.transform, "LumiVrmRig", LumiVrmPath, "lumi", shockwaveMat, accPal);

            string defId = defaultProfile != null ? defaultProfile.characterId : "solana";
            solanaRig.gameObject.SetActive(defId == "solana");
            koraRig.gameObject.SetActive(defId == "kora");
            vexaRig.gameObject.SetActive(defId == "vexa");
            lumiRig.gameObject.SetActive(defId == "lumi");

            activeRig = defId switch
            {
                "kora" => koraRig,
                "vexa" => vexaRig,
                "lumi" => lumiRig,
                _ => solanaRig
            };

            castMgr.Configure(new[]
            {
                new CastRigEntry { characterId = "solana", profile = FindProfile(allProfiles, "solana"), rig = solanaRig },
                new CastRigEntry { characterId = "kora",   profile = FindProfile(allProfiles, "kora"),   rig = koraRig },
                new CastRigEntry { characterId = "vexa",   profile = FindProfile(allProfiles, "vexa"),   rig = vexaRig },
                new CastRigEntry { characterId = "lumi",   profile = FindProfile(allProfiles, "lumi"),   rig = lumiRig }
            });

            // Camera Pivots
            GameObject camPivotGo = new GameObject("CameraPivot");
            camPivotGo.transform.SetParent(playerGo.transform, false);
            camPivotGo.transform.localPosition = new Vector3(0f, KinetaPhysics.StandEyeOffset, 0f);

            GameObject fpAnchorGo = new GameObject("FirstPersonAnchor");
            fpAnchorGo.transform.SetParent(playerGo.transform, false);
            fpAnchorGo.transform.localPosition = new Vector3(0f, KinetaPhysics.StandEyeOffset, 0f);

            // Main Camera + CinemachineBrain (strictly silent — zero AudioSources or AudioListeners added)
            GameObject mainCamGo = new GameObject("Main Camera");
            mainCamGo.tag = "MainCamera";
            Camera cam = mainCamGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 650f;
            cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(103f, 16f / 9f);

            brain = mainCamGo.AddComponent<CinemachineBrain>();
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.12f);

            // 3rd-Person Cinemachine Camera (DEFAULT — Priority 20)
            GameObject thirdCamGo = new GameObject("CM_ThirdPerson");
            CinemachineCamera thirdCam = thirdCamGo.AddComponent<CinemachineCamera>();
            thirdCam.Priority = 20;
            thirdCam.Target = new CameraTarget { TrackingTarget = camPivotGo.transform };
            LensSettings thirdLens = thirdCam.Lens;
            thirdLens.FieldOfView = cam.fieldOfView;
            thirdLens.NearClipPlane = 0.08f;
            thirdCam.Lens = thirdLens;

            CinemachineThirdPersonFollow tpf = thirdCamGo.AddComponent<CinemachineThirdPersonFollow>();
            tpf.Damping = Vector3.zero;
            tpf.ShoulderOffset = new Vector3(0.45f, 0.25f, 0f);
            tpf.VerticalArmLength = 0.15f;
            tpf.CameraSide = 1f;
            tpf.CameraDistance = 3.6f;
            tpf.AvoidObstacles.Enabled = false;

            CinemachineDeoccluder deoccluder = thirdCamGo.AddComponent<CinemachineDeoccluder>();
            deoccluder.CollideAgainst = ~((1 << 2) | (1 << VrmCharacterRig.FirstPersonHiddenLayer));
            deoccluder.MinimumDistanceFromTarget = 0.45f;
            deoccluder.AvoidObstacles.Enabled = true;
            deoccluder.AvoidObstacles.CameraRadius = 0.28f;
            deoccluder.AvoidObstacles.DampingWhenOccluded = 0f;
            deoccluder.AvoidObstacles.Damping = 0.35f;

            // 1st-Person Cinemachine Camera (V toggle — Priority 10)
            GameObject firstCamGo = new GameObject("CM_FirstPerson");
            CinemachineCamera firstCam = firstCamGo.AddComponent<CinemachineCamera>();
            firstCam.Priority = 10;
            firstCam.Target = new CameraTarget { TrackingTarget = fpAnchorGo.transform };
            LensSettings firstLens = firstCam.Lens;
            firstLens.FieldOfView = cam.fieldOfView;
            firstLens.NearClipPlane = 0.06f;
            firstCam.Lens = firstLens;

            CinemachineHardLockToTarget hardLock = firstCamGo.AddComponent<CinemachineHardLockToTarget>();
            hardLock.Damping = 0f;
            CinemachineRotateWithFollowTarget rotFollow = firstCamGo.AddComponent<CinemachineRotateWithFollowTarget>();
            rotFollow.Damping = 0f;

            // Front-3/4 Date Scene Cinemachine Camera
            GameObject dateAnchorGo = new GameObject("DateCameraAnchor");
            dateAnchorGo.transform.position = provider.SpawnPosition + new Vector3(0.4f, 1.48f, 1.5f);
            dateAnchor = dateAnchorGo.transform;

            GameObject dateCamGo = new GameObject("CM_DateCamera");
            dateCam = dateCamGo.AddComponent<CinemachineCamera>();
            dateCam.Priority = 5;
            dateCam.Target = new CameraTarget { TrackingTarget = dateAnchor };
            LensSettings dateLens = dateCam.Lens;
            dateLens.FieldOfView = 34f;
            dateLens.NearClipPlane = 0.08f;
            dateCam.Lens = dateLens;

            CinemachineHardLockToTarget dateLock = dateCamGo.AddComponent<CinemachineHardLockToTarget>();
            dateLock.Damping = 0f;
            CinemachineRotateWithFollowTarget dateRot = dateCamGo.AddComponent<CinemachineRotateWithFollowTarget>();
            dateRot.Damping = 0f;

            controller.ConfigureReferences(
                provider,
                defaultProfile,
                allProfiles,
                activeRig,
                cam,
                camPivotGo.transform,
                fpAnchorGo.transform,
                thirdCam,
                firstCam);

            EditorUtility.SetDirty(castMgr);
            EditorUtility.SetDirty(controller);
            var playerSo = new SerializedObject(controller);
            playerSo.Update();
            var castProp = playerSo.FindProperty("castRigManager");
            if (castProp != null) castProp.objectReferenceValue = castMgr;
            playerSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);

            return controller;
        }

        private static VrmCharacterRig BuildSingleCharacterRig(
            Transform parent,
            string rigName,
            string vrmAssetPath,
            string characterId,
            Material shockwaveMat,
            AccessoryPalette accPal)
        {
            GameObject vrmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(vrmAssetPath);
            if (vrmPrefab == null)
                throw new InvalidOperationException($"VRM 1.0 asset missing at {vrmAssetPath}");

            GameObject rigGo = new GameObject(rigName);
            rigGo.transform.SetParent(parent, false);
            rigGo.layer = 2;
            VrmCharacterRig vrmRig = rigGo.AddComponent<VrmCharacterRig>();

            GameObject yawRoot = new GameObject("YawRoot");
            yawRoot.transform.SetParent(rigGo.transform, false);
            yawRoot.layer = 2;

            GameObject squashPivot = new GameObject("SquashStretchPivot");
            squashPivot.transform.SetParent(yawRoot.transform, false);
            squashPivot.layer = 2;

            GameObject vrmObj = (GameObject)PrefabUtility.InstantiatePrefab(vrmPrefab, squashPivot.transform);
            vrmObj.name = $"{char.ToUpperInvariant(characterId[0]) + characterId.Substring(1)}_VRM10";
            vrmObj.transform.localPosition = Vector3.zero;
            vrmObj.transform.localRotation = Quaternion.identity;
            SetLayerRecursive(vrmObj, 2);

            Vrm10Instance vrmInstance = vrmObj.GetComponent<Vrm10Instance>();
            Animator anim = vrmObj.GetComponent<Animator>();

            var fpHeadRenderers = new List<Renderer>();
            foreach (Renderer r in vrmObj.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "Face" || r.name == "Hair")
                    fpHeadRenderers.Add(r);
            }

            Transform[] tailBones = AttachCharacterAccessories(vrmObj, anim, characterId, accPal, fpHeadRenderers, out Transform[] veilBones);

            GameObject shockRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shockRing.name = "SlamShockwaveRing";
            shockRing.layer = 2;
            shockRing.transform.SetParent(rigGo.transform, false);
            shockRing.transform.localScale = new Vector3(1f, 0.04f, 1f);
            UnityEngine.Object.DestroyImmediate(shockRing.GetComponent<Collider>());
            Renderer shockRend = shockRing.GetComponent<Renderer>();
            shockRend.sharedMaterial = shockwaveMat;
            shockRing.SetActive(false);

            vrmRig.BindVrm(
                yawRoot.transform,
                squashPivot.transform,
                vrmInstance,
                fpHeadRenderers.ToArray(),
                veilBones,
                shockRing.transform,
                shockRend,
                tailBones);

            return vrmRig;
        }

        /// <summary>
        /// Attaches stylized MToon10 character signature accessories:
        /// - Solana: reuses existing hard-locked SolanaHeadbandMesh & SolanaVeilMesh with finalized Hub alignment!
        /// - Kora: curved pale cow horns, floppy cream/espresso cow ears with gold hoop earring, chunky gold cowbell, articulated spotted cow tail!
        /// - Vexa: dark expedition headband with gold-trimmed centerpiece!
        /// - Lumi: minimal clean athletic silhouette (zero extra clutter).
        /// </summary>
        private static Transform[] AttachCharacterAccessories(
            GameObject vrmObj,
            Animator anim,
            string characterId,
            AccessoryPalette pal,
            List<Renderer> fpHeadRenderers,
            out Transform[] veilBones)
        {
            veilBones = Array.Empty<Transform>();
            if (anim == null || !anim.isHuman) return Array.Empty<Transform>();

            string id = string.IsNullOrEmpty(characterId) ? "solana" : characterId.ToLowerInvariant();
            if (id == "solana")
            {
                veilBones = AttachExistingSolanaVeilWithFinalizedAlignment(anim, pal, fpHeadRenderers);
                return Array.Empty<Transform>();
            }

            if (id == "kora")
            {
                return AttachKoraBovineAccessories(anim, pal, fpHeadRenderers);
            }

            if (id == "vexa")
            {
                AttachVexaExplorerHeadband(anim, pal, fpHeadRenderers);
                return Array.Empty<Transform>();
            }

            return Array.Empty<Transform>();
        }

        private static Transform[] AttachExistingSolanaVeilWithFinalizedAlignment(Animator anim, AccessoryPalette pal, List<Renderer> fpHeadRenderers)
        {
            var chainBones = new List<Transform>();
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            Mesh headbandMesh = AssetDatabase.LoadAssetAtPath<Mesh>(SolanaHeadbandPath);
            Mesh veilMesh = AssetDatabase.LoadAssetAtPath<Mesh>(SolanaVeilPath);

            if (head != null && headbandMesh != null && veilMesh != null)
            {
                var veilRoot = new GameObject("Solana_NunVeil");
                veilRoot.layer = 2;
                veilRoot.transform.SetParent(head, false);
                veilRoot.transform.localPosition = new Vector3(0f, 0f, -0.017f);
                veilRoot.transform.localRotation = Quaternion.identity;

                var bandGo = new GameObject("VeilHeadband");
                bandGo.layer = 2;
                bandGo.transform.SetParent(veilRoot.transform, false);
                bandGo.transform.localPosition = new Vector3(0f, -0.039f, 0.045f);
                bandGo.transform.localRotation = Quaternion.Euler(335.19f, 0f, 0f);
                bandGo.AddComponent<MeshFilter>().sharedMesh = headbandMesh;
                var bandMr = bandGo.AddComponent<MeshRenderer>();
                bandMr.sharedMaterial = pal.SolanaVeilWhite;
                fpHeadRenderers?.Add(bandMr);

                Vector3[] boneLocalPos =
                {
                    new Vector3(0f, 0.230f, -0.030f),
                    new Vector3(0f, -0.145f, -0.168f),
                    new Vector3(0f, -0.155f, -0.068f),
                    new Vector3(0f, -0.155f, -0.022f),
                    new Vector3(0f, -0.155f, -0.010f)
                };

                Transform p = veilRoot.transform;
                for (int i = 0; i < boneLocalPos.Length; i++)
                {
                    var b = new GameObject($"VeilBone_{i}");
                    b.layer = 2;
                    b.transform.SetParent(p, false);
                    b.transform.localPosition = boneLocalPos[i];
                    if (i == 0)
                    {
                        b.transform.localRotation = Quaternion.Euler(13.90f, 0f, 0f);
                        b.transform.localScale = new Vector3(1.03f, 1.47f, 0.52f);
                    }
                    else
                    {
                        b.transform.localRotation = Quaternion.identity;
                    }
                    chainBones.Add(b.transform);
                    p = b.transform;
                }

                var clothGo = new GameObject("SolanaVeilCloth");
                clothGo.layer = 2;
                clothGo.transform.SetParent(veilRoot.transform, false);
                clothGo.transform.localPosition = new Vector3(0f, 0.080f, 0f);
                var smr = clothGo.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = veilMesh;
                smr.bones = chainBones.ToArray();
                smr.rootBone = chainBones[0];
                smr.sharedMaterials = new[] { pal.SolanaVeilBlack, pal.SolanaVeilWhite };
                smr.updateWhenOffscreen = true;
                fpHeadRenderers?.Add(smr);
            }

            Transform upperChest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
            if (upperChest != null)
            {
                var crossRoot = new GameObject("Solana_CollarCross");
                crossRoot.layer = 2;
                crossRoot.transform.SetParent(upperChest, false);
                crossRoot.transform.localPosition = new Vector3(0f, 0.11f, 0.105f);
                MakePart(crossRoot.transform, "CrossVert", PrimitiveType.Cube, Vector3.zero, Quaternion.identity, new Vector3(0.012f, 0.056f, 0.008f), pal.SolanaCrossGold, null);
                MakePart(crossRoot.transform, "CrossHoriz", PrimitiveType.Cube, new Vector3(0f, 0.01f, 0f), Quaternion.identity, new Vector3(0.036f, 0.011f, 0.008f), pal.SolanaCrossGold, null);
            }

            return chainBones.ToArray();
        }

        private static Transform[] AttachKoraBovineAccessories(Animator anim, AccessoryPalette pal, List<Renderer> fpHeadRenderers)
        {
            var tailBones = new List<Transform>();

            // 1. Curved Pale Cow Horns + Floppy Cow Ears (with gold hoop earring on right ear)
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                var bovineHead = new GameObject("Kora_BovineHeadAccents");
                bovineHead.layer = 2;
                bovineHead.transform.SetParent(head, false);
                bovineHead.transform.localPosition = Vector3.zero;
                bovineHead.transform.localRotation = Quaternion.identity;

                for (int side = -1; side <= 1; side += 2)
                {
                    string sTag = side < 0 ? "L" : "R";

                    // Two-segment curved pale cow horn arching playfully outward and upward
                    var hornBase = new GameObject($"CowHorn_{sTag}");
                    hornBase.layer = 2;
                    hornBase.transform.SetParent(bovineHead.transform, false);
                    hornBase.transform.localPosition = new Vector3(side * 0.072f, 0.188f, 0.032f);
                    hornBase.transform.localRotation = Quaternion.Euler(14f, 0f, -side * 38f);
                    MakePart(hornBase.transform, "HornLower", PrimitiveType.Capsule, new Vector3(0f, 0.028f, 0f), Quaternion.identity, new Vector3(0.030f, 0.034f, 0.030f), pal.KoraHornPale, fpHeadRenderers);
                    MakePart(hornBase.transform, "HornTip", PrimitiveType.Capsule, new Vector3(-side * 0.012f, 0.068f, 0.008f), Quaternion.Euler(10f, 0f, side * 26f), new Vector3(0.020f, 0.030f, 0.020f), pal.KoraHornPale, fpHeadRenderers);

                    // Floppy horizontal bovine ear (warm cream/espresso with soft pink inner ear)
                    var earRoot = new GameObject($"CowEar_{sTag}");
                    earRoot.layer = 2;
                    earRoot.transform.SetParent(bovineHead.transform, false);
                    earRoot.transform.localPosition = new Vector3(side * 0.118f, 0.112f, -0.006f);
                    earRoot.transform.localRotation = Quaternion.Euler(6f, side * 14f, -side * 68f);
                    Material earMat = side < 0 ? pal.KoraCream : pal.KoraEspresso;
                    MakePart(earRoot.transform, "EarOuter", PrimitiveType.Sphere, new Vector3(0f, 0.048f, 0f), Quaternion.identity, new Vector3(0.056f, 0.125f, 0.026f), earMat, fpHeadRenderers);
                    MakePart(earRoot.transform, "EarInner", PrimitiveType.Sphere, new Vector3(0f, 0.046f, 0.009f), Quaternion.identity, new Vector3(0.036f, 0.088f, 0.014f), pal.KoraPinkInnerEar, fpHeadRenderers);

                    // Gold hoop earring on right cow ear!
                    if (side > 0)
                    {
                        MakePart(earRoot.transform, "GoldEarHoop", PrimitiveType.Cylinder, new Vector3(0.020f, 0.072f, 0.008f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.026f, 0.004f, 0.026f), pal.KoraGold, fpHeadRenderers);
                    }
                }
            }

            // 2. Chunky Gold Cowbell hanging at Kora's collar
            Transform upperChest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
            if (upperChest != null)
            {
                var bellRoot = new GameObject("Kora_GoldCowbell");
                bellRoot.layer = 2;
                bellRoot.transform.SetParent(upperChest, false);
                bellRoot.transform.localPosition = new Vector3(0f, 0.112f, 0.118f);
                bellRoot.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                MakePart(bellRoot.transform, "BellLoop", PrimitiveType.Cylinder, new Vector3(0f, 0.022f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.018f, 0.006f, 0.018f), pal.KoraGold, null);
                MakePart(bellRoot.transform, "BellBody", PrimitiveType.Cube, new Vector3(0f, -0.006f, 0f), Quaternion.identity, new Vector3(0.046f, 0.044f, 0.032f), pal.KoraGold, null);
                MakePart(bellRoot.transform, "BellLip", PrimitiveType.Cube, new Vector3(0f, -0.028f, 0f), Quaternion.identity, new Vector3(0.052f, 0.009f, 0.038f), pal.KoraGold, null);
                MakePart(bellRoot.transform, "BellClapper", PrimitiveType.Sphere, new Vector3(0f, -0.033f, 0f), Quaternion.identity, new Vector3(0.016f, 0.016f, 0.016f), pal.KoraEspresso, null);
            }

            // 3. 4-Bone Articulated Spotted Cow Tail with dark espresso fluffy tuft
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            if (hips != null)
            {
                var tailRoot = new GameObject("Kora_CowTailRoot");
                tailRoot.layer = 2;
                tailRoot.transform.SetParent(hips, false);
                tailRoot.transform.localPosition = new Vector3(0f, -0.035f, -0.115f);
                tailRoot.transform.localRotation = Quaternion.Euler(34f, 0f, 0f);

                Transform parentBone = tailRoot.transform;
                float[] segLens = { 0.14f, 0.15f, 0.15f, 0.14f };
                float[] pitchAngles = { 18f, 16f, -14f, -18f };
                for (int i = 0; i < segLens.Length; i++)
                {
                    var bone = new GameObject($"CowTailBone_{i}");
                    bone.layer = 2;
                    bone.transform.SetParent(parentBone, false);
                    bone.transform.localPosition = i == 0 ? Vector3.zero : new Vector3(0f, -segLens[i - 1], 0f);
                    bone.transform.localRotation = Quaternion.Euler(pitchAngles[i], 0f, 0f);
                    tailBones.Add(bone.transform);

                    Material segMat = (i % 2 == 0) ? pal.KoraCream : pal.KoraEspresso;
                    float radius = Mathf.Lerp(0.022f, 0.014f, i / 3f);
                    MakePart(bone.transform, $"TailSeg_{i}", PrimitiveType.Capsule, new Vector3(0f, -segLens[i] * 0.5f, 0f), Quaternion.identity, new Vector3(radius, segLens[i] * 0.55f, radius), segMat, null);

                    if (i == segLens.Length - 1)
                    {
                        // Dark espresso fluffy tufted tip!
                        MakePart(bone.transform, "TailTuftMain", PrimitiveType.Sphere, new Vector3(0f, -segLens[i] - 0.035f, 0f), Quaternion.identity, new Vector3(0.054f, 0.105f, 0.054f), pal.KoraEspresso, null);
                        MakePart(bone.transform, "TailTuftTip", PrimitiveType.Sphere, new Vector3(0f, -segLens[i] - 0.088f, 0f), Quaternion.identity, new Vector3(0.030f, 0.055f, 0.030f), pal.KoraEspresso, null);
                    }

                    parentBone = bone.transform;
                }
            }

            return tailBones.ToArray();
        }

        private static void AttachVexaExplorerHeadband(Animator anim, AccessoryPalette pal, List<Renderer> fpHeadRenderers)
        {
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head == null) return;

            var bandRoot = new GameObject("Vexa_ExplorerHeadband");
            bandRoot.layer = 2;
            bandRoot.transform.SetParent(head, false);
            bandRoot.transform.localPosition = new Vector3(0f, 0.216f, 0.022f);
            bandRoot.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);

            // Sleek curved dark-charcoal headband seated cleanly OVER Vexa's crimson crown
            const int segs = 9;
            for (int i = 0; i < segs; i++)
            {
                float t = (i / (float)(segs - 1)) * 2f - 1f; // -1..+1
                float ang = t * 58f * Mathf.Deg2Rad;
                float x = Mathf.Sin(ang) * 0.112f;
                float y = (Mathf.Cos(ang) - 1f) * 0.115f;
                float z = -(1f - Mathf.Cos(ang)) * 0.032f;
                MakePart(
                    bandRoot.transform,
                    $"BandSeg_{i}",
                    PrimitiveType.Cube,
                    new Vector3(x, y, z),
                    Quaternion.Euler(0f, 0f, -t * 56f),
                    new Vector3(0.032f, 0.012f, 0.026f),
                    pal.VexaBandDark,
                    fpHeadRenderers);
            }

            // Gold-trimmed centerpiece emblem resting neatly at the top-front crown
            MakePart(bandRoot.transform, "BandGoldCenter", PrimitiveType.Cube, new Vector3(0f, 0.008f, 0.012f), Quaternion.Euler(0f, 0f, 45f), new Vector3(0.028f, 0.028f, 0.012f), pal.VexaGold, fpHeadRenderers);
            MakePart(bandRoot.transform, "BandGoldTrimL", PrimitiveType.Cube, new Vector3(-0.042f, -0.004f, 0.009f), Quaternion.Euler(0f, 0f, 20f), new Vector3(0.036f, 0.006f, 0.009f), pal.VexaGold, fpHeadRenderers);
            MakePart(bandRoot.transform, "BandGoldTrimR", PrimitiveType.Cube, new Vector3(0.042f, -0.004f, 0.009f), Quaternion.Euler(0f, 0f, -20f), new Vector3(0.036f, 0.006f, 0.009f), pal.VexaGold, fpHeadRenderers);
        }

        // =========================================================================
        // SHARED ROUTE GEOMETRY & HUD BUILDERS
        // =========================================================================

        private static void BuildRouteProBuilderGeometry(
            Transform parent,
            ArenaGeometry arena,
            RouteDefinition route,
            List<RouteBoxSpec> boxSpecs,
            List<RouteRampSpec> rampSpecs,
            Vector3 startArchBase,
            Vector3 finishArchBase,
            RoutePalette pal)
        {
            foreach (var spec in boxSpecs)
            {
                ArenaBox b = spec.Box;
                Vector3 center = new Vector3((b.MinX + b.MaxX) * 0.5f, (b.MinY + b.MaxY) * 0.5f, (b.MinZ + b.MaxZ) * 0.5f);
                Vector3 size = new Vector3(b.MaxX - b.MinX, b.MaxY - b.MinY, b.MaxZ - b.MinZ);
                Material mat = spec.Style switch
                {
                    RouteSurfaceStyle.GoldChute => pal.ChuteSurface,
                    RouteSurfaceStyle.MossWallRun => pal.WallRunSurface,
                    RouteSurfaceStyle.TempleLintel => pal.LintelSurface,
                    RouteSurfaceStyle.AccentPillar => pal.PillarSurface,
                    _ => pal.StoneDeck
                };
                CreateProBuilderCube(parent, b.Id, center, size, mat, addCollider: true);
            }

            foreach (var spec in rampSpecs)
            {
                Material mat = spec.Style == RouteSurfaceStyle.GoldChute ? pal.ChuteSurface : pal.StoneDeck;
                CreateProBuilderRamp(parent, spec.Ramp, mat);
            }

            foreach (var p in arena.Poles)
            {
                ProBuilderMesh pb = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 16, p.Radius, p.Height, 1, 0);
                pb.gameObject.name = p.Id;
                pb.transform.SetParent(parent, false);
                pb.transform.position = new Vector3(p.X, p.Y + p.Height * 0.5f, p.Z);
                FinalizePb(pb, pal.SpeedPole, false);

                ProBuilderMesh halo = ShapeGenerator.GenerateTorus(PivotLocation.Center, 12, 16, p.Radius * 2.4f, p.Radius * 0.5f, true, 360f, 360f, true);
                halo.gameObject.name = p.Id + "_Halo";
                halo.transform.SetParent(pb.transform, false);
                halo.transform.localPosition = new Vector3(0f, p.Height * 0.25f, 0f);
                FinalizePb(halo, pal.SpeedPole, false);
            }

            foreach (var pad in arena.LaunchPads)
            {
                ProBuilderMesh pb = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 20, pad.Radius, 0.24f, 0, 0);
                pb.gameObject.name = pad.Id;
                pb.transform.SetParent(parent, false);
                pb.transform.position = new Vector3(pad.X, pad.Y + 0.12f, pad.Z);
                FinalizePb(pb, pal.LaunchPad, false);
            }

            BuildGateArch(parent, "StartGateArch", startArchBase, 12f, 6.2f, pal.FinishGate, pal.PillarSurface);
            foreach (var cp in route.checkpoints)
            {
                float floorY = cp.RespawnPosition.y;
                BuildGateArch(parent, $"Gate_{cp.Label.Replace(" ", "")}", new Vector3(cp.TriggerCenter.x, floorY, cp.TriggerCenter.z), 13f, 6.5f, pal.GateArch, pal.PillarSurface);
            }
            BuildGateArch(parent, "FinishGateArch", finishArchBase, 15f, 8.2f, pal.FinishGate, pal.PillarSurface);
        }

        private static void BuildGateArch(Transform parent, string name, Vector3 baseCenter, float spanWidth, float height, Material glowMat, Material pillarMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            float halfW = spanWidth * 0.5f;

            CreateProBuilderCube(root.transform, "PillarL", baseCenter + new Vector3(-halfW, height * 0.5f, 0f), new Vector3(0.95f, height, 0.95f), pillarMat, false);
            CreateProBuilderCube(root.transform, "PillarR", baseCenter + new Vector3(halfW, height * 0.5f, 0f), new Vector3(0.95f, height, 0.95f), pillarMat, false);
            CreateProBuilderCube(root.transform, "TopBeam", baseCenter + new Vector3(0f, height + 0.45f, 0f), new Vector3(spanWidth + 2.0f, 0.95f, 1.15f), glowMat, false);
            CreateProBuilderCube(root.transform, "FloorStrip", baseCenter + new Vector3(0f, 0.04f, 0f), new Vector3(spanWidth, 0.08f, 0.65f), glowMat, false);
        }

        private static void BuildRouteVistaBackdrop(Transform parent, float startY, float endY, RoutePalette pal)
        {
            var bg = new GameObject("RouteVistaBackdrop");
            bg.transform.SetParent(parent, false);

            float[] zOffsets = { 8f, 52f, 100f, 148f, 196f, 244f };
            for (int i = 0; i < zOffsets.Length; i++)
            {
                float t = (float)i / (zOffsets.Length - 1);
                float baseY = Mathf.Lerp(startY, endY, t) - 18f;
                float z = zOffsets[i];
                float sideX = 26f + (i % 2) * 8f;
                float h = 44f + (i % 3) * 10f;

                CreateProBuilderCube(bg.transform, $"VistaColL_{i}", new Vector3(-sideX, baseY, z), new Vector3(6.0f, h, 6.0f), pal.PillarSurface, false);
                CreateProBuilderCube(bg.transform, $"VistaCapL_{i}", new Vector3(-sideX, baseY + h * 0.5f + 2.2f, z), new Vector3(12f, 4.8f, 12f), pal.Foliage, false);

                CreateProBuilderCube(bg.transform, $"VistaColR_{i}", new Vector3(sideX, baseY + 2f, z + 14f), new Vector3(6.0f, h, 6.0f), pal.PillarSurface, false);
                CreateProBuilderCube(bg.transform, $"VistaCapR_{i}", new Vector3(sideX, baseY + h * 0.5f + 4.2f, z + 14f), new Vector3(12f, 4.8f, 12f), pal.Foliage, false);
            }
        }

        private static void BuildRouteAndDateHudCanvas(
            JunglePlayerController player,
            VrmCharacterRig vrmRig,
            RouteRunManager runManager,
            CinemachineBrain brain,
            CinemachineCamera dateCam,
            Transform dateAnchor,
            Sprite whiteSprite,
            CharacterPhysicsProfile profile,
            RouteDefinition route,
            Color accent)
        {
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            GameObject canvasGo = new GameObject("HUDCanvas");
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
            RouteHud routeHud = canvasGo.AddComponent<RouteHud>();
            DateSceneHud dateHud = canvasGo.AddComponent<DateSceneHud>();
            DateSceneController dateController = canvasGo.AddComponent<DateSceneController>();

            string heroUpper = profile != null ? profile.displayName.ToUpperInvariant() : "SOLANA";
            string archUpper = profile != null ? profile.archetypeTitle.ToUpperInvariant() : "RUNNER";

            // --- TOP-LEFT CHARACTER CARD ---
            RectTransform charPanel = CreatePanel(canvasGo.transform, "CharacterCard", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(490f, 110f), Hex("#0F131A", 0.90f), whiteSprite);
            charPanel.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
            AddOutline(charPanel.gameObject, Color.black, 3f);

            UnityEngine.UI.Image charStripe = CreateImage(charPanel, "AccentStripe", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, 0f), accent, whiteSprite);
            TMP_Text charNameTxt = CreateTmp(charPanel, "CharacterName", $"{heroUpper}  {archUpper}", 28f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(24f, 22f), new Vector2(455f, 38f), new Vector2(0f, 0.5f));
            TMP_Text charStatsTxt = CreateTmp(charPanel, "CharacterStats", "DUAL-MASS", 15f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#CBD5E1"), new Vector2(24f, -10f), new Vector2(455f, 24f), new Vector2(0f, 0.5f));
            TMP_Text camModeTxt = CreateTmp(charPanel, "CameraMode", "CAM: 3RD PERSON [V]  |  [1-4] CAST", 14f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#94A3B8"), new Vector2(24f, -34f), new Vector2(455f, 22f), new Vector2(0f, 0.5f));

            // --- TOP-CENTER ROUTE TIMER & SPLITS CARD ---
            RectTransform timerPanel = CreatePanel(canvasGo.transform, "TimerCard", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(540f, 118f), Hex("#0F131A", 0.92f), whiteSprite);
            AddOutline(timerPanel.gameObject, Color.black, 3f);
            CreateImage(timerPanel, "TimerTopStripe", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 5f), accent, whiteSprite);

            TMP_Text sectionTxt = CreateTmp(timerPanel, "SectionLabel", $"{route.startSectionName.ToUpperInvariant()}   |   CP 0/3", 15f, FontStyles.Bold, TextAlignmentOptions.Center, accent, new Vector2(0f, -12f), new Vector2(520f, 22f), new Vector2(0.5f, 1f));
            TMP_Text timerTxt = CreateTmp(timerPanel, "TimerValue", "00:00.000", 52f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.white, new Vector2(0f, -34f), new Vector2(480f, 56f), new Vector2(0.5f, 1f));
            TMP_Text pbParTxt = CreateTmp(timerPanel, "PbAndPar", $"PB --:--.---   |   PAR {RouteRunManager.FormatTimeMs(route.parTimeMs)}", 15f, FontStyles.Bold, TextAlignmentOptions.Center, Hex("#CBD5E1"), new Vector2(0f, -92f), new Vector2(480f, 22f), new Vector2(0.5f, 1f));

            TMP_Text splitTxt = CreateTmp(canvasGo.transform, "SplitDeltaFlash", "CP 1  00:08.000", 26f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#80FF40"), new Vector2(0f, -152f), new Vector2(560f, 36f), new Vector2(0.5f, 1f));
            splitTxt.gameObject.SetActive(false);

            // --- TOP-RIGHT STYLE & CHEMISTRY RANK CARD ---
            RectTransform stylePanel = CreatePanel(canvasGo.transform, "StyleCard", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(390f, 110f), Hex("#0F131A", 0.90f), whiteSprite);
            stylePanel.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
            AddOutline(stylePanel.gameObject, Color.black, 3f);

            RectTransform rankBox = CreatePanel(stylePanel, "RankBadge", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(76f, 76f), Hex("#94A3B8"), whiteSprite);
            AddOutline(rankBox.gameObject, Color.black, 3f);
            UnityEngine.UI.Image rankBg = rankBox.GetComponent<UnityEngine.UI.Image>();
            TMP_Text rankTxt = CreateTmp(rankBox, "RankText", "C", 48f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.black, Vector2.zero, new Vector2(72f, 72f), new Vector2(0.5f, 0.5f));

            TMP_Text styleTxt = CreateTmp(stylePanel, "StyleScore", $"STYLE  0 / {route.styleTarget}", 22f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(18f, -20f), new Vector2(276f, 30f), new Vector2(0f, 1f));
            UnityEngine.UI.Image styleBar = CreateFilledBar(stylePanel, "StyleBar", new Vector2(18f, 34f), new Vector2(276f, 14f), accent, whiteSprite);
            TMP_Text feedTxt = CreateTmp(canvasGo.transform, "StyleFeed", "+250 INERTIA WHIP!", 20f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineRight, accent, new Vector2(-34f, -150f), new Vector2(460f, 30f), new Vector2(1f, 1f));
            feedTxt.gameObject.SetActive(false);

            // --- BOTTOM-RIGHT SPEEDOMETER CARD ---
            RectTransform speedPanel = CreatePanel(canvasGo.transform, "SpeedometerCard", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 24f), new Vector2(416f, 196f), Hex("#0F131A", 0.92f), whiteSprite);
            speedPanel.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
            AddOutline(speedPanel.gameObject, Color.black, 3f);
            UnityEngine.UI.Image speedStripe = CreateImage(speedPanel, "SpeedAccentStripe", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(10f, 0f), accent, whiteSprite);

            RectTransform stateBadge = CreatePanel(speedPanel, "StateBadge", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(150f, 34f), Hex("#28303D"), whiteSprite);
            AddOutline(stateBadge.gameObject, Color.black, 2f);
            UnityEngine.UI.Image stateBg = stateBadge.GetComponent<UnityEngine.UI.Image>();
            TMP_Text stateTxt = CreateTmp(stateBadge, "StateText", "GROUND", 20f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.white, Vector2.zero, new Vector2(146f, 32f), new Vector2(0.5f, 0.5f));

            TMP_Text peakTxt = CreateTmp(speedPanel, "PeakSpeed", "PEAK 00.0 m/s", 17f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, Hex("#94A3B8"), new Vector2(-24f, -18f), new Vector2(190f, 26f), new Vector2(1f, 1f));
            TMP_Text speedTxt = CreateTmp(speedPanel, "SpeedValue", "00.0", 68f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineRight, Color.white, new Vector2(-92f, -52f), new Vector2(280f, 76f), new Vector2(1f, 1f));
            CreateTmp(speedPanel, "SpeedUnit", "m/s", 24f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.BottomLeft, Hex("#94A3B8"), new Vector2(-22f, -86f), new Vector2(62f, 34f), new Vector2(1f, 1f));

            CreateTmp(speedPanel, "SprintLabel", "PACE", 13f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#CBD5E1"), new Vector2(18f, 35f), new Vector2(56f, 18f), new Vector2(0f, 0f));
            UnityEngine.UI.Image sprintBar = CreateFilledBar(speedPanel, "SprintBar", new Vector2(78f, 44f), new Vector2(310f, 12f), accent, whiteSprite);
            CreateTmp(speedPanel, "SpringLabel", "MASS", 13f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#CBD5E1"), new Vector2(18f, 11f), new Vector2(56f, 18f), new Vector2(0f, 0f));
            UnityEngine.UI.Image upperBar = CreateFilledBar(speedPanel, "UpperSpringBar", new Vector2(78f, 20f), new Vector2(148f, 10f), Hex("#00E5FF"), whiteSprite);
            UnityEngine.UI.Image lowerBar = CreateFilledBar(speedPanel, "LowerSpringBar", new Vector2(240f, 20f), new Vector2(148f, 10f), Hex("#FF2A85"), whiteSprite);

            // --- BOTTOM-LEFT CONTROLS STRIP ---
            RectTransform ctrlPanel = CreatePanel(canvasGo.transform, "ControlsStrip", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 24f), new Vector2(1000f, 38f), Hex("#0F131A", 0.85f), whiteSprite);
            AddOutline(ctrlPanel.gameObject, Color.black, 2f);
            CreateTmp(ctrlPanel, "ControlsText", "WASD Move  |  SPACE Jump  |  SHIFT Sprint  |  C Slide  |  Q/E Lean & Pole  |  [1-4] Cast  |  V Cam  |  R Restart  |  H Hub  |  Esc Pause", 15f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#E2E8F0"), new Vector2(16f, 0f), new Vector2(968f, 32f), new Vector2(0f, 0.5f));

            // --- CENTER CROSSHAIR, POLE PROMPT, TECHNIQUE BANNER, PAUSE & FINISH ---
            UnityEngine.UI.Image crosshairImg = CreateImage(canvasGo.transform, "CrosshairDot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.85f), whiteSprite);
            TMP_Text poleTxt = CreateTmp(canvasGo.transform, "PolePrompt", "[E / SPACE] KINETIC SLINGSHOT", 24f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, accent, new Vector2(0f, -64f), new Vector2(460f, 36f), new Vector2(0.5f, 0.5f));
            poleTxt.gameObject.SetActive(false);

            TMP_Text techTxt = CreateTmp(canvasGo.transform, "TechniqueBanner", "INERTIA WHIP!", 38f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, accent, new Vector2(0f, 130f), new Vector2(640f, 54f), new Vector2(0.5f, 0.5f));
            techTxt.gameObject.SetActive(false);

            RectTransform pausePanel = CreatePanel(canvasGo.transform, "PauseOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 110f), Hex("#0F131A", 0.92f), whiteSprite);
            AddOutline(pausePanel.gameObject, Color.black, 3f);
            CreateTmp(pausePanel, "PauseTitle", "PAUSED", 34f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, accent, new Vector2(0f, 18f), new Vector2(420f, 42f), new Vector2(0.5f, 0.5f));
            CreateTmp(pausePanel, "PauseHint", "Click Game View or Press ESC to Resume", 18f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, new Vector2(0f, -24f), new Vector2(420f, 30f), new Vector2(0.5f, 0.5f));
            pausePanel.gameObject.SetActive(false);

            RectTransform finishPanel = CreatePanel(canvasGo.transform, "FinishCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(680f, 250f), Hex("#0F131A", 0.95f), whiteSprite);
            finishPanel.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            AddOutline(finishPanel.gameObject, accent, 4f);
            TMP_Text finishTitle = CreateTmp(finishPanel, "FinishTitle", "ROUTE CLEAR!", 40f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, accent, new Vector2(28f, -20f), new Vector2(480f, 48f), new Vector2(0f, 1f));
            TMP_Text finishRank = CreateTmp(finishPanel, "FinishRank", "S", 110f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, accent, new Vector2(-34f, -30f), new Vector2(130f, 130f), new Vector2(1f, 1f));
            TMP_Text finishStats = CreateTmp(finishPanel, "FinishStats", "TIME: 00:00.000", 22f, FontStyles.Bold, TextAlignmentOptions.TopLeft, Color.white, new Vector2(28f, -84f), new Vector2(480f, 146f), new Vector2(0f, 1f));
            finishStats.textWrappingMode = TextWrappingModes.Normal;
            finishPanel.gameObject.SetActive(false);

            speedHud.BindElements(
                player,
                speedTxt, peakTxt, stateTxt, stateBg,
                sprintBar, upperBar, lowerBar, speedStripe,
                charNameTxt, charStatsTxt, camModeTxt, charStripe,
                poleTxt, techTxt, pausePanel.gameObject);

            routeHud.BindElements(
                runManager,
                sectionTxt, timerTxt, pbParTxt, splitTxt,
                styleTxt, styleBar, rankTxt, rankBg, feedTxt,
                finishPanel.gameObject, finishTitle, finishStats, finishRank);

            // --- DATE CLEAR! SLOW-MO BANNER & SKEWED ZZZ VISUAL NOVEL DATE OVERLAY ---
            RectTransform clearBanner = CreatePanel(canvasGo.transform, "DateClearBanner", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(920f, 168f), Hex("#0B0F17", 1.0f), whiteSprite);
            clearBanner.localRotation = Quaternion.Euler(0f, 0f, -2.5f);
            AddOutline(clearBanner.gameObject, accent, 5f);
            CreateImage(clearBanner, "ClearLeftAccent", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(18f, 0f), accent, whiteSprite);
            TMP_Text clearTitle = CreateTmp(clearBanner, "DateClearTitle", "DATE CLEAR!", 68f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, accent, new Vector2(44f, 20f), new Vector2(680f, 82f), new Vector2(0f, 0.5f));
            TMP_Text clearSub = CreateTmp(clearBanner, "DateClearSub", $"TIME 00:00.000   |   STYLE 1200   |   {heroUpper}", 22f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(46f, -44f), new Vector2(680f, 34f), new Vector2(0f, 0.5f));
            TMP_Text clearRank = CreateTmp(clearBanner, "DateClearRank", "S", 124f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, accent, new Vector2(-28f, 0f), new Vector2(150f, 150f), new Vector2(1f, 0.5f));
            clearBanner.gameObject.SetActive(false);

            RectTransform vnRoot = CreatePanel(canvasGo.transform, "VnDateOverlay", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(1380f, 232f), Hex("#0C1018", 0.93f), whiteSprite);
            vnRoot.localRotation = Quaternion.Euler(0f, 0f, -1.0f);
            AddOutline(vnRoot.gameObject, Color.black, 4f);
            vnRoot.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            UnityEngine.UI.Button advanceBtn = vnRoot.gameObject.AddComponent<UnityEngine.UI.Button>();
            advanceBtn.transition = Selectable.Transition.None;

            CreateImage(vnRoot, "VnTopAccent", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 6f), accent, whiteSprite);
            RectTransform speakerTag = CreatePanel(vnRoot, "SpeakerBadge", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(36f, 6f), new Vector2(260f, 52f), accent, whiteSprite);
            speakerTag.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            AddOutline(speakerTag.gameObject, Color.black, 3f);
            TMP_Text speakerTxt = CreateTmp(speakerTag, "SpeakerName", heroUpper, 30f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.black, Vector2.zero, new Vector2(246f, 44f), new Vector2(0.5f, 0.5f));

            TMP_Text runBadgeTxt = CreateTmp(vnRoot, "RunSummaryBadge", "RANK S   |   00:24.000   |   STYLE 1350", 17f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, accent, new Vector2(-34f, -20f), new Vector2(620f, 28f), new Vector2(1f, 1f));
            TMP_Text bodyTxt = CreateTmp(vnRoot, "DialogueBody", "...", 29f, FontStyles.Normal, TextAlignmentOptions.TopLeft, Color.white, new Vector2(44f, -54f), new Vector2(1290f, 128f), new Vector2(0f, 1f));
            bodyTxt.textWrappingMode = TextWrappingModes.Normal;
            TMP_Text hintTxt = CreateTmp(vnRoot, "ContinueHint", "CLICK OR PRESS [SPACE] TO CONTINUE  ▸", 17f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineRight, Hex("#CBD5E1"), new Vector2(-34f, 16f), new Vector2(540f, 26f), new Vector2(1f, 0f));
            vnRoot.gameObject.SetActive(false);

            RectTransform choicesRoot = CreatePanel(canvasGo.transform, "DateChoicesContainer", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-64f, 70f), new Vector2(760f, 330f), new Color(0f, 0f, 0f, 0f), whiteSprite);
            var choiceBtns = new UnityEngine.UI.Button[3];
            var choiceLabels = new TMP_Text[3];
            var choiceSubs = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                float yOff = 110f - i * 108f;
                RectTransform btnPanel = CreatePanel(choicesRoot, $"ChoiceButton_{i}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, yOff), new Vector2(740f, 92f), Hex("#101520", 1.0f), whiteSprite);
                btnPanel.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
                AddOutline(btnPanel.gameObject, accent, 3f);
                UnityEngine.UI.Image btnImg = btnPanel.GetComponent<UnityEngine.UI.Image>();
                btnImg.raycastTarget = true;

                UnityEngine.UI.Button btn = btnPanel.gameObject.AddComponent<UnityEngine.UI.Button>();
                ColorBlock colors = btn.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = Color.Lerp(Color.white, accent, 0.45f);
                colors.pressedColor = accent;
                colors.selectedColor = Color.Lerp(Color.white, accent, 0.45f);
                btn.colors = colors;
                btn.targetGraphic = btnImg;

                CreateImage(btnPanel, "ChoiceStripe", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, 0f), accent, whiteSprite);
                TMP_Text subTxt = CreateTmp(btnPanel, "ChoiceSub", "CHOICE", 14f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, accent, new Vector2(24f, -10f), new Vector2(690f, 20f), new Vector2(0f, 1f));
                TMP_Text lblTxt = CreateTmp(btnPanel, "ChoiceLabel", $"[{i + 1}] Option", 20f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(24f, -34f), new Vector2(696f, 52f), new Vector2(0f, 1f));
                lblTxt.textWrappingMode = TextWrappingModes.Normal;

                choiceBtns[i] = btn;
                choiceLabels[i] = lblTxt;
                choiceSubs[i] = subTxt;
            }
            choicesRoot.gameObject.SetActive(false);

            RectTransform endingRoot = CreatePanel(canvasGo.transform, "DateEndingCard", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-64f, 10f), new Vector2(760f, 430f), Hex("#0C1018", 1.0f), whiteSprite);
            endingRoot.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            AddOutline(endingRoot.gameObject, accent, 4f);
            CreateImage(endingRoot, "EndingTopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 8f), accent, whiteSprite);

            TMP_Text endSub = CreateTmp(endingRoot, "EndingSubtitle", $"{heroUpper} · DATE ENDING", 17f, FontStyles.Bold, TextAlignmentOptions.Center, accent, new Vector2(0f, -26f), new Vector2(700f, 26f), new Vector2(0.5f, 1f));
            TMP_Text endTitle = CreateTmp(endingRoot, "EndingTitle", "S-RANK SOULMATE", 50f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.white, new Vector2(0f, -56f), new Vector2(710f, 62f), new Vector2(0.5f, 1f));
            TMP_Text endHearts = CreateTmp(endingRoot, "EndingHearts", "♥  ♥  ♥", 56f, FontStyles.Bold, TextAlignmentOptions.Center, Hex("#FF3B7F"), new Vector2(0f, -126f), new Vector2(560f, 68f), new Vector2(0.5f, 1f));
            TMP_Text endStats = CreateTmp(endingRoot, "EndingStats", "CHEMISTRY RANK: S", 21f, FontStyles.Bold, TextAlignmentOptions.Center, Hex("#E2E8F0"), new Vector2(0f, -206f), new Vector2(690f, 100f), new Vector2(0.5f, 1f));
            endStats.textWrappingMode = TextWrappingModes.Normal;

            UnityEngine.UI.Button hubBtn = CreateActionButton(endingRoot, "ReturnHubButton", "RETURN TO JUNGLE HUB  [H]", new Vector2(-178f, 52f), new Vector2(336f, 62f), accent, Color.black, whiteSprite);
            UnityEngine.UI.Button retryBtn = CreateActionButton(endingRoot, "RunAgainButton", "RUN AGAIN  [R]", new Vector2(182f, 52f), new Vector2(316f, 62f), Hex("#1E293B"), Color.white, whiteSprite);
            endingRoot.gameObject.SetActive(false);

            dateHud.BindElements(
                clearBanner.gameObject, clearTitle, clearRank, clearSub,
                vnRoot.gameObject, speakerTxt, runBadgeTxt, bodyTxt, hintTxt, advanceBtn,
                choicesRoot.gameObject, choiceBtns, choiceLabels, choiceSubs,
                endingRoot.gameObject, endTitle, endSub, endHearts, endStats, hubBtn, retryBtn);

            dateController.Configure(
                player,
                vrmRig,
                runManager,
                brain,
                dateCam,
                dateAnchor,
                dateHud,
                new[]
                {
                    charPanel.gameObject,
                    timerPanel.gameObject,
                    stylePanel.gameObject,
                    speedPanel.gameObject,
                    ctrlPanel.gameObject,
                    crosshairImg.gameObject
                });
        }

        // =========================================================================
        // MATERIALS, HELPERS & BUILD SETTINGS
        // =========================================================================

        private static AccessoryPalette CreateAccessoryMaterials()
        {
            return new AccessoryPalette
            {
                KoraHornPale = UpsertMToon10Mat(Phase4MatsDir, "Mat_KoraHornPale", Hex("#EFE4CE"), Hex("#BFB093")),
                KoraCream = UpsertMToon10Mat(Phase4MatsDir, "Mat_KoraCream", Hex("#FCF1DE"), Hex("#D6C3A5")),
                KoraEspresso = UpsertMToon10Mat(Phase4MatsDir, "Mat_KoraEspresso", Hex("#3D2418"), Hex("#21120B")),
                KoraGold = UpsertMToon10Mat(Phase4MatsDir, "Mat_KoraGoldBell", Hex("#FFD000"), Hex("#B88200")),
                KoraPinkInnerEar = UpsertMToon10Mat(Phase4MatsDir, "Mat_KoraInnerEar", Hex("#F2A6A0"), Hex("#CC7D78")),
                VexaBandDark = UpsertMToon10Mat(Phase4MatsDir, "Mat_VexaHeadbandDark", Hex("#1C1B22"), Hex("#0D0C12")),
                VexaGold = UpsertMToon10Mat(Phase4MatsDir, "Mat_VexaHeadbandGold", Hex("#E8B931"), Hex("#9C7014")),
                LumiLime = UpsertMToon10Mat(Phase4MatsDir, "Mat_LumiAccentLime", Hex("#D4FF00"), Hex("#88AA00")),
                SolanaVeilBlack = AssetDatabase.LoadAssetAtPath<Material>(TempleMatsDir + "/Mat_SolanaVeilBlack.mat"),
                SolanaVeilWhite = AssetDatabase.LoadAssetAtPath<Material>(TempleMatsDir + "/Mat_SolanaVeilWhite.mat"),
                SolanaCrossGold = AssetDatabase.LoadAssetAtPath<Material>(TempleMatsDir + "/Mat_SolanaCrossGold.mat")
            };
        }

        public static void EnsureBuildScenesOrder()
        {
            string[] desiredOrder =
            {
                HubScenePath,
                SolanaRoutePath,
                KoraRoutePath,
                VexaRoutePath,
                LumiRoutePath,
                GreyboxScenePath
            };

            var ordered = new List<EditorBuildSettingsScene>();
            foreach (string p in desiredOrder)
            {
                if (File.Exists(p))
                    ordered.Add(new EditorBuildSettingsScene(p, true));
            }
            foreach (var existing in EditorBuildSettings.scenes)
            {
                if (!ordered.Exists(s => s.path == existing.path))
                    ordered.Add(existing);
            }
            EditorBuildSettings.scenes = ordered.ToArray();
        }

        private static Material UpsertUrpMat(string dir, string name, Color baseColor, float smoothness, Color emission)
        {
            EnsureFolder(dir);
            string path = $"{dir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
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

        private static Material UpsertMToon10Mat(string dir, string name, Color litColor, Color shadeColor)
        {
            EnsureFolder(dir);
            string path = $"{dir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("VRM10/Universal Render Pipeline/MToon10") ?? Shader.Find("Universal Render Pipeline/Lit");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_Color")) mat.SetColor("_Color", litColor);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", litColor);
            if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", shadeColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject MakePart(Transform parent, string name, PrimitiveType type, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat, List<Renderer> fpList)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = 2;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            Renderer r = go.GetComponent<Renderer>();
            if (mat != null) r.sharedMaterial = mat;
            fpList?.Add(r);
            return go;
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

        private static void DestroyIfExists(Transform parent, string childName)
        {
            if (parent == null) return;
            Transform existing = parent.Find(childName);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursive(child.gameObject, layer);
        }

        private static void EnsureFirstPersonHiddenLayer()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var layersProp = so.FindProperty("layers");
            if (layersProp != null && layersProp.arraySize > VrmCharacterRig.FirstPersonHiddenLayer)
            {
                var slot = layersProp.GetArrayElementAtIndex(VrmCharacterRig.FirstPersonHiddenLayer);
                if (slot != null && slot.stringValue != "FirstPersonHidden")
                {
                    slot.stringValue = "FirstPersonHidden";
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        private static CharacterPhysicsProfile[] LoadAllProfiles()
        {
            var list = new List<CharacterPhysicsProfile>();
            string[] names = { "Profile_Solana.asset", "Profile_Kora.asset", "Profile_Vexa.asset", "Profile_Lumi.asset" };
            foreach (string n in names)
            {
                var p = AssetDatabase.LoadAssetAtPath<CharacterPhysicsProfile>($"{ProfilesDir}/{n}");
                if (p != null) list.Add(p);
            }
            return list.ToArray();
        }

        private static CharacterPhysicsProfile FindProfile(CharacterPhysicsProfile[] profiles, string id)
        {
            for (int i = 0; i < profiles.Length; i++)
                if (profiles[i] != null && string.Equals(profiles[i].characterId, id, StringComparison.OrdinalIgnoreCase))
                    return profiles[i];
            return null;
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
            CreateTmp(rt, "Label", label, 18f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, textColor, Vector2.zero, size - new Vector2(18f, 8f), new Vector2(0.5f, 0.5f));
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
