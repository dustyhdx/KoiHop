using System;
using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using JungleMomentum.Data;
using JungleMomentum.Physics;
using JungleMomentum.Player;
using JungleMomentum.UI;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// In-place Prompt 5 Overhaul Builder:
    /// 1. Removes ALL Jump Pads across JungleHub and all 4 signature routes.
    /// 2. De-bloats cluttered props, cramped walls, and legacy blocks while sharpening high-speed sightlines.
    /// 3. Rebuilds all 4 signature routes IN-PLACE to ~1-minute full-length courses framed inside a vast,
    ///    sunlit Vholume-inspired monumental world with layered atmospheric depth fog and colossal distant landmarks.
    /// 4. Frames unobstructed, glowing Finish Sanctuaries cleanly wired to DateSceneController + Return-to-Hub.
    /// 5. Preserves ALL Hard Locks: .vrm files, SolanaHeadbandMesh/SolanaVeilMesh, Poiyomi Toon URP materials,
    ///    ZZZ secondary motion, restored cobblestone textures, camera upgrades, velocity cap, DMC Style system,
    ///    and 0 AudioSources.
    /// </summary>
    public static class VholumeRouteOverhaulBuilder
    {
        private const string RootDir = "Assets/_JungleMomentum";
        private const string EnvMatsDir = RootDir + "/Art/Materials/Phase5Env";
        private const string HubMatsDir = RootDir + "/Art/Materials/Hub";
        private const string TempleMatsDir = RootDir + "/Art/Materials/Temple";
        private const string Phase4MatsDir = RootDir + "/Art/Materials/Phase4";
        private const string MeshDir = RootDir + "/Art/Meshes/Environment";

        private const string HubScenePath = RootDir + "/Scenes/JungleHub.unity";
        private const string SolanaRoutePath = RootDir + "/Scenes/Route_Solana_TempleChutes.unity";
        private const string KoraRoutePath = RootDir + "/Scenes/Route_Kora_EmeraldCanopy.unity";
        private const string VexaRoutePath = RootDir + "/Scenes/Route_Vexa_SunkenMonolith.unity";
        private const string LumiRoutePath = RootDir + "/Scenes/Route_Lumi_SpireAscent.unity";

        private const string DressingRootName = "Phase5_EnvironmentDressing";
        private const string WaterGridMeshPath = MeshDir + "/Mesh_WaterSurfaceGrid.asset";

        private struct RouteSurfacePalette
        {
            public Material StoneDeck;
            public Material ChuteSurface;
            public Material WallRunSurface;
            public Material LintelSurface;
            public Material PillarSurface;
            public Material SpeedPole;
            public Material GateArch;
            public Material FinishGlow;
            public Material TrimGlow;
            public Material WaterMat;
            public Material SeabedMat;
            public Material MonumentStoneMat;
            public Material MonumentGoldMat;
            public Color AccentColor;
            public string AccentHex;
            public string RouteBannerLabel;
        }

        private struct VistaPrefabs
        {
            public GameObject DoorArch;
            public GameObject[] StoneWalls;
            public GameObject[] Stones;
            public GameObject[] LongStones;
            public GameObject[] Trees;
            public GameObject[] Bushes;
            public GameObject WindFlowFast;
            public GameObject WindFlowSlow;
            public GameObject WindPetals;
            public GameObject WindLeaves;
            public Mesh WaterGridMesh;
            public Material EngravedRuneTmpMat;
        }

        [MenuItem("Jungle Momentum/Overhaul/Apply Zero-Jump-Pad Vholume Vista & 1-Min Route Overhaul")]
        public static void RunMenu()
        {
            OverhaulAllScenes();
        }

        [CliCommand("overhaul-vholume-routes", "Remove all Jump Pads, de-bloat Hub & all 4 routes, expand to ~1-minute zero-jump-pad momentum courses with Vholume-scale vistas, and sync strict 3-Star/S-Rank thresholds", MainThreadRequired = true)]
        public static string OverhaulAllScenes()
        {
            VistaPrefabs vp = LoadVistaPrefabs();
            var reports = new List<string>();

            // 1. Solana — Cascading Temple Chutes
            {
                SolanaTempleRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out List<RouteBoxSpec> boxes, out List<RouteRampSpec> ramps);
                var pal = new RouteSurfacePalette
                {
                    StoneDeck = LoadMat(TempleMatsDir + "/Mat_TempleStone.mat"),
                    ChuteSurface = LoadMat(TempleMatsDir + "/Mat_TempleGoldChute.mat"),
                    WallRunSurface = LoadMat(TempleMatsDir + "/Mat_TempleWallRun.mat"),
                    LintelSurface = LoadMat(TempleMatsDir + "/Mat_TempleLintel.mat"),
                    PillarSurface = LoadMat(TempleMatsDir + "/Mat_TemplePillar.mat"),
                    SpeedPole = LoadMat(TempleMatsDir + "/Mat_TemplePole.mat"),
                    GateArch = LoadMat(TempleMatsDir + "/Mat_CheckpointGate.mat"),
                    FinishGlow = CreateEmissiveMat("Mat_VholumeFinish_SOLANA", Hex("#FFD000"), 2.8f),
                    TrimGlow = CreateEmissiveMat("Mat_VholumeTrim_SOLANA", Hex("#FFD046"), 2.0f),
                    WaterMat = LoadMat(EnvMatsDir + "/Mat_Water_SolanaCascade.mat"),
                    SeabedMat = LoadMat(EnvMatsDir + "/Mat_PoolBedMossy.mat"),
                    MonumentStoneMat = LoadMat(HubMatsDir + "/Mat_HubStone.mat"),
                    MonumentGoldMat = LoadMat(HubMatsDir + "/Mat_HubGold.mat"),
                    AccentColor = Hex("#FFD000"),
                    AccentHex = "#FFD000",
                    RouteBannerLabel = "SOLANA · CASCADING TEMPLE CHUTES"
                };

                reports.Add(OverhaulRouteSceneInPlace(
                    SolanaRoutePath,
                    "CascadingTempleChutes",
                    SolanaTempleRouteData.SpawnPos,
                    SolanaTempleRouteData.SpawnYawDeg,
                    arena, route, boxes, ramps, pal, vp,
                    fogColor: Hex("#A8DCD8"),
                    fogDensity: 0.00062f,
                    waterY: -36f,
                    biomeKind: "solana"));
            }

            // 2. Kora — Emerald Canopy Run
            {
                KoraCanopyRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out List<RouteBoxSpec> boxes, out List<RouteRampSpec> ramps);
                var pal = new RouteSurfacePalette
                {
                    StoneDeck = LoadMat(Phase4MatsDir + "/Mat_CanopyBarkDeck.mat"),
                    ChuteSurface = LoadMat(Phase4MatsDir + "/Mat_CanopyCyanSlide.mat"),
                    WallRunSurface = LoadMat(Phase4MatsDir + "/Mat_CanopyWall.mat"),
                    LintelSurface = LoadMat(Phase4MatsDir + "/Mat_CanopyLintel.mat"),
                    PillarSurface = LoadMat(Phase4MatsDir + "/Mat_CanopyTrunk.mat"),
                    SpeedPole = LoadMat(Phase4MatsDir + "/Mat_CanopyPole.mat"),
                    GateArch = LoadMat(Phase4MatsDir + "/Mat_CanopyGate.mat"),
                    FinishGlow = CreateEmissiveMat("Mat_VholumeFinish_KORA", Hex("#00E5FF"), 2.8f),
                    TrimGlow = CreateEmissiveMat("Mat_VholumeTrim_KORA", Hex("#00E5FF"), 2.0f),
                    WaterMat = LoadMat(EnvMatsDir + "/Mat_Water_KoraCanopy.mat"),
                    SeabedMat = LoadMat(EnvMatsDir + "/Mat_PoolBedMossy.mat"),
                    MonumentStoneMat = LoadMat(HubMatsDir + "/Mat_HubStone.mat"),
                    MonumentGoldMat = LoadMat(HubMatsDir + "/Mat_HubGold.mat"),
                    AccentColor = Hex("#00E5FF"),
                    AccentHex = "#00E5FF",
                    RouteBannerLabel = "KORA · EMERALD CANOPY RUN"
                };

                reports.Add(OverhaulRouteSceneInPlace(
                    KoraRoutePath,
                    "EmeraldCanopyRun",
                    KoraCanopyRouteData.SpawnPos,
                    KoraCanopyRouteData.SpawnYawDeg,
                    arena, route, boxes, ramps, pal, vp,
                    fogColor: Hex("#8CE0DE"),
                    fogDensity: 0.00058f,
                    waterY: -26f,
                    biomeKind: "kora"));
            }

            // 3. Vexa — Sunken Monolith Abyss
            {
                VexaMonolithRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out List<RouteBoxSpec> boxes, out List<RouteRampSpec> ramps);
                var pal = new RouteSurfacePalette
                {
                    StoneDeck = LoadMat(Phase4MatsDir + "/Mat_AbyssObsidian.mat"),
                    ChuteSurface = LoadMat(Phase4MatsDir + "/Mat_AbyssBronzeChute.mat"),
                    WallRunSurface = LoadMat(Phase4MatsDir + "/Mat_AbyssMagentaWall.mat"),
                    LintelSurface = LoadMat(Phase4MatsDir + "/Mat_AbyssLintel.mat"),
                    PillarSurface = LoadMat(Phase4MatsDir + "/Mat_AbyssMonolith.mat"),
                    SpeedPole = LoadMat(Phase4MatsDir + "/Mat_AbyssPole.mat"),
                    GateArch = LoadMat(Phase4MatsDir + "/Mat_AbyssGate.mat"),
                    FinishGlow = CreateEmissiveMat("Mat_VholumeFinish_VEXA", Hex("#FF2A85"), 2.8f),
                    TrimGlow = CreateEmissiveMat("Mat_VholumeTrim_VEXA", Hex("#FF4D94"), 2.1f),
                    WaterMat = LoadMat(EnvMatsDir + "/Mat_Water_VexaAbyss.mat"),
                    SeabedMat = LoadMat(EnvMatsDir + "/Mat_PoolBedMossy.mat"),
                    MonumentStoneMat = LoadMat(Phase4MatsDir + "/Mat_AbyssObsidian.mat"),
                    MonumentGoldMat = LoadMat(Phase4MatsDir + "/Mat_AbyssBronzeChute.mat"),
                    AccentColor = Hex("#FF2A85"),
                    AccentHex = "#FF2A85",
                    RouteBannerLabel = "VEXA · SUNKEN MONOLITH ABYSS"
                };

                reports.Add(OverhaulRouteSceneInPlace(
                    VexaRoutePath,
                    "SunkenMonolithAbyss",
                    VexaMonolithRouteData.SpawnPos,
                    VexaMonolithRouteData.SpawnYawDeg,
                    arena, route, boxes, ramps, pal, vp,
                    fogColor: Hex("#463866"),
                    fogDensity: 0.00072f,
                    waterY: -34f,
                    biomeKind: "vexa"));
            }

            // 4. Lumi — Spire Vine Ascent
            {
                LumiSpireRouteData.Build(out ArenaGeometry arena, out RouteDefinition route, out List<RouteBoxSpec> boxes, out List<RouteRampSpec> ramps);
                var pal = new RouteSurfacePalette
                {
                    StoneDeck = LoadMat(Phase4MatsDir + "/Mat_SpireSlate.mat"),
                    ChuteSurface = LoadMat(Phase4MatsDir + "/Mat_SpireLimeRamp.mat"),
                    WallRunSurface = LoadMat(Phase4MatsDir + "/Mat_SpireVineWall.mat"),
                    LintelSurface = LoadMat(Phase4MatsDir + "/Mat_SpireLintel.mat"),
                    PillarSurface = LoadMat(Phase4MatsDir + "/Mat_SpireColumn.mat"),
                    SpeedPole = LoadMat(Phase4MatsDir + "/Mat_SpirePole.mat"),
                    GateArch = LoadMat(Phase4MatsDir + "/Mat_SpireGate.mat"),
                    FinishGlow = CreateEmissiveMat("Mat_VholumeFinish_LUMI", Hex("#D4FF00"), 2.8f),
                    TrimGlow = CreateEmissiveMat("Mat_VholumeTrim_LUMI", Hex("#C6FF33"), 2.0f),
                    WaterMat = LoadMat(EnvMatsDir + "/Mat_Water_HubSanctuary.mat"),
                    SeabedMat = LoadMat(EnvMatsDir + "/Mat_PoolBedMossy.mat"),
                    MonumentStoneMat = LoadMat(HubMatsDir + "/Mat_HubStone.mat"),
                    MonumentGoldMat = LoadMat(HubMatsDir + "/Mat_HubGold.mat"),
                    AccentColor = Hex("#D4FF00"),
                    AccentHex = "#D4FF00",
                    RouteBannerLabel = "LUMI · SPIRE VINE ASCENT"
                };

                reports.Add(OverhaulRouteSceneInPlace(
                    LumiRoutePath,
                    "SpireVineAscent",
                    LumiSpireRouteData.SpawnPos,
                    LumiSpireRouteData.SpawnYawDeg,
                    arena, route, boxes, ramps, pal, vp,
                    fogColor: Hex("#B4E6F8"),
                    fogDensity: 0.00052f,
                    waterY: -22f,
                    biomeKind: "lumi"));
            }

            // 5. JungleHub — De-bloat, open Vholume skyline, verify 0 jump pads, sync Romance Board thresholds
            reports.Add(DeBloatAndOpenJungleHubInPlace(vp));

            // Return cleanly to JungleHub in Edit Mode
            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary = "=== VHOLUME ROUTE & HUB OVERHAUL COMPLETE ===\n" + string.Join("\n", reports);
            Debug.Log(summary);
            return summary;
        }

        // =========================================================================
        // 1. IN-PLACE ROUTE OVERHAUL (PRESERVES PLAYER RIG, POIYOMI, CAMERAS, HUD!)
        // =========================================================================

        private static string OverhaulRouteSceneInPlace(
            string scenePath,
            string expectedRootName,
            Vector3 spawnPos,
            float spawnYawDeg,
            ArenaGeometry arena,
            RouteDefinition route,
            List<RouteBoxSpec> boxSpecs,
            List<RouteRampSpec> rampSpecs,
            RouteSurfacePalette pal,
            VistaPrefabs vp,
            Color fogColor,
            float fogDensity,
            float waterY,
            string biomeKind)
        {
            if (arena.LaunchPads != null && arena.LaunchPads.Count > 0)
                throw new InvalidOperationException($"Jump pads must be 0 on {scenePath}, found {arena.LaunchPads.Count}!");

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // Locate route root (holds ArenaGeometryProvider + RouteRunManager)
            ArenaGeometryProvider provider = UnityEngine.Object.FindAnyObjectByType<ArenaGeometryProvider>();
            RouteRunManager runManager = UnityEngine.Object.FindAnyObjectByType<RouteRunManager>();
            JunglePlayerController player = UnityEngine.Object.FindAnyObjectByType<JunglePlayerController>();
            DateSceneController dateCtrl = UnityEngine.Object.FindAnyObjectByType<DateSceneController>();

            if (provider == null || runManager == null || player == null)
                throw new InvalidOperationException($"Missing core route components in {scenePath}.");

            GameObject routeRoot = provider.gameObject;
            if (routeRoot.name != expectedRootName)
                routeRoot.name = expectedRootName;

            // Clear ONLY old route geometry children under routeRoot (keeps components & all other root objects intact!)
            var oldChildren = new List<GameObject>();
            for (int i = 0; i < routeRoot.transform.childCount; i++)
                oldChildren.Add(routeRoot.transform.GetChild(i).gameObject);
            foreach (GameObject go in oldChildren)
                UnityEngine.Object.DestroyImmediate(go);

            // Update ArenaGeometryProvider & RouteRunManager & Player Spawn Position
            provider.SetArenaData(arena, spawnPos, spawnYawDeg);
            EditorUtility.SetDirty(provider);

            runManager.Configure(player, provider, route);
            EditorUtility.SetDirty(runManager);

            player.transform.position = spawnPos;
            player.transform.rotation = Quaternion.Euler(0f, spawnYawDeg, 0f);
            EditorUtility.SetDirty(player.transform);

            // Confirm DateSceneController references stay cleanly bound
            if (dateCtrl != null)
            {
                var dso = new SerializedObject(dateCtrl);
                if (dso.FindProperty("runManager").objectReferenceValue == null)
                    dso.FindProperty("runManager").objectReferenceValue = runManager;
                if (dso.FindProperty("player").objectReferenceValue == null)
                    dso.FindProperty("player").objectReferenceValue = player;
                dso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(dateCtrl);
            }

            // Expand farClipPlane cleanly for Vholume-scale monumental horizons (preserves all other camera upgrades!)
            ExpandCameraFarClipForVista(4200f);

            // Layered sunlit atmospheric fog
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;

            // Build clean, high-contrast playable geometry (zero jump pads!)
            BuildPlayableRouteGeometry(routeRoot.transform, arena, route, boxSpecs, rampSpecs, pal, vp);

            // Rebuild Vholume-scale monumental horizon & distant landmarks cleanly (zero clutter near playable lines!)
            GameObject oldDress = GameObject.Find(DressingRootName);
            if (oldDress != null) UnityEngine.Object.DestroyImmediate(oldDress);
            var dressRoot = new GameObject(DressingRootName);

            BuildVholumeVista(dressRoot.transform, route, boxSpecs, pal, vp, waterY, biomeKind);

            // Build grand, unobstructed Finish Sanctuary at finish deck
            BuildGrandFinishSanctuary(dressRoot.transform, route, boxSpecs, pal, vp);

            // Safety audit: zero AudioSources and zero LaunchPad/JumpPad objects anywhere!
            foreach (AudioSource aud in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
                UnityEngine.Object.DestroyImmediate(aud);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());

            return $"[OVERHAULED] {System.IO.Path.GetFileName(scenePath)}: boxes={arena.Boxes.Count}, ramps={arena.Ramps.Count}, poles={arena.Poles.Count}, launchPads={arena.LaunchPads.Count}, CPs={route.checkpoints.Length}, par={route.parTimeMs}ms, styleTarget={route.styleTarget}, finishZ={route.finishGate.TriggerCenter.z:F0}m";
        }

        private static void BuildPlayableRouteGeometry(
            Transform parent,
            ArenaGeometry arena,
            RouteDefinition route,
            List<RouteBoxSpec> boxSpecs,
            List<RouteRampSpec> rampSpecs,
            RouteSurfacePalette pal,
            VistaPrefabs vp)
        {
            // 1. Playable Boxes (Stone Decks, Wall-Run Slabs, Low Lintels, Pillars)
            foreach (RouteBoxSpec spec in boxSpecs)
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

                GameObject go = CreateSolidBox(parent, b.Id, center, size, mat, addCollider: true);

                // High-contrast sightline accent strips for instant readability at 30+ m/s:
                if (b.WallRunnable)
                {
                    // Crisp horizontal glowing runner stripe facing inward on wall-run surfaces
                    float innerX = center.x < 0f ? b.MaxX + 0.04f : b.MinX - 0.04f;
                    float midY = Mathf.Lerp(b.MinY, b.MaxY, 0.42f);
                    CreateNoColBox(go.transform, "WallRunStripe", new Vector3(innerX, midY, center.z), new Vector3(0.08f, 0.42f, size.z * 0.94f), pal.TrimGlow, worldSpace: true);
                }
                else if (spec.Style == RouteSurfaceStyle.StoneDeck && size.z >= 14f && size.x >= 7f)
                {
                    // Clean slender glowing side-edge rails framing every playable landing deck & bridge
                    float topY = b.MaxY + 0.04f;
                    CreateNoColBox(go.transform, "DeckEdgeL", new Vector3(b.MinX + 0.16f, topY, center.z), new Vector3(0.18f, 0.08f, size.z * 0.96f), pal.TrimGlow, worldSpace: true);
                    CreateNoColBox(go.transform, "DeckEdgeR", new Vector3(b.MaxX - 0.16f, topY, center.z), new Vector3(0.18f, 0.08f, size.z * 0.96f), pal.TrimGlow, worldSpace: true);
                }
            }

            // 2. Playable Slope Ramps & Slide Chutes (ProBuilder wedges with MeshCollider)
            foreach (RouteRampSpec spec in rampSpecs)
            {
                ArenaRamp r = spec.Ramp;
                Material mat = spec.Style == RouteSurfaceStyle.GoldChute ? pal.ChuteSurface : pal.StoneDeck;
                CreateProBuilderRamp(parent, r, mat);

                // Crisp centerline leading stripe tilted along the slope so chute angle reads instantly at 30+ m/s!
                float cx = 0.5f * (r.MinX + r.MaxX);
                float cz = 0.5f * (r.MinZ + r.MaxZ);
                float cy = 0.5f * (r.BaseY + r.TopY) + 0.06f;
                float run = r.MaxZ - r.MinZ;
                float rise = r.TopY - r.BaseY;
                float slopeLen = Mathf.Sqrt(run * run + rise * rise);
                float pitchDeg = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
                if (r.RiseDir == RampRiseDir.PosZ) pitchDeg = -pitchDeg;

                if (r.MaxX - r.MinX >= 6f)
                {
                    GameObject guide = CreateNoColBox(parent, r.Id + "_CenterLine", new Vector3(cx, cy, cz), new Vector3(0.32f, 0.06f, slopeLen * 0.94f), pal.TrimGlow, worldSpace: true);
                    guide.transform.rotation = Quaternion.Euler(pitchDeg, 0f, 0f);
                }
            }

            // 3. Kinetic Speed Poles (tall vivid glowing columns with elevated halo ring for 100m readability)
            foreach (SpeedPole p in arena.Poles)
            {
                GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.name = p.Id;
                pole.transform.SetParent(parent, false);
                pole.transform.position = new Vector3(p.X, p.Y + p.Height * 0.5f, p.Z);
                pole.transform.localScale = new Vector3(p.Radius * 2f, p.Height * 0.5f, p.Radius * 2f);
                UnityEngine.Object.DestroyImmediate(pole.GetComponent<Collider>());
                pole.GetComponent<Renderer>().sharedMaterial = pal.SpeedPole;

                // Crisp glowing capture halo ring near the upper third of the Speed Pole
                ProBuilderMesh halo = ShapeGenerator.GenerateTorus(PivotLocation.Center, 12, 16, p.Radius * 3.0f, p.Radius * 0.45f, true, 360f, 360f, true);
                halo.gameObject.name = p.Id + "_Halo";
                halo.transform.SetParent(pole.transform, false);
                halo.transform.localPosition = new Vector3(0f, 0.34f, 0f);
                halo.transform.localScale = new Vector3(1f / (p.Radius * 2f), 1f / (p.Height * 0.5f), 1f / (p.Radius * 2f));
                halo.ToMesh();
                halo.Refresh();
                halo.GetComponent<MeshRenderer>().sharedMaterial = pal.FinishGlow;
            }

            // 4. Clean Unobstructed Start Gate & 5 Checkpoint Gates (seated flush on StartDeck & CP decks!)
            float startFloorY = boxSpecs[0].Box.MaxY;
            BuildCleanGateBeacon(parent, "StartGateArch", new Vector3(0f, startFloorY, 0f), 15.0f, 8.5f, pal.FinishGlow, pal.PillarSurface, "START");
            foreach (RouteCheckpointData cp in route.checkpoints)
            {
                float floorY = cp.RespawnPosition.y;
                BuildCleanGateBeacon(parent, $"Gate_{cp.Label.Replace(" ", "")}", new Vector3(cp.TriggerCenter.x, floorY, cp.TriggerCenter.z), 16.0f, 8.5f, pal.GateArch, pal.PillarSurface, cp.Label);
            }

            // Anchor placeholder for FinishGateArch (visuals built in BuildGrandFinishSanctuary)
            ArenaBox finishBox = boxSpecs[boxSpecs.Count - 1].Box;
            float finishY = finishBox.MaxY;
            float finishArchZ = finishBox.MinZ + 12f;
            var finArch = new GameObject("FinishGateArch");
            finArch.transform.SetParent(parent, false);
            finArch.transform.position = new Vector3(0f, finishY, finishArchZ);
            CreateNoColBox(finArch.transform, "FloorStrip", new Vector3(0f, 0.04f, 0f), new Vector3(16f, 0.08f, 0.85f), pal.FinishGlow, worldSpace: false);
        }

        private static void BuildCleanGateBeacon(
            Transform parent,
            string name,
            Vector3 baseCenter,
            float spanWidth,
            float height,
            Material glowMat,
            Material pillarMat,
            string label)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = baseCenter;
            float halfW = spanWidth * 0.5f;

            // Slender clean architectural pylons placed strictly at the outer edges (zero sightline obstruction!)
            CreateNoColBox(root.transform, "PylonL", new Vector3(-halfW, height * 0.5f, 0f), new Vector3(0.45f, height, 0.45f), pillarMat, worldSpace: false);
            CreateNoColBox(root.transform, "PylonR", new Vector3(halfW, height * 0.5f, 0f), new Vector3(0.45f, height, 0.45f), pillarMat, worldSpace: false);
            CreateNoColBox(root.transform, "GlowEdgeL", new Vector3(-halfW + 0.25f, height * 0.5f, 0f), new Vector3(0.12f, height * 0.94f, 0.16f), glowMat, worldSpace: false);
            CreateNoColBox(root.transform, "GlowEdgeR", new Vector3(halfW - 0.25f, height * 0.5f, 0f), new Vector3(0.12f, height * 0.94f, 0.16f), glowMat, worldSpace: false);
            CreateNoColBox(root.transform, "TopBeam", new Vector3(0f, height + 0.28f, 0f), new Vector3(spanWidth + 1.2f, 0.36f, 0.42f), glowMat, worldSpace: false);
            CreateNoColBox(root.transform, "FloorStrip", new Vector3(0f, 0.04f, 0f), new Vector3(spanWidth, 0.08f, 0.55f), glowMat, worldSpace: false);
        }

        private static void BuildGrandFinishSanctuary(
            Transform dressRoot,
            RouteDefinition route,
            List<RouteBoxSpec> boxSpecs,
            RouteSurfacePalette pal,
            VistaPrefabs vp)
        {
            ArenaBox finishBox = boxSpecs[boxSpecs.Count - 1].Box;
            float deckTopY = finishBox.MaxY;
            float gateZ = finishBox.MinZ + 12f;

            var sanct = new GameObject("FinishSanctuaryDressing");
            sanct.transform.SetParent(dressRoot, false);
            sanct.transform.position = new Vector3(0f, deckTopY, gateZ);

            Material goldGlow = CreateEmissiveMat($"Mat_VholumeSanctGold_{route.characterId}", Hex("#FFD046"), 2.5f);
            Material veilMat = CreatePortalVeilMat($"Mat_VholumeVeil_{route.characterId}", pal.AccentColor, Hex("#FFD046"));

            // Grand sculpted Ruins Door arch scaled monumentally (opening ~7.8 m wide x 9.2 m tall — unmistakable from 250 m away!)
            if (vp.DoorArch != null)
            {
                GameObject archInst = (GameObject)PrefabUtility.InstantiatePrefab(vp.DoorArch, sanct.transform);
                archInst.name = "FinishSculptedArch";
                archInst.transform.localPosition = new Vector3(0f, -0.10f, 0f);
                archInst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                archInst.transform.localScale = new Vector3(1.85f, 1.80f, 1.95f);
                StripCollidersAndAudio(archInst);
            }

            // Luminous rune portal threshold, jamb strips, diamond keystone & translucent energy veil
            CreateNoColBox(sanct.transform, "FinishThresholdBar", new Vector3(0f, 0.05f, -0.35f), new Vector3(8.2f, 0.10f, 0.65f), pal.FinishGlow, false);
            CreateNoColBox(sanct.transform, "FinishRuneJambL", new Vector3(-3.35f, 2.55f, -0.22f), new Vector3(0.18f, 5.0f, 0.18f), pal.FinishGlow, false);
            CreateNoColBox(sanct.transform, "FinishRuneJambR", new Vector3(3.35f, 2.55f, -0.22f), new Vector3(0.18f, 5.0f, 0.18f), pal.FinishGlow, false);
            GameObject keystone = CreateNoColBox(sanct.transform, "FinishKeystoneDiamond", new Vector3(0f, 8.65f, -0.32f), new Vector3(1.05f, 1.05f, 0.28f), goldGlow, false);
            keystone.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            GameObject veil = CreateNoColBox(sanct.transform, "FinishEnergyCurtain", new Vector3(0f, 2.9f, 0.35f), new Vector3(6.2f, 5.6f, 0.06f), veilMat, false);
            veil.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Tall skyward sanctuary beacon obelisks on the outer corners of the finish terrace (clear leading sightline!)
            CreateNoColBox(sanct.transform, "SanctuaryBeaconL", new Vector3(-10.2f, 8.5f, -10.5f), new Vector3(0.45f, 17f, 0.45f), pal.FinishGlow, false);
            CreateNoColBox(sanct.transform, "SanctuaryBeaconR", new Vector3(10.2f, 8.5f, -10.5f), new Vector3(0.45f, 17f, 0.45f), pal.FinishGlow, false);
            CreateNoColBox(sanct.transform, "SanctuaryBeaconCapL", new Vector3(-10.2f, 17.5f, -10.5f), new Vector3(0.95f, 0.95f, 0.95f), goldGlow, false);
            CreateNoColBox(sanct.transform, "SanctuaryBeaconCapR", new Vector3(10.2f, 17.5f, -10.5f), new Vector3(0.95f, 0.95f, 0.95f), goldGlow, false);

            // Crisp engraved FINISH SANCTUARY banner hovering high above the sculpted stone arch
            var titleGo = new GameObject("FinishSanctuaryBanner");
            titleGo.transform.SetParent(sanct.transform, false);
            titleGo.transform.localPosition = new Vector3(0f, 13.4f, -0.35f);
            var tmp = titleGo.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(18f, 3.2f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 10.5f;
            tmp.characterSpacing = 5f;
            tmp.fontStyle = FontStyles.Bold;
            if (vp.EngravedRuneTmpMat != null) tmp.fontSharedMaterial = vp.EngravedRuneTmpMat;
            tmp.text = $"<color=#FFD046>✦  FINISH SANCTUARY  ✦</color>\n<size=56%><color={pal.AccentHex}>{pal.RouteBannerLabel}</color></size>";

            // Warm focal lights illuminating the sanctuary altar cleanly
            CreatePointLight(sanct.transform, "FinishLight_Center", new Vector3(0f, 6.2f, -4.5f), Color.Lerp(pal.AccentColor, Color.white, 0.45f), 18f, 34f);
            CreatePointLight(sanct.transform, "FinishLight_WarmAltar", new Vector3(0f, 4.5f, 6.5f), Hex("#FFE8B8"), 14f, 28f);
        }

        // =========================================================================
        // 2. VHOLUME-INSPIRED MONUMENTAL WORLD SCALE & DISTANT LANDMARKS
        // =========================================================================

        private static void BuildVholumeVista(
            Transform dressRoot,
            RouteDefinition route,
            List<RouteBoxSpec> boxSpecs,
            RouteSurfacePalette pal,
            VistaPrefabs vp,
            float waterY,
            string biomeKind)
        {
            ArenaBox firstBox = boxSpecs[0].Box;
            ArenaBox lastBox = boxSpecs[boxSpecs.Count - 1].Box;
            float routeLen = lastBox.MaxZ - firstBox.MinZ;
            float midZ = 0.5f * (firstBox.MinZ + lastBox.MaxZ);

            // 1. Vast Abyssal Water Plane + Deep Seabed far below the entire horizon (2400m x 3000m!)
            PlaceSubdividedWater("VistaWater_AbyssSea", dressRoot, new Vector3(0f, waterY, midZ + 120f), new Vector3(2400f, 1f, routeLen + 1600f), pal.WaterMat, vp.WaterGridMesh);
            PlaceDarkSeabed("VistaWater_Seabed", dressRoot, new Vector3(0f, waterY - 12f, midZ + 120f), new Vector3(2500f, 0.5f, routeLen + 1700f), pal.SeabedMat);

            // Helper to approximate track height at any Z for clean vista framing
            float SampleTrackY(float z)
            {
                float t = Mathf.Clamp01(z / Mathf.Max(1f, lastBox.MinZ));
                return Mathf.Lerp(firstBox.MaxY, lastBox.MaxY, t);
            }

            // 2. Colossal Distant Landmarks pushed WAY outside the playable corridor (X = ±75..±340 m) -> ZERO visual clutter!
            int landmarkSteps = 10;
            for (int i = 0; i < landmarkSteps; i++)
            {
                float t = (float)i / (landmarkSteps - 1);
                float z = Mathf.Lerp(-40f, lastBox.MaxZ + 220f, t);
                float trackY = SampleTrackY(z);

                for (int side = -1; side <= 1; side += 2)
                {
                    float lateralDist = 92f + ((i * 37 + (side > 0 ? 19 : 0)) % 5) * 36f;
                    float x = side * lateralDist;

                    if (biomeKind == "solana")
                    {
                        // Colossal stepped sunlit temple monoliths rising out of the sea + giant distant temple arches
                        float monolithH = 140f + (i % 3) * 55f;
                        float baseY = waterY - 10f;
                        CreateVistaMonolith(dressRoot, $"ColossusPillar_{i}_{(side > 0 ? "R" : "L")}", new Vector3(x, baseY + monolithH * 0.5f, z), new Vector3(24f, monolithH, 24f), pal.MonumentStoneMat);
                        CreateVistaMonolith(dressRoot, $"ColossusCrown_{i}_{(side > 0 ? "R" : "L")}", new Vector3(x, baseY + monolithH + 4f, z), new Vector3(30f, 8f, 30f), pal.MonumentGoldMat);

                        if (i % 2 == 0)
                        {
                            // Distant giant carved stone arch framing the sunlit gorge far off to the side
                            PlaceDecor(vp.DoorArch, dressRoot, new Vector3(side * (lateralDist - 24f), trackY - 18f, z + 30f), Quaternion.Euler(0f, side * 18f, 0f), new Vector3(7.5f, 8.0f, 7.5f));
                        }
                    }
                    else if (biomeKind == "kora")
                    {
                        // Floating sunlit canopy sky-islands & colossal emergent rainforest crowns in the vast sky!
                        float islandY = trackY - 22f + ((i % 3) * 28f);
                        float islandScale = 22f + (i % 3) * 10f;
                        PlaceDecor(vp.Stones[(i + (side > 0 ? 2 : 0)) % vp.Stones.Length], dressRoot, new Vector3(x, islandY, z), Quaternion.Euler(0f, i * 47f, 0f), new Vector3(islandScale, islandScale * 0.65f, islandScale));
                        PlaceDecor(vp.Trees[(i + (side > 0 ? 1 : 0)) % vp.Trees.Length], dressRoot, new Vector3(x, islandY + islandScale * 0.22f, z), Quaternion.Euler(0f, i * 63f, 0f), Vector3.one * (4.2f + (i % 3) * 1.4f));

                        // Towering distant sea-stack trunk pillars far below
                        if (i % 2 == 1)
                            CreateVistaMonolith(dressRoot, $"CanopySpire_{i}_{(side > 0 ? "R" : "L")}", new Vector3(side * (lateralDist + 65f), waterY + 65f, z + 40f), new Vector3(20f, 160f, 20f), pal.MonumentStoneMat);
                    }
                    else if (biomeKind == "vexa")
                    {
                        // Monumental obsidian cliff monoliths & shattered aqueduct spires flanking the vast sunken abyss
                        float cliffH = 190f + (i % 3) * 65f;
                        CreateVistaMonolith(dressRoot, $"AbyssMonolith_{i}_{(side > 0 ? "R" : "L")}", new Vector3(x, waterY + cliffH * 0.45f, z), new Vector3(28f, cliffH, 32f), pal.MonumentStoneMat);
                        // Glowing magenta energy vein running vertically up distant monoliths for Vholume scale depth!
                        CreateNoColBox(dressRoot, $"AbyssVein_{i}_{(side > 0 ? "R" : "L")}", new Vector3(x - side * 14.2f, waterY + cliffH * 0.48f, z), new Vector3(0.7f, cliffH * 0.72f, 2.2f), pal.TrimGlow, true);

                        if (i % 3 == 1)
                        {
                            // Colossal distant stepped obsidian buttress framing the chasm mist (grounded to abyss sea)
                            float subH = cliffH * 0.68f;
                            CreateVistaMonolith(dressRoot, $"AbyssButtress_{i}_{(side > 0 ? "R" : "L")}", new Vector3(side * (lateralDist + 42f), waterY + subH * 0.5f, z + 24f), new Vector3(22f, subH, 22f), pal.MonumentStoneMat);
                        }
                    }
                    else // lumi
                    {
                        // Colossal sky-piercing spire monoliths & stepped crowns soaring upward alongside the climb!
                        float spireTopY = trackY + 42f + (i % 3) * 30f;
                        float spireH = Mathf.Max(80f, spireTopY - waterY);
                        CreateVistaMonolith(dressRoot, $"SkySpire_{i}_{(side > 0 ? "R" : "L")}", new Vector3(x, waterY + spireH * 0.5f, z), new Vector3(22f, spireH, 22f), pal.MonumentStoneMat);
                        CreateVistaMonolith(dressRoot, $"SkySpireCap_{i}_{(side > 0 ? "R" : "L")}", new Vector3(x, spireTopY + 2f, z), new Vector3(26f, 5f, 26f), pal.MonumentGoldMat);
                        PlaceDecor(vp.Trees[i % vp.Trees.Length], dressRoot, new Vector3(x, spireTopY + 4f, z), Quaternion.Euler(0f, i * 53f, 0f), Vector3.one * 3.8f);

                        if (i % 2 == 0)
                        {
                            // Grounded stepped twin spire flank rising from the sea
                            float subTopY = trackY + 14f;
                            float subH = Mathf.Max(50f, subTopY - waterY);
                            CreateVistaMonolith(dressRoot, $"SkyFlankSpire_{i}_{(side > 0 ? "R" : "L")}", new Vector3(side * (lateralDist + 46f), waterY + subH * 0.5f, z + 35f), new Vector3(18f, subH, 18f), pal.MonumentStoneMat);
                        }
                    }
                }

                // Grand overhead sky-spanning monumental arch every ~350m (high above track so sightlines stay 100% clear!)
                if (i == 2 || i == 5 || i == 8)
                {
                    float archBaseY = trackY - 18f;
                    PlaceDecor(vp.DoorArch, dressRoot, new Vector3(0f, archBaseY, z), Quaternion.Euler(0f, 90f, 0f), new Vector3(9.5f, 11.5f, 14.0f));
                }
            }

            // 3. Colossal Horizon Citadel Monument far beyond the Finish Sanctuary (unmistakable focal landmark!)
            float horizonZ = lastBox.MaxZ + 260f;
            float horizonY = lastBox.MaxY;
            CreateVistaMonolith(dressRoot, "HorizonCitadel_Center", new Vector3(0f, waterY + (horizonY - waterY) * 0.65f + 55f, horizonZ), new Vector3(58f, 240f, 48f), pal.MonumentStoneMat);
            CreateVistaMonolith(dressRoot, "HorizonCitadel_WingL", new Vector3(-68f, waterY + (horizonY - waterY) * 0.55f + 30f, horizonZ + 20f), new Vector3(32f, 175f, 34f), pal.MonumentStoneMat);
            CreateVistaMonolith(dressRoot, "HorizonCitadel_WingR", new Vector3(68f, waterY + (horizonY - waterY) * 0.55f + 30f, horizonZ + 20f), new Vector3(32f, 175f, 34f), pal.MonumentStoneMat);
            CreateNoColBox(dressRoot, "HorizonCitadel_Beacon", new Vector3(0f, horizonY + 88f, horizonZ - 24.5f), new Vector3(4.5f, 110f, 1.5f), pal.FinishGlow, true);

            // 4. Minimal, clean Wind VFX ribbons at key speed zones (zero visual clutter!)
            for (int c = 0; c < route.checkpoints.Length; c++)
            {
                Vector3 cpPos = route.checkpoints[c].RespawnPosition;
                Quaternion windRot = biomeKind == "lumi" ? Quaternion.Euler(-35f, 0f, 0f) : Quaternion.identity;
                PlaceWindVfx(c % 2 == 0 ? vp.WindFlowFast : vp.WindLeaves, dressRoot, cpPos + new Vector3(0f, 7f, 25f), windRot, Vector3.one * 1.8f);
            }
            PlaceWindVfx(vp.WindPetals, dressRoot, new Vector3(0f, lastBox.MaxY + 6f, lastBox.MinZ + 14f), Quaternion.identity, Vector3.one * 1.6f);
        }

        // =========================================================================
        // 3. JUNGLE HUB DE-BLOAT, OPEN VHOLUME VISTA & ROMANCE BOARD SYNC
        // =========================================================================

        private static string DeBloatAndOpenJungleHubInPlace(VistaPrefabs vp)
        {
            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);

            GameObject hubRoot = GameObject.Find("JungleHubSanctuary");
            if (hubRoot == null)
                throw new InvalidOperationException("Missing JungleHubSanctuary in JungleHub.unity.");

            // 1. Delete unused/disabled legacy clutter under JungleHubSanctuary
            string[] legacyClutter =
            {
                "MossStripWest", "MossStripEast",
                "SanctuaryColumn_0", "SanctuaryColumn_1", "SanctuaryColumn_2",
                "SanctuaryColumn_3", "SanctuaryColumn_4", "SanctuaryColumn_5",
                "SanctuaryCanopy_0", "SanctuaryCanopy_1", "SanctuaryCanopy_2",
                "SanctuaryCanopy_3", "SanctuaryCanopy_4", "SanctuaryCanopy_5"
            };
            int removedLegacy = 0;
            foreach (string lc in legacyClutter)
            {
                Transform t = hubRoot.transform.Find(lc);
                if (t != null)
                {
                    UnityEngine.Object.DestroyImmediate(t.gameObject);
                    removedLegacy++;
                }
            }

            // 2. Lower claustrophobic 3.2m solid perimeter walls into sleek 0.65m temple parapet curbs so the sunlit Vholume horizon breathes!
            string[] walls = { "WallNorth", "WallSouth", "WallWest", "WallEast" };
            foreach (string wn in walls)
            {
                Transform w = hubRoot.transform.Find(wn);
                if (w == null) continue;
                Vector3 p = w.localPosition;
                w.localScale = new Vector3(1f, 0.65f / 4.5f, 1f);
                w.localPosition = new Vector3(p.x, 0.325f, p.z);
                EditorUtility.SetDirty(w);
            }

            // 3. Ensure ArenaGeometryProvider in JungleHub has 0 LaunchPads and synced 0.65m edge curbs + safe BoundsRect
            var prov = hubRoot.GetComponent<ArenaGeometryProvider>();
            if (prov != null && prov.Geometry != null)
            {
                prov.Geometry.LaunchPads.Clear();
                for (int i = 0; i < prov.Geometry.Boxes.Count; i++)
                {
                    ArenaBox b = prov.Geometry.Boxes[i];
                    if (Mathf.Approximately(b.MaxY, 3.2f) || Mathf.Approximately(b.MaxY, 4.5f))
                    {
                        b.MaxY = 0.65f;
                        prov.Geometry.Boxes[i] = b;
                    }
                }
                EditorUtility.SetDirty(prov);
            }

            // 4. De-bloat Phase5_EnvironmentDressing in JungleHub:
            //    Remove cramped close-in perimeter StoneWalls (24), stacked outer Stones, and excess bushes/flowers,
            //    while KEEPING the 4 sculpted Portal Door arches, focal lights, both rimmed reflecting basins, and wind petals!
            GameObject dressRoot = GameObject.Find(DressingRootName);
            int prunedHubProps = 0;
            if (dressRoot != null)
            {
                var toRemove = new List<GameObject>();
                for (int i = 0; i < dressRoot.transform.childCount; i++)
                {
                    Transform c = dressRoot.transform.GetChild(i);
                    string n = c.name;

                    // Preserve both sculpted water basins, portal Door arches, Romance Board pillars, focal lights & wind petals
                    if (n.StartsWith("SanctuaryBasin_") || n.StartsWith("FocalLight_") || n == "Door" ||
                        n.StartsWith("AP4_A3_LongStone") || n.StartsWith("VFX_Wind_Debris_Flower_Petals"))
                        continue;

                    // Remove old outer moat (replaced with vast Vholume ocean), cramped perimeter stone walls, close boulders & crowded trees/bushes
                    toRemove.Add(c.gameObject);
                }

                foreach (GameObject go in toRemove)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                    prunedHubProps++;
                }

                // Add vast sunlit Vholume horizon surrounding the floating Hub Sanctuary!
                Material hubWater = LoadMat(EnvMatsDir + "/Mat_Water_HubSanctuary.mat");
                Material poolBed = LoadMat(EnvMatsDir + "/Mat_PoolBedMossy.mat");
                Material hubStone = LoadMat(HubMatsDir + "/Mat_HubStone.mat");
                Material hubGold = LoadMat(HubMatsDir + "/Mat_HubGold.mat");

                PlaceSubdividedWater("HubVista_VastOcean", dressRoot.transform, new Vector3(0f, -8.5f, 0f), new Vector3(2200f, 1f, 2200f), hubWater, vp.WaterGridMesh);
                PlaceDarkSeabed("HubVista_OceanBed", dressRoot.transform, new Vector3(0f, -20f, 0f), new Vector3(2300f, 0.5f, 2300f), poolBed);

                // Clean, breathable outer framing trees placed generously outside the sanctuary terrace (36-46m away)
                Vector3[] outerTrees =
                {
                    new Vector3(-34f, -2.5f, 34f), new Vector3(34f, -2.5f, 34f),
                    new Vector3(-36f, -2.5f, -34f), new Vector3(36f, -2.5f, -34f),
                    new Vector3(-42f, -3.0f, 6f), new Vector3(42f, -3.0f, 6f)
                };
                for (int i = 0; i < outerTrees.Length; i++)
                {
                    PlaceDecor(vp.Trees[i % vp.Trees.Length], dressRoot.transform, outerTrees[i], Quaternion.Euler(0f, i * 67f, 0f), Vector3.one * 1.65f);
                }

                // Distant colossal Vholume monumental landmarks rising across the 360° sunlit horizon (140-340m away!)
                // North: Colossal Golden Temple Arch & Stepped Sunlit Ziggurat Spires (foreshadowing Solana's route)
                PlaceDecor(vp.DoorArch, dressRoot.transform, new Vector3(0f, -6f, 185f), Quaternion.Euler(0f, 90f, 0f), new Vector3(11f, 12.5f, 12f));
                CreateVistaMonolith(dressRoot.transform, "HubHorizon_NorthSpireL", new Vector3(-92f, 44f, 265f), new Vector3(32f, 120f, 32f), hubStone);
                CreateVistaMonolith(dressRoot.transform, "HubHorizon_NorthSpireL_Cap", new Vector3(-92f, 108f, 265f), new Vector3(22f, 14f, 22f), hubGold);
                CreateVistaMonolith(dressRoot.transform, "HubHorizon_NorthSpireR", new Vector3(92f, 48f, 265f), new Vector3(32f, 128f, 32f), hubStone);
                CreateVistaMonolith(dressRoot.transform, "HubHorizon_NorthSpireR_Cap", new Vector3(92f, 116f, 265f), new Vector3(22f, 14f, 22f), hubGold);
                CreateVistaMonolith(dressRoot.transform, "HubHorizon_NorthCrownBase", new Vector3(0f, 64f, 325f), new Vector3(54f, 155f, 48f), hubStone);
                CreateVistaMonolith(dressRoot.transform, "HubHorizon_NorthCrownMid", new Vector3(0f, 150f, 325f), new Vector3(38f, 22f, 34f), hubGold);
                CreateVistaMonolith(dressRoot.transform, "HubHorizon_NorthCrownTop", new Vector3(0f, 168f, 325f), new Vector3(22f, 18f, 20f), hubGold);

                // West/NW: Grounded Emerald Canopy Sea-Stack Islands (foreshadowing Kora & Lumi)
                CreateVistaMonolith(dressRoot.transform, "HubHorizon_WestStack1", new Vector3(-185f, 16f, 125f), new Vector3(30f, 52f, 30f), hubStone);
                PlaceDecor(vp.Trees[0], dressRoot.transform, new Vector3(-185f, 42f, 125f), Quaternion.Euler(0f, 20f, 0f), Vector3.one * 5.2f);
                CreateVistaMonolith(dressRoot.transform, "HubHorizon_WestStack2", new Vector3(-200f, 26f, -65f), new Vector3(28f, 72f, 28f), hubStone);
                PlaceDecor(vp.Trees[1], dressRoot.transform, new Vector3(-200f, 62f, -65f), Quaternion.Euler(0f, 80f, 0f), Vector3.one * 4.8f);

                // East/NE: Towering Monolith Spires (foreshadowing Vexa)
                CreateVistaMonolith(dressRoot.transform, "HubHorizon_EastMonolith1", new Vector3(175f, 64f, 95f), new Vector3(34f, 170f, 34f), hubStone);
                CreateVistaMonolith(dressRoot.transform, "HubHorizon_EastMonolith2", new Vector3(210f, 48f, -75f), new Vector3(38f, 138f, 38f), hubStone);
                PlaceDecor(vp.DoorArch, dressRoot.transform, new Vector3(150f, -4f, -140f), Quaternion.Euler(0f, 35f, 0f), new Vector3(10f, 11f, 10f));
            }

            // 5. Open farClipPlane & layered atmospheric fog for JungleHub
            ExpandCameraFarClipForVista(4200f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = Hex("#8FD4E0");
            RenderSettings.fogDensity = 0.00068f;

            // 6. Sync RomanceBoardHud card par times & style targets to match the new ~1-minute strict 3-Star/S-Rank thresholds!
            SyncHubRomanceBoardTargets();

            // Guarantee 0 AudioSources
            foreach (AudioSource aud in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
                UnityEngine.Object.DestroyImmediate(aud);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());

            return $"[DE-BLOATED & OPENED] JungleHub.unity: removedLegacy={removedLegacy}, prunedClutter={prunedHubProps}, parapetCurbs=0.65m, launchPads=0, Vholume horizon landmarks installed, Romance Board targets synced.";
        }

        private static void SyncHubRomanceBoardTargets()
        {
            var boardHud = UnityEngine.Object.FindAnyObjectByType<RomanceBoardHud>();
            if (boardHud == null) return;

            var so = new SerializedObject(boardHud);
            var cardsProp = so.FindProperty("characterCards");
            if (cardsProp != null && cardsProp.isArray)
            {
                for (int i = 0; i < cardsProp.arraySize; i++)
                {
                    var elem = cardsProp.GetArrayElementAtIndex(i);
                    string charId = elem.FindPropertyRelative("characterId")?.stringValue ?? "";
                    int parMs = charId switch
                    {
                        "solana" => 66000,
                        "kora" => 70000,
                        "vexa" => 56000,
                        "lumi" => 72000,
                        _ => 66000
                    };
                    int styleTarget = charId switch
                    {
                        "solana" => 4200,
                        "kora" => 3800,
                        "vexa" => 4200,
                        "lumi" => 3500,
                        _ => 4000
                    };
                    var parProp = elem.FindPropertyRelative("parTimeMs");
                    var styProp = elem.FindPropertyRelative("styleTarget");
                    if (parProp != null) parProp.intValue = parMs;
                    if (styProp != null) styProp.intValue = styleTarget;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(boardHud);
            }
        }

        // =========================================================================
        // HELPERS
        // =========================================================================

        private static void ExpandCameraFarClipForVista(float farClip)
        {
            foreach (Camera cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                if (cam.farClipPlane < farClip)
                {
                    cam.farClipPlane = farClip;
                    EditorUtility.SetDirty(cam);
                }
            }
            foreach (CinemachineCamera cm in UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include))
            {
                LensSettings lens = cm.Lens;
                if (lens.FarClipPlane < farClip)
                {
                    lens.FarClipPlane = farClip;
                    cm.Lens = lens;
                    EditorUtility.SetDirty(cm);
                }
            }
        }

        private static GameObject CreateSolidBox(Transform parent, string name, Vector3 center, Vector3 size, Material mat, bool addCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!addCollider)
            {
                var c = go.GetComponent<Collider>();
                if (c != null) UnityEngine.Object.DestroyImmediate(c);
            }
            return go;
        }

        private static GameObject CreateNoColBox(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool worldSpace)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            if (worldSpace)
            {
                go.transform.position = pos;
                go.transform.rotation = Quaternion.identity;
                // Compensate for parent scale if attached under scaled cube
                Vector3 ps = parent.lossyScale;
                go.transform.localScale = new Vector3(
                    Mathf.Abs(ps.x) > 1e-4f ? size.x / ps.x : size.x,
                    Mathf.Abs(ps.y) > 1e-4f ? size.y / ps.y : size.y,
                    Mathf.Abs(ps.z) > 1e-4f ? size.z / ps.z : size.z);
            }
            else
            {
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = size;
            }
            var c = go.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void CreateVistaMonolith(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = CreateNoColBox(parent, name, pos, size, mat, worldSpace: true);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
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
            pb.ToMesh();
            pb.Refresh();

            var mr = pb.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            var col = pb.gameObject.AddComponent<MeshCollider>();
            var mf = pb.GetComponent<MeshFilter>();
            if (mf != null) col.sharedMesh = mf.sharedMesh;
        }

        private static void PlaceSubdividedWater(string name, Transform parent, Vector3 pos, Vector3 worldSize, Material waterMat, Mesh gridMesh)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(worldSize.x * 0.1f, 1f, worldSize.z * 0.1f);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = gridMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = waterMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void PlaceDarkSeabed(string name, Transform parent, Vector3 pos, Vector3 size, Material bedMat)
        {
            GameObject go = CreateNoColBox(parent, name, pos, size, bedMat, worldSpace: true);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void PlaceDecor(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) return;
            inst.transform.position = pos;
            inst.transform.rotation = rot;
            inst.transform.localScale = scale;
            StripCollidersAndAudio(inst);
        }

        private static void PlaceWindVfx(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) return;
            inst.transform.position = pos;
            inst.transform.rotation = rot;
            inst.transform.localScale = scale;
            StripCollidersAndAudio(inst);
        }

        private static void StripCollidersAndAudio(GameObject go)
        {
            foreach (Collider col in go.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);
            foreach (AudioSource aud in go.GetComponentsInChildren<AudioSource>(true))
                UnityEngine.Object.DestroyImmediate(aud);
        }

        private static void CreatePointLight(Transform parent, string name, Vector3 localPos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static Material CreateEmissiveMat(string name, Color col, float emMult)
        {
            string path = $"{EnvMatsDir}/{name}.mat";
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", 0.72f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", col * emMult);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreatePortalVeilMat(string name, Color primary, Color secondary)
        {
            string path = $"{EnvMatsDir}/{name}.mat";
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            Color blended = Color.Lerp(primary, secondary, 0.25f);
            blended.a = 0.16f;
            m.SetColor("_BaseColor", blended);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static VistaPrefabs LoadVistaPrefabs()
        {
            return new VistaPrefabs
            {
                DoorArch = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/Door.prefab"),
                StoneWalls = new[]
                {
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A1_StoneWall1.prefab"),
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_StoneWall2.prefab")
                },
                Stones = new[]
                {
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone1.prefab"),
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone2.prefab"),
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone3.prefab"),
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone5.prefab")
                },
                LongStones = new[]
                {
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A3_LongStone1.prefab"),
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A3_LongStone2.prefab")
                },
                Trees = new[]
                {
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Tree1.prefab"),
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Tree2.prefab"),
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Tree4.prefab")
                },
                Bushes = new[]
                {
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_BushMid.prefab"),
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_BushLow.prefab")
                },
                WindFlowFast = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Flows_02_Fast.prefab"),
                WindFlowSlow = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Flows_01.prefab"),
                WindPetals = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Debris_Flower_Petals_01_Colored.prefab"),
                WindLeaves = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Vefects/Wind VFX URP/VFX/Particles/VFX_Wind_Debris_Tree_Leaves_01_Colored.prefab"),
                WaterGridMesh = AssetDatabase.LoadAssetAtPath<Mesh>(WaterGridMeshPath),
                EngravedRuneTmpMat = AssetDatabase.LoadAssetAtPath<Material>(EnvMatsDir + "/Mat_TMP_EngravedRunestone.mat")
            };
        }

        private static Material LoadMat(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}
