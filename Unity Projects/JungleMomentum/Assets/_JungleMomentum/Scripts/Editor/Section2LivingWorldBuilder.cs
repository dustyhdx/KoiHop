using System;
using System.Collections.Generic;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using JungleMomentum.Physics;
using JungleMomentum.Player;

namespace JungleMomentum.Editor
{
    /// <summary>
    /// Section 2: Living World Architecture, Ambient Motion & Biome Storytelling across all 4 Date Routes
    /// (plus drifting clouds & gentle foliage sway in JungleHub).
    /// - Keeps ALL playable lanes, landing zones, jump arcs, wall-runs, and Speed Poles 100% clean & unobstructed.
    /// - Adds ZERO colliders and ZERO AudioSources; preserves ArenaGeometryProvider & RouteRunManager untouched.
    /// - Builds 3-layer depth composition (Near structural grounding, Mid-ground framing arches/aqueducts/bridges/trees/banners,
    ///   Far-ground layered ridges/clouds/waterfalls/citadels), 3 cinematic scale-contrast reveal transitions per route,
    ///   and biome-specific ambient life (swaying foliage/vines/banners, drifting clouds, cascading waterfalls + mist,
    ///   sparse peripheral ambient particles, and circling gliding birds on Lumi's Spire).
    /// </summary>
    public static class Section2LivingWorldBuilder
    {
        private const string RootDir = "Assets/_JungleMomentum";
        private const string LivingMatsDir = RootDir + "/Art/Materials/LivingWorld";
        private const string MeshDir = RootDir + "/Art/Meshes/Environment";
        private const string EnvMatsDir = RootDir + "/Art/Materials/Phase5Env";
        private const string HubMatsDir = RootDir + "/Art/Materials/Hub";
        private const string TempleMatsDir = RootDir + "/Art/Materials/Temple";
        private const string Phase4MatsDir = RootDir + "/Art/Materials/Phase4";

        private const string HubScenePath = RootDir + "/Scenes/JungleHub.unity";
        private const string SolanaRoutePath = RootDir + "/Scenes/Route_Solana_TempleChutes.unity";
        private const string KoraRoutePath = RootDir + "/Scenes/Route_Kora_EmeraldCanopy.unity";
        private const string VexaRoutePath = RootDir + "/Scenes/Route_Vexa_SunkenMonolith.unity";
        private const string LumiRoutePath = RootDir + "/Scenes/Route_Lumi_SpireAscent.unity";

        private const string LivingRootName = "Section2_LivingWorld";

        private struct LivingAssets
        {
            public Mesh SubdividedClothMesh;
            public Mesh WaterfallSheetMesh;
            public Mesh BirdWingMesh;
            public Material CloudMat;
            public Material CloudMatAbyss;
            public Material WaterfallSolanaMat;
            public Material WaterfallKoraMat;
            public Material WaterfallVexaMat;
            public Material VineMat;
            public Material RidgeSolanaMat;
            public Material RidgeKoraMat;
            public Material RidgeVexaMat;
            public Material RidgeLumiMat;
            public Material BirdMat;
            public Material BannerSolanaMat;
            public Material BannerKoraMat;
            public Material BannerVexaMat;
            public Material BannerLumiMat;
            public Material MistParticleMat;
            public Material MoteParticleMat;
            public Material HubStoneMat;
            public Material HubGoldMat;
            public Material AbyssStoneMat;
            public Material AbyssGlowMat;
            public Material CanopyBarkMat;
            public Material SpireStoneMat;
            public GameObject DoorArch;
            public GameObject[] StoneWalls;
            public GameObject[] Stones;
            public GameObject[] LongStones;
            public GameObject[] Trees;
            public GameObject[] Bushes;
        }

        [MenuItem("Jungle Momentum/Section 2/Build Living World Architecture & Ambient Motion")]
        public static void RunMenu() => BuildAllLivingWorlds();

        [CliCommand("build-section2-livingworld", "Build 3-layer Living World Architecture, grounded supports, 3 reveal transitions per route, waterfalls, drifting clouds, swaying vines/banners/foliage, circling birds, and ambient particles across all 4 routes (+ Hub sky/wind motion) with 0 colliders and 0 AudioSources", MainThreadRequired = true)]
        public static string BuildAllLivingWorlds()
        {
            EnsureFolder(LivingMatsDir);
            EnsureFolder(MeshDir);

            LivingAssets assets = BuildOrLoadAssets();
            var sb = new System.Text.StringBuilder();

            sb.AppendLine(BuildRouteLivingWorld(SolanaRoutePath, "solana", waterY: -36f, assets));
            sb.AppendLine(BuildRouteLivingWorld(KoraRoutePath, "kora", waterY: -26f, assets));
            sb.AppendLine(BuildRouteLivingWorld(VexaRoutePath, "vexa", waterY: -34f, assets));
            sb.AppendLine(BuildRouteLivingWorld(LumiRoutePath, "lumi", waterY: -22f, assets));
            sb.AppendLine(AddHubSkyAndFoliageMotion(assets));

            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string report = "=== SECTION 2: LIVING WORLD ARCHITECTURE & AMBIENT MOTION COMPLETE ===\n" + sb;
            Debug.Log(report);
            return report;
        }

        // =========================================================================
        // ROUTE LIVING WORLD BUILDER (ZERO COLLIDERS, ZERO PLAYABLE LANE CLUTTER)
        // =========================================================================

        private static string BuildRouteLivingWorld(string scenePath, string biome, float waterY, LivingAssets a)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            string sceneName = System.IO.Path.GetFileNameWithoutExtension(scenePath);

            var prov = UnityEngine.Object.FindAnyObjectByType<ArenaGeometryProvider>();
            if (prov == null || prov.Geometry == null)
                throw new InvalidOperationException($"Missing ArenaGeometryProvider in {sceneName}");

            // Remove prior Section2_LivingWorld root for clean idempotency
            GameObject existing = GameObject.Find(LivingRootName);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);

            var rootGo = new GameObject(LivingRootName);
            Transform root = rootGo.transform;

            var clouds = new List<LivingWorldAnimator.CloudEntry>();
            var foliage = new List<LivingWorldAnimator.FoliageEntry>();
            var birds = new List<LivingWorldAnimator.GliderBirdEntry>();

            List<ArenaBox> boxes = prov.Geometry.Boxes;
            List<ArenaRamp> ramps = prov.Geometry.Ramps;

            float minZ = float.MaxValue;
            float maxZ = float.MinValue;
            float startY = 0f;
            float endY = 0f;
            for (int i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].MinZ < minZ) { minZ = boxes[i].MinZ; startY = boxes[i].MaxY; }
                if (boxes[i].MaxZ > maxZ) { maxZ = boxes[i].MaxZ; endY = boxes[i].MaxY; }
            }
            if (minZ > maxZ) { minZ = 0f; maxZ = 1000f; }

            // Helper: sample approximate deck height at Z from nearest walkable box
            float SampleTrackY(float z)
            {
                float bestDist = float.MaxValue;
                float bestY = Mathf.Lerp(startY, endY, Mathf.Clamp01((z - minZ) / Mathf.Max(1f, maxZ - minZ)));
                for (int i = 0; i < boxes.Count; i++)
                {
                    ArenaBox b = boxes[i];
                    if (b.WallRunnable) continue;
                    float cz = 0.5f * (b.MinZ + b.MaxZ);
                    float d = Mathf.Abs(cz - z);
                    if (d < bestDist) { bestDist = d; bestY = b.MaxY; }
                }
                return bestY;
            }

            Material supportMat = biome switch
            {
                "kora" => a.CanopyBarkMat != null ? a.CanopyBarkMat : a.HubStoneMat,
                "vexa" => a.AbyssStoneMat != null ? a.AbyssStoneMat : a.HubStoneMat,
                "lumi" => a.SpireStoneMat != null ? a.SpireStoneMat : a.HubStoneMat,
                _ => a.HubStoneMat
            };
            Material trimMat = biome switch
            {
                "vexa" => a.AbyssGlowMat != null ? a.AbyssGlowMat : a.HubGoldMat,
                _ => a.HubGoldMat
            };
            Material bannerMat = biome switch
            {
                "kora" => a.BannerKoraMat,
                "vexa" => a.BannerVexaMat,
                "lumi" => a.BannerLumiMat,
                _ => a.BannerSolanaMat
            };
            Material ridgeMat = biome switch
            {
                "kora" => a.RidgeKoraMat,
                "vexa" => a.RidgeVexaMat,
                "lumi" => a.RidgeLumiMat,
                _ => a.RidgeSolanaMat
            };

            // ---------------------------------------------------------------------
            // 1. NEAR LAYER: STRUCTURAL GROUNDING SUPPORTS (STRICTLY BELOW SLABS!)
            // ---------------------------------------------------------------------
            Transform nearParent = new GameObject("Near_StructuralSupports").transform;
            nearParent.SetParent(root, false);
            int supportsBuilt = BuildNearStructuralSupports(nearParent, boxes, ramps, biome, waterY, supportMat, trimMat, a);

            // ---------------------------------------------------------------------
            // 2. SCALE-CONTRAST CINEMATIC REVEAL BEATS (3 PER ROUTE — WIDE CLEARANCE!)
            // ---------------------------------------------------------------------
            Transform beatsParent = new GameObject("ScaleContrast_RevealBeats").transform;
            beatsParent.SetParent(root, false);
            float[] beatFractions = { 0.16f, 0.48f, 0.78f };
            for (int bIdx = 0; bIdx < beatFractions.Length; bIdx++)
            {
                float bz = Mathf.Lerp(minZ + 60f, maxZ - 110f, beatFractions[bIdx]);
                float by = SampleTrackY(bz);
                BuildScaleContrastRevealGate(beatsParent, bIdx, bz, by, waterY, biome, supportMat, trimMat, bannerMat, a, foliage);
            }

            // ---------------------------------------------------------------------
            // 3. MID-GROUND PARALLAX FRAMING (ARCHES, AQUEDUCTS, BRIDGES, TREES, BANNERS)
            // ---------------------------------------------------------------------
            Transform midParent = new GameObject("MidGround_ParallaxFraming").transform;
            midParent.SetParent(root, false);
            int midCount = BuildMidGroundBiomeStorytelling(midParent, minZ, maxZ, waterY, SampleTrackY, biome, supportMat, trimMat, bannerMat, a, foliage);

            // ---------------------------------------------------------------------
            // 4. FAR-GROUND LAYERED RIDGES, CLOUD BANKS, WATERFALLS & GLIDING BIRDS
            // ---------------------------------------------------------------------
            Transform farParent = new GameObject("FarGround_HorizonAndMotion").transform;
            farParent.SetParent(root, false);
            BuildFarGroundRidgesAndClouds(farParent, minZ, maxZ, startY, endY, waterY, biome, ridgeMat, a, clouds, birds);

            // ---------------------------------------------------------------------
            // 5. SPARSE PERIPHERAL AMBIENT PARTICLES (OUTSIDE CAMERA CENTER)
            // ---------------------------------------------------------------------
            Transform fxParent = new GameObject("Ambient_BiomeParticles").transform;
            fxParent.SetParent(root, false);
            BuildPeripheralBiomeParticles(fxParent, minZ, maxZ, SampleTrackY, biome, a);

            // Attach LivingWorldAnimator to drive drifting clouds, foliage wind-sway & gliding birds
            var animator = rootGo.AddComponent<LivingWorldAnimator>();
            animator.Configure(clouds.ToArray(), foliage.ToArray(), birds.ToArray());

            // Guarantee ZERO colliders and ZERO AudioSources inside Section2_LivingWorld
            StripAllCollidersAndAudio(rootGo);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            return $"[{sceneName}] supports={supportsBuilt}, revealBeats=3, midProps={midCount}, clouds={clouds.Count}, swayingFoliage={foliage.Count}, birds={birds.Count}";
        }

        private static int BuildNearStructuralSupports(
            Transform parent,
            List<ArenaBox> boxes,
            List<ArenaRamp> ramps,
            string biome,
            float waterY,
            Material supportMat,
            Material trimMat,
            LivingAssets a)
        {
            int count = 0;

            // Ground every walkable slab/deck directly underneath (y <= box.MinY - 0.05) down into the chasm/canopy floor!
            for (int i = 0; i < boxes.Count; i++)
            {
                ArenaBox b = boxes[i];
                if (b.WallRunnable) continue;
                float h = b.MaxY - b.MinY;
                float w = b.MaxX - b.MinX;
                float len = b.MaxZ - b.MinZ;
                // Skip overhead lintels (floating beams intentionally crossing above decks)
                if (b.Id != null && b.Id.IndexOf("Lintel", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                if (w < 3.5f || len < 5f || h > 6f) continue;

                float cx = 0.5f * (b.MinX + b.MaxX);
                float cz = 0.5f * (b.MinZ + b.MaxZ);
                float topY = b.MinY + 0.10f;
                float pierBottom = waterY - 8f;
                float pierH = Mathf.Max(8f, topY - pierBottom);
                float pierMidY = pierBottom + pierH * 0.5f;

                // Architectural corbel / underside plinth directly beneath the deck
                CreateCleanBox(parent, $"Corbel_{b.Id}",
                    new Vector3(cx, b.MinY - 0.85f, cz),
                    new Vector3(w * 0.82f, 1.7f, len * 0.84f), supportMat, castShadows: false);

                if (biome == "kora")
                {
                    // Giant sweeping trunk piers & diagonal root buttresses beneath Kora's canopy decks
                    int legs = len >= 26f ? 2 : 1;
                    for (int k = 0; k < legs; k++)
                    {
                        float pz = legs == 1 ? cz : Mathf.Lerp(b.MinZ + 6f, b.MaxZ - 6f, k);
                        float trunkDiam = Mathf.Clamp(w * 0.34f, 3.2f, 6.4f);
                        CreateCleanCylinder(parent, $"RootTrunk_{b.Id}_{k}",
                            new Vector3(cx, pierMidY, pz),
                            new Vector3(trunkDiam, pierH * 0.5f, trunkDiam), supportMat);

                        // Sweeping angled root struts fanning downward from deck underside
                        for (int side = -1; side <= 1; side += 2)
                        {
                            GameObject strut = CreateCleanBox(parent, $"RootStrut_{b.Id}_{k}_{side}",
                                new Vector3(cx + side * (w * 0.34f), b.MinY - 5.5f, pz),
                                new Vector3(1.65f, 13.5f, 2.2f), supportMat, castShadows: false);
                            strut.transform.rotation = Quaternion.Euler(0f, 0f, side * -26f);
                        }
                        count++;
                    }
                }
                else if (biome == "vexa")
                {
                    // Fractured obsidian buttress piers with subtle glowing vertical energy seams
                    int legs = len >= 28f ? 2 : 1;
                    for (int k = 0; k < legs; k++)
                    {
                        float pz = legs == 1 ? cz : Mathf.Lerp(b.MinZ + 6f, b.MaxZ - 6f, k);
                        float pw = Mathf.Clamp(w * 0.42f, 3.8f, 7.2f);
                        CreateCleanBox(parent, $"AbyssPier_{b.Id}_{k}",
                            new Vector3(cx, pierMidY, pz),
                            new Vector3(pw, pierH, pw * 0.85f), supportMat, castShadows: false);
                        // Glowing fracture seam facing outward on left & right flanks of pier
                        if (k == 0 && i % 2 == 0)
                        {
                            CreateCleanBox(parent, $"AbyssPierSeam_{b.Id}",
                                new Vector3(cx, b.MinY - 11f, pz),
                                new Vector3(pw + 0.35f, 18f, 0.45f), trimMat, castShadows: false);
                        }
                        count++;
                    }
                }
                else if (biome == "lumi")
                {
                    // Winding vertical spire tower piers + draped hanging emerald vine strips below perches
                    float pw = Mathf.Clamp(w * 0.56f, 4.2f, 8.2f);
                    CreateCleanBox(parent, $"SpirePier_{b.Id}",
                        new Vector3(cx, pierMidY, cz),
                        new Vector3(pw, pierH, Mathf.Clamp(len * 0.55f, 4.5f, 12f)), supportMat, castShadows: false);
                    // Hanging vine strips draped strictly beneath the left/right deck edges
                    if (i % 2 == 0 && a.SubdividedClothMesh != null)
                    {
                        for (int side = -1; side <= 1; side += 2)
                        {
                            CreateHangingRibbon(parent, $"SpireEdgeVine_{b.Id}_{side}",
                                new Vector3(cx + side * (w * 0.48f + 0.15f), b.MinY - 0.1f, cz),
                                Quaternion.Euler(0f, side > 0 ? 90f : -90f, 0f),
                                new Vector3(1.1f, 8.5f + (i % 3) * 3.5f, 1f), a.SubdividedClothMesh, a.VineMat);
                        }
                    }
                    count++;
                }
                else // solana
                {
                    // Stepped Mayan temple aqueduct piers + corbel arches grounding every terrace & basin
                    int legs = len >= 26f ? 2 : 1;
                    for (int k = 0; k < legs; k++)
                    {
                        float pz = legs == 1 ? cz : Mathf.Lerp(b.MinZ + 6f, b.MaxZ - 6f, k);
                        float pw = Mathf.Clamp(w * 0.46f, 4.0f, 7.6f);
                        CreateCleanBox(parent, $"TemplePier_{b.Id}_{k}",
                            new Vector3(cx, pierMidY, pz),
                            new Vector3(pw, pierH, 5.2f), supportMat, castShadows: false);
                        // Stepped temple collar directly below deck
                        CreateCleanBox(parent, $"TemplePierCap_{b.Id}_{k}",
                            new Vector3(cx, b.MinY - 2.2f, pz),
                            new Vector3(pw + 2.4f, 2.2f, 6.8f), trimMat, castShadows: false);
                        count++;
                    }
                }
            }

            // Ground long chutes/ramps with central underside aqueduct/root piers
            for (int i = 0; i < ramps.Count; i++)
            {
                ArenaRamp r = ramps[i];
                float len = r.MaxZ - r.MinZ;
                float w = r.MaxX - r.MinX;
                if (len < 16f || w < 5f) continue;

                float cx = 0.5f * (r.MinX + r.MaxX);
                float cz = 0.5f * (r.MinZ + r.MaxZ);
                float midY = 0.5f * (r.BaseY + r.TopY) - 1.4f;
                float pierBottom = waterY - 8f;
                float pierH = Mathf.Max(8f, midY - pierBottom);
                CreateCleanBox(parent, $"RampSupport_{r.Id}",
                    new Vector3(cx, pierBottom + pierH * 0.5f, cz),
                    new Vector3(Mathf.Clamp(w * 0.44f, 3.8f, 6.6f), pierH, 5.6f), supportMat, castShadows: false);
                count++;
            }

            return count;
        }

        private static void BuildScaleContrastRevealGate(
            Transform parent,
            int beatIndex,
            float z,
            float trackY,
            float waterY,
            string biome,
            Material supportMat,
            Material trimMat,
            Material bannerMat,
            LivingAssets a,
            List<LivingWorldAnimator.FoliageEntry> foliage)
        {
            var gateGo = new GameObject($"RevealGate_{beatIndex + 1}");
            gateGo.transform.SetParent(parent, false);
            gateGo.transform.position = new Vector3(0f, trackY, z);

            // Wide unobstructed inner clearance: inner edge at X = ±14.5 m (29 m clear lane!), beam height at Y = +21 m!
            // Creates dramatic peripheral scale compression before opening onto the sweeping vista beyond.
            float colBottom = waterY - trackY - 10f;
            float colTop = 26f;
            float colH = colTop - colBottom;
            float colMidY = colBottom + colH * 0.5f;

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 19.5f;
                // Monumental stepped flanking canyon/gate tower
                CreateCleanBox(gateGo.transform, $"GateTower_{(side > 0 ? "R" : "L")}",
                    new Vector3(x, colMidY, 0f), new Vector3(8.5f, colH, 10.5f), supportMat, castShadows: false, localSpace: true);
                // Stepped outer cliff wing framing the reveal
                CreateCleanBox(gateGo.transform, $"GateWing_{(side > 0 ? "R" : "L")}",
                    new Vector3(side * 31f, colMidY - 4f, -3f), new Vector3(16f, colH * 0.85f, 14f), supportMat, castShadows: false, localSpace: true);
                // Carved crown capital
                CreateCleanBox(gateGo.transform, $"GateCrown_{(side > 0 ? "R" : "L")}",
                    new Vector3(x, colTop + 1.5f, 0f), new Vector3(10.5f, 3.0f, 12.2f), trimMat, castShadows: false, localSpace: true);

                // Wind-swaying hanging cloth banner suspended from the outer-side arch corbel (completely outside lane!)
                if (a.SubdividedClothMesh != null && bannerMat != null)
                {
                    CreateHangingRibbon(gateGo.transform, $"RevealBanner_{(side > 0 ? "R" : "L")}",
                        new Vector3(side * 14.8f, 19.5f, -3.5f),
                        Quaternion.identity,
                        new Vector3(2.4f, 9.5f, 1f), a.SubdividedClothMesh, bannerMat, localSpace: true);
                }

                // Lush wind-swaying tree crowning the top of the gate tower
                if (a.Trees != null && a.Trees.Length > 0 && biome != "vexa")
                {
                    GameObject tree = PlaceCleanPrefab(a.Trees[(beatIndex + (side > 0 ? 1 : 0)) % a.Trees.Length],
                        gateGo.transform,
                        gateGo.transform.TransformPoint(new Vector3(side * 21f, colTop + 2.6f, 0f)),
                        Quaternion.Euler(0f, beatIndex * 73f + side * 25f, 0f),
                        Vector3.one * 2.15f);
                    RegisterFoliage(foliage, tree, 2.2f, 1.35f, beatIndex * 1.7f + side);
                }
            }

            // High sculpted lintel bridge spanning high above the lane (Y = +22.5 m -> zero obstruction!)
            CreateCleanBox(gateGo.transform, "GateOverheadSpan",
                new Vector3(0f, 22.8f, 0f), new Vector3(44f, 4.2f, 7.2f), supportMat, castShadows: false, localSpace: true);
            CreateCleanBox(gateGo.transform, "GateOverheadTrim",
                new Vector3(0f, 20.5f, -3.65f), new Vector3(36f, 0.75f, 0.45f), trimMat, castShadows: false, localSpace: true);

            // Draped emerald vines hanging softly from the outer corners of the high lintel (outside X = ±12m!)
            if (a.SubdividedClothMesh != null && (biome == "solana" || biome == "lumi" || biome == "kora"))
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    CreateHangingRibbon(gateGo.transform, $"GateVine_{(side > 0 ? "R" : "L")}",
                        new Vector3(side * 12.6f, 20.8f, -3.8f),
                        Quaternion.identity,
                        new Vector3(1.4f, 6.2f, 1f), a.SubdividedClothMesh, a.VineMat, localSpace: true);
                }
            }
        }

        private static int BuildMidGroundBiomeStorytelling(
            Transform parent,
            float minZ,
            float maxZ,
            float waterY,
            Func<float, float> sampleTrackY,
            string biome,
            Material supportMat,
            Material trimMat,
            Material bannerMat,
            LivingAssets a,
            List<LivingWorldAnimator.FoliageEntry> foliage)
        {
            int count = 0;
            int segments = 12;

            for (int i = 0; i < segments; i++)
            {
                float t = (i + 0.35f) / segments;
                float z = Mathf.Lerp(minZ + 35f, maxZ - 55f, t);
                float trackY = sampleTrackY(z);

                for (int side = -1; side <= 1; side += 2)
                {
                    // Keep mid-ground framing cleanly at X = ±24..±46 m (zero playable lane intrusion!)
                    float lat = 26f + ((i * 17 + (side > 0 ? 7 : 0)) % 4) * 6.5f;
                    float x = side * lat;

                    if (biome == "solana")
                    {
                        // Sun-drenched flanking Mayan aqueduct arches + active cascading waterfalls!
                        float aqTopY = trackY + 6f + (i % 3) * 5f;
                        float aqH = Mathf.Max(20f, aqTopY - waterY + 8f);
                        CreateCleanBox(parent, $"AqueductPier_{i}_{side}",
                            new Vector3(x, waterY - 8f + aqH * 0.5f, z),
                            new Vector3(6.2f, aqH, 7.2f), supportMat, castShadows: false);
                        // Extending aqueduct channel arm & broken bridge lip
                        CreateCleanBox(parent, $"AqueductDeck_{i}_{side}",
                            new Vector3(x + side * 6f, aqTopY, z),
                            new Vector3(18f, 3.2f, 6.2f), supportMat, castShadows: false);
                        CreateCleanBox(parent, $"AqueductTrim_{i}_{side}",
                            new Vector3(x, aqTopY + 1.8f, z),
                            new Vector3(7.4f, 0.9f, 7.8f), trimMat, castShadows: false);

                        // Active cascading waterfall plunging off every other aqueduct into the turquoise pool below!
                        if ((i % 2 == 0 && side == -1) || (i % 2 == 1 && side == 1))
                        {
                            float fallH = Mathf.Max(18f, aqTopY - waterY + 2f);
                            CreateWaterfallCascade(parent, $"SolanaWaterfall_{i}_{side}",
                                new Vector3(x - side * 3.4f, waterY + fallH * 0.5f, z),
                                Quaternion.Euler(0f, side > 0 ? -90f : 90f, 0f),
                                width: 6.2f, height: fallH,
                                a.WaterfallSheetMesh, a.WaterfallSolanaMat, a.MistParticleMat,
                                mistPos: new Vector3(x - side * 3.8f, waterY + 1.5f, z));
                        }

                        // Lush cliffside tree crowning alternating aqueducts
                        if (i % 2 == 0 && a.Trees.Length > 0)
                        {
                            GameObject tree = PlaceCleanPrefab(a.Trees[i % a.Trees.Length], parent,
                                new Vector3(x + side * 8f, aqTopY + 1.4f, z + 2f),
                                Quaternion.Euler(0f, i * 51f, 0f), Vector3.one * 2.2f);
                            RegisterFoliage(foliage, tree, 2.4f, 1.45f, i * 0.9f + side);
                        }
                        count++;
                    }
                    else if (biome == "kora")
                    {
                        // Giant ancient emergent rainforest tree trunks & sweeping canopy branches + fluttering cyan banners!
                        float crownY = trackY + 10f + (i % 3) * 8f;
                        float trunkH = Mathf.Max(28f, crownY - waterY + 12f);
                        CreateCleanCylinder(parent, $"GiantCanopyTrunk_{i}_{side}",
                            new Vector3(x + side * 6f, waterY - 10f + trunkH * 0.5f, z),
                            new Vector3(5.8f, trunkH * 0.5f, 5.8f), supportMat);

                        if (a.Trees.Length > 0)
                        {
                            GameObject giantTree = PlaceCleanPrefab(a.Trees[(i + (side > 0 ? 1 : 0)) % a.Trees.Length], parent,
                                new Vector3(x + side * 6f, crownY - 6f, z),
                                Quaternion.Euler(0f, i * 67f, 0f), Vector3.one * 3.4f);
                            RegisterFoliage(foliage, giantTree, 2.6f, 1.25f, i * 1.1f + side);
                        }

                        // Sweeping side bough arm + fluttering cyan route marker banner
                        if (i % 2 == 0)
                        {
                            GameObject bough = CreateCleanBox(parent, $"CanopyBough_{i}_{side}",
                                new Vector3(x - side * 4f, trackY + 8.5f, z),
                                new Vector3(14f, 2.2f, 2.6f), supportMat, castShadows: false);
                            bough.transform.rotation = Quaternion.Euler(0f, 0f, side * 12f);

                            if (a.SubdividedClothMesh != null)
                            {
                                CreateHangingRibbon(parent, $"CanopyBanner_{i}_{side}",
                                    new Vector3(x - side * 9.5f, trackY + 7.2f, z),
                                    Quaternion.Euler(0f, side > 0 ? -15f : 15f, 0f),
                                    new Vector3(1.8f, 6.8f, 1f), a.SubdividedClothMesh, bannerMat);
                            }
                        }
                        count++;
                    }
                    else if (biome == "vexa")
                    {
                        // Fractured subterranean obsidian ruin walls, shattered side bridges & rising abyss mist!
                        float wallTopY = trackY + 14f + (i % 3) * 12f;
                        float wallH = Mathf.Max(34f, wallTopY - waterY + 14f);
                        GameObject slab = CreateCleanBox(parent, $"FracturedWall_{i}_{side}",
                            new Vector3(x + side * 4f, waterY - 12f + wallH * 0.5f, z),
                            new Vector3(8.5f, wallH, 11.5f), supportMat, castShadows: false);
                        slab.transform.rotation = Quaternion.Euler(0f, side * 8f, side * ((i % 2 == 0) ? -4f : 5f));

                        // Broken subterranean bridge span jutting partway into the abyss
                        if (i % 3 == 0)
                        {
                            CreateCleanBox(parent, $"BrokenAbyssBridge_{i}_{side}",
                                new Vector3(x - side * 5f, trackY - 6f, z + 10f),
                                new Vector3(16f, 2.8f, 6.4f), supportMat, castShadows: false);
                            if (a.SubdividedClothMesh != null)
                            {
                                CreateHangingRibbon(parent, $"AbyssBanner_{i}_{side}",
                                    new Vector3(x - side * 10.5f, trackY + 12f, z),
                                    Quaternion.identity,
                                    new Vector3(2.0f, 8.8f, 1f), a.SubdividedClothMesh, bannerMat);
                            }
                        }
                        // Occasional subterranean waterfall sheet plunging down deep cliff walls
                        if (i % 4 == 2 && side == 1)
                        {
                            float fallH = Mathf.Max(26f, wallTopY - waterY);
                            CreateWaterfallCascade(parent, $"AbyssCascade_{i}",
                                new Vector3(x - 1.5f, waterY + fallH * 0.5f, z),
                                Quaternion.Euler(0f, -90f, 0f),
                                width: 5.2f, height: fallH,
                                a.WaterfallSheetMesh, a.WaterfallVexaMat, a.MistParticleMat,
                                mistPos: new Vector3(x - 2.0f, waterY + 2f, z));
                        }
                        count++;
                    }
                    else // lumi
                    {
                        // Winding vertical cliffside ruin tower ribs wrapped in swaying emerald vines & sunlit sky arches!
                        float towerTopY = trackY + 16f + (i % 3) * 10f;
                        float towerH = Mathf.Max(30f, towerTopY - waterY + 10f);
                        CreateCleanBox(parent, $"VineSpireTower_{i}_{side}",
                            new Vector3(x + side * 2f, waterY - 8f + towerH * 0.5f, z),
                            new Vector3(7.4f, towerH, 8.2f), supportMat, castShadows: false);
                        CreateCleanBox(parent, $"VineSpireBand_{i}_{side}",
                            new Vector3(x + side * 2f, trackY + 3f, z),
                            new Vector3(8.8f, 1.4f, 9.6f), trimMat, castShadows: false);

                        // Long lush wind-swaying vine curtains draped down the vertical towers
                        if (a.SubdividedClothMesh != null)
                        {
                            CreateHangingRibbon(parent, $"TowerVine_{i}_{side}",
                                new Vector3(x - side * 2.0f, towerTopY - 2f, z),
                                Quaternion.Euler(0f, side > 0 ? 90f : -90f, 0f),
                                new Vector3(2.2f, 14f + (i % 3) * 4f, 1f), a.SubdividedClothMesh, a.VineMat);
                        }
                        // Fluttering acid-lime pennant & perched treetop
                        if (i % 2 == 1 && a.Trees.Length > 0)
                        {
                            GameObject tree = PlaceCleanPrefab(a.Trees[i % a.Trees.Length], parent,
                                new Vector3(x + side * 2f, towerTopY, z),
                                Quaternion.Euler(0f, i * 43f, 0f), Vector3.one * 1.95f);
                            RegisterFoliage(foliage, tree, 2.5f, 1.55f, i * 0.8f + side);

                            if (a.SubdividedClothMesh != null)
                            {
                                CreateHangingRibbon(parent, $"SpireBanner_{i}_{side}",
                                    new Vector3(x - side * 2.5f, trackY + 10f, z + 3.5f),
                                    Quaternion.identity,
                                    new Vector3(1.6f, 6.2f, 1f), a.SubdividedClothMesh, bannerMat);
                            }
                        }
                        count++;
                    }
                }
            }

            return count;
        }

        private static void BuildFarGroundRidgesAndClouds(
            Transform parent,
            float minZ,
            float maxZ,
            float startY,
            float endY,
            float waterY,
            string biome,
            Material ridgeMat,
            LivingAssets a,
            List<LivingWorldAnimator.CloudEntry> clouds,
            List<LivingWorldAnimator.GliderBirdEntry> birds)
        {
            float midZ = 0.5f * (minZ + maxZ);
            float avgY = 0.5f * (startY + endY);

            // 1. Layered Distant Mountain / Cliff Ridges receding gracefully into atmospheric distance fog (X = ±320..±540 m)
            for (int r = 0; r < 10; r++)
            {
                float tz = (float)r / 9f;
                float rz = Mathf.Lerp(minZ - 180f, maxZ + 460f, tz);
                for (int side = -1; side <= 1; side += 2)
                {
                    float dist = 340f + (r % 3) * 95f;
                    float peakH = 165f + ((r * 29 + (side > 0 ? 11 : 0)) % 4) * 48f;
                    float width = 160f + (r % 3) * 55f;
                    // Stepped wide mountain base + upper plateau silhouette (soft distant horizon scale, never close blocks!)
                    GameObject baseRidge = CreateCleanBox(parent, $"FarRidgeBase_{r}_{side}",
                        new Vector3(side * dist, waterY + peakH * 0.30f, rz),
                        new Vector3(width * 1.45f, peakH * 0.65f, width * 1.65f), ridgeMat, castShadows: false);
                    baseRidge.transform.rotation = Quaternion.Euler(0f, side * (22f + (r % 4) * 12f), 0f);

                    GameObject upperPeak = CreateCleanBox(parent, $"FarRidgePeak_{r}_{side}",
                        new Vector3(side * (dist + 26f), waterY + peakH * 0.72f, rz + 18f),
                        new Vector3(width * 0.78f, peakH * 0.56f, width * 0.92f), ridgeMat, castShadows: false);
                    upperPeak.transform.rotation = Quaternion.Euler(0f, side * (36f + (r % 3) * 15f), 0f);
                }
            }

            // 2. Slow-Drifting Stylized 3D Cloud Banks strictly HIGH ABOVE or FAR BELOW playable lanes (zero lane crossing!)
            Material cloudMat = biome == "vexa" ? a.CloudMatAbyss : a.CloudMat;
            float maxTrackY = Mathf.Max(startY, endY);
            int cloudCount = biome == "lumi" ? 16 : 12;
            for (int c = 0; c < cloudCount; c++)
            {
                float tc = (float)c / Mathf.Max(1, cloudCount - 1);
                float cz = Mathf.Lerp(minZ - 60f, maxZ + 320f, tc);
                float side = (c % 2 == 0) ? -1f : 1f;
                float cx;
                float cy;
                float driftSpan;

                if (biome == "lumi" && c % 2 == 0)
                {
                    // Lush sunlit cloud sea layers drifting cleanly BELOW and OUTSIDE Lumi's Spire climb!
                    float localTrackY = Mathf.Lerp(startY, endY, tc);
                    cy = Mathf.Min(localTrackY - 26f, startY - 8f + tc * 65f);
                    cx = side * (115f + (c % 3) * 42f);
                    driftSpan = 42f; // Never enters |X| < 60m!
                }
                else
                {
                    // High sunlit sky clouds soaring well above the highest peak
                    cy = maxTrackY + 62f + (c % 4) * 24f;
                    cx = side * (120f + (c % 4) * 65f);
                    driftSpan = 120f;
                }

                GameObject cluster = BuildStylizedCloudCluster(parent, $"DriftingCloud_{c}", new Vector3(cx, cy, cz),
                    scale: 16f + (c % 3) * 9f, cloudMat);
                clouds.Add(new LivingWorldAnimator.CloudEntry
                {
                    Target = cluster.transform,
                    Origin = cluster.transform.position,
                    DriftSpeed = 2.4f + (c % 4) * 0.8f,
                    DriftSpan = driftSpan,
                    BobAmp = 1.2f + (c % 3) * 0.5f,
                    Phase = (c * 0.27f) % 1f
                });
            }

            // 3. Circling Distant Stylized Gliding Birds (prominent on Lumi's airy Spire, subtle high vistas on Solana/Kora)
            int birdCount = biome == "lumi" ? 10 : (biome == "vexa" ? 0 : 4);
            for (int b = 0; b < birdCount; b++)
            {
                float tb = (float)b / Mathf.Max(1, birdCount);
                float orbitZ = Mathf.Lerp(minZ + 120f, maxZ - 60f, tb);
                float orbitY = biome == "lumi"
                    ? Mathf.Lerp(startY + 26f, endY + 28f, tb)
                    : avgY + 38f + (b % 3) * 12f;
                float orbitX = ((b % 2 == 0) ? -1f : 1f) * (36f + (b % 3) * 18f);

                BuildGliderBird(parent, $"GlidingBird_{b}", new Vector3(orbitX, orbitY, orbitZ),
                    radius: 26f + (b % 4) * 12f,
                    angSpeed: (b % 2 == 0 ? 1f : -1f) * (0.34f + (b % 3) * 0.08f),
                    phase: b * 1.15f,
                    a.BirdWingMesh, a.BirdMat, birds);
            }
        }

        private static void BuildPeripheralBiomeParticles(
            Transform parent,
            float minZ,
            float maxZ,
            Func<float, float> sampleTrackY,
            string biome,
            LivingAssets a)
        {
            // Place sparse, soft ambient particle emitters strictly on the outer flanks (X = ±16..±24 m)
            // so particles drift gently through the sunlit periphery without ever obscuring the center camera!
            int stations = 5;
            Color particleCol = biome switch
            {
                "solana" => new Color(1.00f, 0.88f, 0.44f, 0.52f), // Sunlit golden leaves/motes
                "kora" => new Color(0.95f, 1.00f, 0.62f, 0.48f),   // Warm sunlit canopy pollen
                "vexa" => new Color(0.28f, 0.94f, 1.00f, 0.56f),   // Bioluminescent turquoise abyss spores
                _ => new Color(0.88f, 1.00f, 0.72f, 0.50f)         // Airy sunlit updraft motes
            };
            Color secondaryCol = biome == "vexa"
                ? new Color(1.00f, 0.36f, 0.72f, 0.48f)
                : new Color(1.00f, 0.98f, 0.86f, 0.42f);

            for (int i = 0; i < stations; i++)
            {
                float t = (i + 0.5f) / stations;
                float z = Mathf.Lerp(minZ + 60f, maxZ - 60f, t);
                float y = sampleTrackY(z) + (biome == "vexa" ? -4f : 5f);
                float side = (i % 2 == 0) ? -1f : 1f;

                var go = new GameObject($"BiomeAmbientParticles_{i}");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(side * 20f, y, z);

                var ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.prewarm = true;
                main.loop = true;
                main.maxParticles = 45;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 9.0f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
                main.startSize = biome == "vexa"
                    ? new ParticleSystem.MinMaxCurve(0.22f, 0.55f)
                    : new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
                main.startColor = new ParticleSystem.MinMaxGradient(particleCol, secondaryCol);
                main.gravityModifier = (biome == "vexa" || biome == "lumi") ? -0.05f : 0.02f;

                var em = ps.emission;
                em.rateOverTime = 5.5f;

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(18f, 16f, 70f);

                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.x = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
                vel.y = (biome == "vexa" || biome == "lumi")
                    ? new ParticleSystem.MinMaxCurve(0.8f, 2.2f)
                    : new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

                var colLife = ps.colorOverLifetime;
                colLife.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) });
                colLife.color = grad;

                var rend = ps.GetComponent<ParticleSystemRenderer>();
                rend.sharedMaterial = a.MoteParticleMat;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }

            // Vexa Abyss extra rising mist plumes below the chasm
            if (biome == "vexa")
            {
                for (int m = 0; m < 4; m++)
                {
                    float z = Mathf.Lerp(minZ + 120f, maxZ - 120f, (m + 0.5f) / 4f);
                    SpawnWaterfallMistEmitter(parent, $"AbyssMistPlume_{m}",
                        new Vector3((m % 2 == 0 ? -24f : 24f), -26f, z),
                        a.MistParticleMat, new Color(0.24f, 0.76f, 0.92f, 0.22f), scale: 16f);
                }
            }
        }

        private static string AddHubSkyAndFoliageMotion(LivingAssets a)
        {
            EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);
            GameObject existing = GameObject.Find(LivingRootName);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);

            var rootGo = new GameObject(LivingRootName);
            Transform root = rootGo.transform;

            var clouds = new List<LivingWorldAnimator.CloudEntry>();
            var foliage = new List<LivingWorldAnimator.FoliageEntry>();
            var birds = new List<LivingWorldAnimator.GliderBirdEntry>();

            // Drifting sunlit horizon clouds encircling the Jungle Hub sky
            for (int i = 0; i < 10; i++)
            {
                float ang = (i / 10f) * Mathf.PI * 2f;
                float dist = 210f + (i % 3) * 65f;
                Vector3 pos = new Vector3(Mathf.Cos(ang) * dist, 72f + (i % 4) * 18f, Mathf.Sin(ang) * dist);
                GameObject cl = BuildStylizedCloudCluster(root, $"HubDriftingCloud_{i}", pos, 20f + (i % 3) * 8f, a.CloudMat);
                clouds.Add(new LivingWorldAnimator.CloudEntry
                {
                    Target = cl.transform,
                    Origin = pos,
                    DriftSpeed = 2.2f + (i % 3) * 0.7f,
                    DriftSpan = 140f,
                    BobAmp = 1.2f,
                    Phase = (i * 0.19f) % 1f
                });
            }

            // 4 graceful distant birds circling high above the sunlit Sanctuary sea
            for (int b = 0; b < 4; b++)
            {
                BuildGliderBird(root, $"HubVistaBird_{b}",
                    new Vector3(0f, 52f + b * 6f, 85f),
                    radius: 54f + b * 12f,
                    angSpeed: (b % 2 == 0 ? 1f : -1f) * (0.28f + b * 0.04f),
                    phase: b * 1.5f,
                    a.BirdWingMesh, a.BirdMat, birds);
            }

            // Register existing Hub perimeter trees in Phase5_EnvironmentDressing for gentle wind sway!
            GameObject dress = GameObject.Find("Phase5_EnvironmentDressing");
            if (dress != null)
            {
                int idx = 0;
                for (int i = 0; i < dress.transform.childCount; i++)
                {
                    Transform c = dress.transform.GetChild(i);
                    if (c.name.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        c.name.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        foliage.Add(new LivingWorldAnimator.FoliageEntry
                        {
                            Target = c,
                            BaseRotation = c.localRotation,
                            SwayAngleDeg = 1.8f,
                            SwaySpeed = 1.25f + (idx % 3) * 0.2f,
                            Phase = idx * 0.9f
                        });
                        idx++;
                    }
                }
            }

            var anim = rootGo.AddComponent<LivingWorldAnimator>();
            anim.Configure(clouds.ToArray(), foliage.ToArray(), birds.ToArray());
            StripAllCollidersAndAudio(rootGo);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            return $"[JungleHub] clouds={clouds.Count}, swayingFoliage={foliage.Count}, birds={birds.Count}";
        }

        // =========================================================================
        // PROCEDURAL LIVING WORLD ASSETS, MESHES & SHADER MATERIALS
        // =========================================================================

        private static LivingAssets BuildOrLoadAssets()
        {
            Shader windSh = Shader.Find("JungleMomentum/LivingWindSwayURP");
            Shader waterFallSh = Shader.Find("JungleMomentum/StylizedWaterfallURP");
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            Shader urpPart = Shader.Find("Universal Render Pipeline/Particles/Unlit");

            if (windSh == null || waterFallSh == null)
                throw new InvalidOperationException("Missing LivingWindSwayURP or StylizedWaterfallURP shader. Recompile first.");

            var a = new LivingAssets
            {
                SubdividedClothMesh = CreateOrLoadRibbonMesh(MeshDir + "/Mesh_SwayRibbon.asset", 4, 10),
                WaterfallSheetMesh = CreateOrLoadRibbonMesh(MeshDir + "/Mesh_WaterfallSheet.asset", 6, 12),
                BirdWingMesh = CreateOrLoadBirdWingMesh(MeshDir + "/Mesh_GliderWing.asset"),

                CloudMat = CreateOrUpdateSimpleMat("Mat_Living_CloudSunlit", urpUnlit, Hex("#FAF7F0"), smoothness: 0f),
                CloudMatAbyss = CreateOrUpdateSimpleMat("Mat_Living_CloudAbyss", urpUnlit, Hex("#8E7AA8"), smoothness: 0f),
                BirdMat = CreateOrUpdateSimpleMat("Mat_Living_GliderBird", urpUnlit, Hex("#2C3B4E"), smoothness: 0f),

                RidgeSolanaMat = CreateOrUpdateSimpleMat("Mat_Living_RidgeSolana", urpLit, Hex("#6B8B8E"), smoothness: 0.06f),
                RidgeKoraMat = CreateOrUpdateSimpleMat("Mat_Living_RidgeKora", urpLit, Hex("#477D72"), smoothness: 0.06f),
                RidgeVexaMat = CreateOrUpdateSimpleMat("Mat_Living_RidgeVexa", urpLit, Hex("#2A2648"), smoothness: 0.06f),
                RidgeLumiMat = CreateOrUpdateSimpleMat("Mat_Living_RidgeLumi", urpLit, Hex("#6898B0"), smoothness: 0.06f),

                VineMat = CreateWindSwayMat("Mat_Living_VineCurtain", windSh, Hex("#2D7A44"), Hex("#1E5430"), Hex("#244A42"), 1.8f, 0.34f, 1.5f, pinTop: 1f, isBanner: 0f),
                BannerSolanaMat = CreateWindSwayMat("Mat_Living_BannerSolana", windSh, Hex("#1F2330"), Hex("#FFD046"), Hex("#4A5678"), 2.3f, 0.40f, 1.8f, pinTop: 1f, isBanner: 1f),
                BannerKoraMat = CreateWindSwayMat("Mat_Living_BannerKora", windSh, Hex("#1A423C"), Hex("#2CE8F5"), Hex("#365C6E"), 2.5f, 0.44f, 1.8f, pinTop: 1f, isBanner: 1f),
                BannerVexaMat = CreateWindSwayMat("Mat_Living_BannerVexa", windSh, Hex("#241834"), Hex("#FF3D8E"), Hex("#423062"), 2.1f, 0.36f, 1.6f, pinTop: 1f, isBanner: 1f),
                BannerLumiMat = CreateWindSwayMat("Mat_Living_BannerLumi", windSh, Hex("#1D3832"), Hex("#D0FF2B"), Hex("#38606E"), 2.8f, 0.48f, 2.0f, pinTop: 1f, isBanner: 1f),

                WaterfallSolanaMat = CreateWaterfallMat("Mat_Living_WaterfallSolana", waterFallSh, Hex("#1CE6E6"), Hex("#086C8E"), Hex("#F2FFFF"), 2.5f, 9f),
                WaterfallKoraMat = CreateWaterfallMat("Mat_Living_WaterfallKora", waterFallSh, Hex("#18E4C4"), Hex("#06607A"), Hex("#ECFFF8"), 2.2f, 8f),
                WaterfallVexaMat = CreateWaterfallMat("Mat_Living_WaterfallVexa", waterFallSh, Hex("#1CD8F0"), Hex("#142C68"), Hex("#D0F8FF"), 2.0f, 10f),

                MistParticleMat = CreateSoftParticleMat("Mat_Living_MistPuff", urpPart, RootDir + "/Art/VFX/VFX_DustPuffSoft.png"),
                MoteParticleMat = CreateSoftParticleMat("Mat_Living_AmbientMote", urpPart, RootDir + "/Art/UI/UI_Circle.png"),

                HubStoneMat = AssetDatabase.LoadAssetAtPath<Material>(HubMatsDir + "/Mat_HubStone.mat"),
                HubGoldMat = AssetDatabase.LoadAssetAtPath<Material>(HubMatsDir + "/Mat_HubGold.mat"),
                AbyssStoneMat = AssetDatabase.LoadAssetAtPath<Material>(Phase4MatsDir + "/Mat_AbyssObsidian.mat"),
                AbyssGlowMat = AssetDatabase.LoadAssetAtPath<Material>(EnvMatsDir + "/Mat_VholumeTrim_VEXA.mat"),
                CanopyBarkMat = AssetDatabase.LoadAssetAtPath<Material>(Phase4MatsDir + "/Mat_CanopyTrunk.mat"),
                SpireStoneMat = AssetDatabase.LoadAssetAtPath<Material>(Phase4MatsDir + "/Mat_SpireSlate.mat"),

                DoorArch = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/Door.prefab"),
                StoneWalls = new[]
                {
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A1_StoneWall1.prefab"),
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_StoneWall2.prefab")
                },
                Stones = new[]
                {
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone1.prefab"),
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone2.prefab")
                },
                LongStones = new[]
                {
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A3_LongStone1.prefab")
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
                }
            };

            return a;
        }

        private static GameObject CreateHangingRibbon(
            Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Mesh mesh, Material mat, bool localSpace = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (localSpace) { go.transform.localPosition = pos; go.transform.localRotation = rot; }
            else { go.transform.position = pos; go.transform.rotation = rot; }
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static void CreateWaterfallCascade(
            Transform parent, string name, Vector3 pos, Quaternion rot, float width, float height,
            Mesh sheetMesh, Material waterfallMat, Material mistMat, Vector3 mistPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            // Ribbon mesh spans y = -1..0 -> shift up by height*0.5 so center aligns cleanly!
            go.transform.position = pos + Vector3.up * (height * 0.5f);
            go.transform.localScale = new Vector3(width, height, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = sheetMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = waterfallMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            SpawnWaterfallMistEmitter(parent, name + "_Mist", mistPos, mistMat, new Color(0.92f, 0.99f, 1.0f, 0.30f), scale: width * 1.4f);
        }

        private static void SpawnWaterfallMistEmitter(Transform parent, string name, Vector3 pos, Material mistMat, Color col, float scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            main.loop = true;
            main.maxParticles = 18;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 4.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(scale * 0.65f, scale * 1.35f);
            main.startColor = col;
            main.gravityModifier = -0.06f;

            var em = ps.emission;
            em.rateOverTime = 3.2f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = scale * 0.35f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.3f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mistMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        private static GameObject BuildStylizedCloudCluster(Transform parent, string name, Vector3 pos, float scale, Material cloudMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            Vector3[] puffOffsets =
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(-0.75f, -0.14f, 0.15f),
                new Vector3(0.82f, -0.16f, -0.12f),
                new Vector3(0.22f, 0.24f, 0.20f)
            };
            Vector3[] puffScales =
            {
                new Vector3(1.6f, 0.62f, 1.1f),
                new Vector3(1.15f, 0.48f, 0.90f),
                new Vector3(1.20f, 0.46f, 0.88f),
                new Vector3(0.95f, 0.50f, 0.78f)
            };

            for (int i = 0; i < puffOffsets.Length; i++)
            {
                GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                s.name = $"Puff_{i}";
                s.transform.SetParent(root.transform, false);
                s.transform.localPosition = puffOffsets[i] * scale;
                s.transform.localScale = puffScales[i] * scale;
                UnityEngine.Object.DestroyImmediate(s.GetComponent<Collider>());
                var mr = s.GetComponent<Renderer>();
                mr.sharedMaterial = cloudMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            return root;
        }

        private static void BuildGliderBird(
            Transform parent, string name, Vector3 center, float radius, float angSpeed, float phase,
            Mesh wingMesh, Material birdMat, List<LivingWorldAnimator.GliderBirdEntry> birds)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = center + Vector3.right * radius;

            Transform lw = CreateWingHalf(root.transform, "LeftWing", -1f, wingMesh, birdMat);
            Transform rw = CreateWingHalf(root.transform, "RightWing", 1f, wingMesh, birdMat);

            birds.Add(new LivingWorldAnimator.GliderBirdEntry
            {
                Root = root.transform,
                LeftWing = lw,
                RightWing = rw,
                OrbitCenter = center,
                OrbitRadius = radius,
                AngularSpeed = angSpeed,
                VerticalAmp = 3.2f,
                FlapSpeed = 4.6f,
                Phase = phase
            });
        }

        private static Transform CreateWingHalf(Transform parent, string name, float sideSign, Mesh wingMesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = new Vector3(sideSign * 1.45f, 1f, 1.15f);
            go.AddComponent<MeshFilter>().sharedMesh = wingMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        private static Mesh CreateOrLoadRibbonMesh(string assetPath, int segsX, int segsY)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null) return existing;

            var mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(assetPath) };
            int vx = segsX + 1;
            int vy = segsY + 1;
            var verts = new Vector3[vx * vy];
            var uvs = new Vector2[vx * vy];
            var normals = new Vector3[vx * vy];
            var tris = new int[segsX * segsY * 6];

            for (int y = 0; y < vy; y++)
            {
                float v = (float)y / segsY; // 0 = bottom, 1 = top (pinned)
                for (int x = 0; x < vx; x++)
                {
                    float u = (float)x / segsX;
                    int idx = y * vx + x;
                    verts[idx] = new Vector3(u - 0.5f, v - 1.0f, 0f); // y in [-1..0], top pinned at y=0
                    uvs[idx] = new Vector2(u, v);
                    normals[idx] = Vector3.back;
                }
            }

            int ti = 0;
            for (int y = 0; y < segsY; y++)
            {
                for (int x = 0; x < segsX; x++)
                {
                    int i0 = y * vx + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + vx;
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.normals = normals;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, assetPath);
            return mesh;
        }

        private static Mesh CreateOrLoadBirdWingMesh(string assetPath)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null) return existing;

            var mesh = new Mesh { name = "GliderBirdWing" };
            mesh.vertices = new[]
            {
                new Vector3(0f, 0f, 0.45f),
                new Vector3(0f, 0f, -0.35f),
                new Vector3(1.1f, 0.08f, -0.05f),
                new Vector3(1.85f, -0.04f, -0.42f)
            };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3, 0, 1, 2, 1, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, assetPath);
            return mesh;
        }

        private static Material CreateWindSwayMat(
            string name, Shader sh, Color baseCol, Color trimCol, Color shadowTint,
            float speed, float strength, float freq, float pinTop, float isBanner)
        {
            string path = $"{LivingMatsDir}/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            m.SetColor("_BaseColor", baseCol);
            m.SetColor("_TrimColor", trimCol);
            m.SetColor("_ShadowTint", shadowTint);
            m.SetFloat("_WindSpeed", speed);
            m.SetFloat("_WindStrength", strength);
            m.SetFloat("_WindFreq", freq);
            m.SetFloat("_PinTop", pinTop);
            m.SetFloat("_StripeTrim", isBanner);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateWaterfallMat(
            string name, Shader sh, Color waterCol, Color deepCol, Color foamCol, float speed, float density)
        {
            string path = $"{LivingMatsDir}/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            waterCol.a = 0.86f;
            deepCol.a = 0.92f;
            m.SetColor("_WaterColor", waterCol);
            m.SetColor("_DeepColor", deepCol);
            m.SetColor("_FoamColor", foamCol);
            m.SetFloat("_ScrollSpeed", speed);
            m.SetFloat("_StreakDensity", density);
            m.SetFloat("_EdgeSoftness", 0.16f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateOrUpdateSimpleMat(string name, Shader sh, Color col, float smoothness)
        {
            string path = $"{LivingMatsDir}/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateSoftParticleMat(string name, Shader sh, string texPath)
        {
            string path = $"{LivingMatsDir}/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_BaseMap") && tex != null) m.SetTexture("_BaseMap", tex);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static GameObject CreateCleanBox(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool castShadows, bool localSpace = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            if (localSpace) go.transform.localPosition = pos;
            else go.transform.position = pos;
            go.transform.localScale = size;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var mr = go.GetComponent<Renderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        private static GameObject CreateCleanCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var mr = go.GetComponent<Renderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static GameObject PlaceCleanPrefab(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (prefab == null) return null;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) return null;
            inst.transform.position = pos;
            inst.transform.rotation = rot;
            inst.transform.localScale = scale;
            StripAllCollidersAndAudio(inst);
            return inst;
        }

        private static void RegisterFoliage(List<LivingWorldAnimator.FoliageEntry> list, GameObject go, float angleDeg, float speed, float phase)
        {
            if (go == null) return;
            list.Add(new LivingWorldAnimator.FoliageEntry
            {
                Target = go.transform,
                BaseRotation = go.transform.localRotation,
                SwayAngleDeg = angleDeg,
                SwaySpeed = speed,
                Phase = phase
            });
        }

        private static void StripAllCollidersAndAudio(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(c);
            foreach (AudioSource a in go.GetComponentsInChildren<AudioSource>(true))
                UnityEngine.Object.DestroyImmediate(a);
        }

        private static void EnsureFolder(string assetFolder)
        {
            string[] parts = assetFolder.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }
    }
}
