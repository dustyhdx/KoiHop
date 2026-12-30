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
    public static class Phase1Builder
    {
        private const string RootDir = "Assets/_JungleMomentum";
        private const string ProfilesDir = RootDir + "/Data/Profiles";
        private const string MaterialsDir = RootDir + "/Art/Materials/Greybox";
        private const string UiArtDir = RootDir + "/Art/UI";
        private const string ScenesDir = RootDir + "/Scenes";
        private const string ArenaScenePath = ScenesDir + "/GreyboxArena.unity";

        [MenuItem("Jungle Momentum/Phase 1/Build Profiles & Greybox Arena")]
        public static void BuildAllMenu()
        {
            BuildPhase1();
        }

        [CliCommand("build-phase1", "Create the 4 CharacterPhysicsProfile ScriptableObjects and ProBuilder grey-box test arena", MainThreadRequired = true)]
        public static string BuildPhase1()
        {
            EnsureFolders();
            Configure120HzTimestep();
            EnsureTmpEssentials();

            CharacterPhysicsProfile[] profiles = CreateCharacterProfiles();
            Sprite whiteSprite = CreateOrLoadWhiteSprite();
            MaterialPalette palette = CreateMaterials();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SetupLightingAndEnvironment();

            ArenaGeometry arenaData = new ArenaGeometry
            {
                BoundsHalfSize = 60f,
                HasFloorPlane = true,
                WallRunnableBounds = true
            };

            GameObject arenaRoot = new GameObject("GreyboxArena");
            ArenaGeometryProvider provider = arenaRoot.AddComponent<ArenaGeometryProvider>();
            BuildProBuilderArena(arenaRoot.transform, arenaData, palette);
            provider.SetArenaData(arenaData, new Vector3(0f, 0f, -40f), 0f);

            JunglePlayerController player = BuildPlayerAndCameras(provider, profiles, palette);
            BuildHudAndEventSystem(player, whiteSprite);

            EditorSceneManager.SaveScene(scene, ArenaScenePath);
            SetBuildScene(ArenaScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary =
                $"Phase 1 built successfully:\n" +
                $"- Fixed Timestep: 120 Hz ({Time.fixedDeltaTime:F6}s)\n" +
                $"- Profiles: {ProfilesDir}/Profile_{{Solana,Kora,Vexa,Lumi}}.asset\n" +
                $"- Scene: {ArenaScenePath} (Boxes={arenaData.Boxes.Count}, Ramps={arenaData.Ramps.Count}, Poles={arenaData.Poles.Count}, LaunchPads={arenaData.LaunchPads.Count})";
            Debug.Log(summary);
            return summary;
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                RootDir,
                RootDir + "/Data",
                ProfilesDir,
                RootDir + "/Art",
                RootDir + "/Art/Materials",
                MaterialsDir,
                UiArtDir,
                ScenesDir
            };

            foreach (string dir in dirs)
            {
                if (!AssetDatabase.IsValidFolder(dir))
                {
                    string parent = Path.GetDirectoryName(dir)?.Replace('\\', '/');
                    string leaf = Path.GetFileName(dir);
                    if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(leaf))
                        AssetDatabase.CreateFolder(parent, leaf);
                }
            }
        }

        private static void Configure120HzTimestep()
        {
            Time.fixedDeltaTime = KinetaPhysics.FixedTimestep;
            Object[] tmAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset");
            if (tmAssets != null && tmAssets.Length > 0)
            {
                var so = new SerializedObject(tmAssets[0]);
                var countProp = so.FindProperty("Fixed Timestep.m_Count");
                var numProp = so.FindProperty("Fixed Timestep.m_Rate.m_Numerator");
                var denProp = so.FindProperty("Fixed Timestep.m_Rate.m_Denominator");
                if (countProp != null && numProp != null && denProp != null && numProp.longValue > 0)
                {
                    // Exact 1/120 rational tick (141120000 / 120 = 1176000)
                    long num = numProp.longValue;
                    long den = Mathf.Max(1, (int)denProp.longValue);
                    countProp.longValue = (num / den) / 120L;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                else
                {
                    var floatProp = so.FindProperty("Fixed Timestep");
                    if (floatProp != null && floatProp.propertyType == SerializedPropertyType.Float)
                    {
                        floatProp.floatValue = KinetaPhysics.FixedTimestep;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }
        }

        private static void EnsureTmpEssentials()
        {
            if (!AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
            {
                TMP_PackageResourceImporter.ImportResources(true, false, false);
            }
        }

        private static CharacterPhysicsProfile[] CreateCharacterProfiles()
        {
            var solana = UpsertProfile(
                ProfilesDir + "/Profile_Solana.asset",
                "solana", "Solana", "Slide & Bounce", "Kuudere Nun",
                PhysicsDistributionType.BottomBased, "Cascading Temple Chutes",
                0.7f, 2.0f, 90f, 0.45f, 0.35f,
                Hex("#FFD000"), Hex("#1B1D24"));

            var kora = UpsertProfile(
                ProfilesDir + "/Profile_Kora.asset",
                "kora", "Kora", "Drift Sprinter", "Bakadere Half-Cow",
                PhysicsDistributionType.TopBased, "Emerald Canopy Run",
                1.9f, 0.7f, 70f, 0.28f, 0.35f,
                Hex("#00E5FF"), Hex("#202B24"));

            var vexa = UpsertProfile(
                ProfilesDir + "/Profile_Vexa.asset",
                "vexa", "Vexa", "Juggernaut", "Classic Tsundere Adventurer",
                PhysicsDistributionType.Balanced, "Sunken Monolith Abyss",
                1.8f, 1.8f, 60f, 0.35f, 0.35f,
                Hex("#FF2A85"), Hex("#221C26"));

            var lumi = UpsertProfile(
                ProfilesDir + "/Profile_Lumi.asset",
                "lumi", "Lumi", "Acrobat", "Bokuko College Tomboy",
                PhysicsDistributionType.Minimal, "Spire Vine Ascent",
                0.6f, 0.6f, 140f, 0.70f, 0.10f,
                Hex("#D4FF00"), Hex("#162922"));

            return new[] { solana, kora, vexa, lumi };
        }

        private static CharacterPhysicsProfile UpsertProfile(
            string path,
            string id,
            string displayName,
            string archetype,
            string dere,
            PhysicsDistributionType dist,
            string routeName,
            float torso,
            float glute,
            float stiffness,
            float damping,
            float feedback,
            Color accent,
            Color secondary)
        {
            var profile = AssetDatabase.LoadAssetAtPath<CharacterPhysicsProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<CharacterPhysicsProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            profile.characterId = id;
            profile.displayName = displayName;
            profile.archetypeTitle = archetype;
            profile.dereConcept = dere;
            profile.distribution = dist;
            profile.routeName = routeName;
            profile.upperTorsoMass = torso;
            profile.glutealMass = glute;
            profile.stiffness = stiffness;
            profile.dampingRatio = damping;
            profile.feedbackStrength = feedback;
            profile.accentColor = accent;
            profile.secondaryColor = secondary;

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static Sprite CreateOrLoadWhiteSprite()
        {
            string pngPath = UiArtDir + "/WhitePixel.png";
            if (!File.Exists(pngPath))
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var pixels = new Color[16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
                tex.SetPixels(pixels);
                tex.Apply();
                File.WriteAllBytes(pngPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
            }

            var importer = AssetImporter.GetAtPath(pngPath) as TextureImporter;
            if (importer != null)
            {
                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    changed = true;
                }
                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    changed = true;
                }
                if (importer.filterMode != FilterMode.Point)
                {
                    importer.filterMode = FilterMode.Point;
                    changed = true;
                }
                if (changed) importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
        }

        private struct MaterialPalette
        {
            public Material Floor;
            public Material Platform;
            public Material Perimeter;
            public Material WallRun;
            public Material Ramp;
            public Material Barrier;
            public Material Pole;
            public Material LaunchPad;
            public Material ProxyDark;
            public Material ProxyAccent;
            public Material ProxyVisor;
            public Material Shockwave;
        }

        private static MaterialPalette CreateMaterials()
        {
            return new MaterialPalette
            {
                Floor = UpsertUrpMaterial("Mat_ArenaFloor", Hex("#232934"), 0.15f, Color.black),
                Platform = UpsertUrpMaterial("Mat_ArenaPlatform", Hex("#525B6B"), 0.2f, Color.black),
                Perimeter = UpsertUrpMaterial("Mat_ArenaPerimeter", Hex("#343C4A"), 0.15f, Color.black),
                WallRun = UpsertUrpMaterial("Mat_WallRun", Hex("#00B4D8"), 0.35f, Hex("#005F73") * 0.8f),
                Ramp = UpsertUrpMaterial("Mat_SlideRamp", Hex("#F2A900"), 0.35f, Hex("#7A4D00") * 0.5f),
                Barrier = UpsertUrpMaterial("Mat_SlideBarrier", Hex("#D62849"), 0.25f, Hex("#5A0D1D") * 0.6f),
                Pole = UpsertUrpMaterial("Mat_SpeedPole", Hex("#FF2A85"), 0.6f, Hex("#FF2A85") * 1.4f),
                LaunchPad = UpsertUrpMaterial("Mat_LaunchPad", Hex("#C0FF00"), 0.5f, Hex("#96CC00") * 1.3f),
                ProxyDark = UpsertUrpMaterial("Mat_ProxyBody", Hex("#1D212B"), 0.25f, Color.black),
                ProxyAccent = UpsertUrpMaterial("Mat_ProxyAccent", Hex("#FFD000"), 0.4f, Hex("#FFD000") * 0.45f),
                ProxyVisor = UpsertUrpMaterial("Mat_ProxyVisor", Hex("#E8F7FF"), 0.7f, Hex("#80E5FF") * 1.2f),
                Shockwave = UpsertUrpMaterial("Mat_Shockwave", Hex("#FFD000"), 0.2f, Hex("#FFD000") * 2.0f)
            };
        }

        private static Material UpsertUrpMaterial(string name, Color baseColor, float smoothness, Color emission)
        {
            string path = $"{MaterialsDir}/{name}.mat";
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

        private static void SetupLightingAndEnvironment()
        {
            var sunGo = new GameObject("Directional Light");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.88f);
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.38f, 0.56f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.34f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.16f, 0.20f);
        }

        private static void BuildProBuilderArena(Transform parent, ArenaGeometry arena, MaterialPalette pal)
        {
            float half = arena.BoundsHalfSize;

            // Floor slab (top surface at y = 0)
            CreateProBuilderBoxVisualOnly(parent, "ArenaFloor", new Vector3(0f, -0.5f, 0f), new Vector3(half * 2f, 1f, half * 2f), pal.Floor);

            // Spawn Pad visual marker
            CreateProBuilderBoxVisualOnly(parent, "SpawnPad", new Vector3(0f, 0.015f, -40f), new Vector3(5f, 0.03f, 5f), pal.LaunchPad);

            // Perimeter Wall-Runnable Boundary Walls (visual + Cinemachine occlusion colliders; KinetaPhysics uses BoundsHalfSize)
            CreateProBuilderBoxVisualOnly(parent, "Perimeter_North", new Vector3(0f, 4f, half + 0.5f), new Vector3(half * 2f + 2f, 8f, 1f), pal.Perimeter);
            CreateProBuilderBoxVisualOnly(parent, "Perimeter_South", new Vector3(0f, 4f, -half - 0.5f), new Vector3(half * 2f + 2f, 8f, 1f), pal.Perimeter);
            CreateProBuilderBoxVisualOnly(parent, "Perimeter_East", new Vector3(half + 0.5f, 4f, 0f), new Vector3(1f, 8f, half * 2f + 2f), pal.Perimeter);
            CreateProBuilderBoxVisualOnly(parent, "Perimeter_West", new Vector3(-half - 0.5f, 4f, 0f), new Vector3(1f, 8f, half * 2f + 2f), pal.Perimeter);

            // 1. Low Slide Barrier straight ahead of spawn (minY = 1.15m blocks 1.8m standing, allows 0.9m slide)
            AddArenaBox(parent, arena, "LowSlideBarrier_Beam", -5f, 5f, 1.15f, 3.6f, -24f, -21f, false, pal.Barrier);
            AddArenaBox(parent, arena, "LowSlideBarrier_PillarL", -6.5f, -5f, 0f, 4.0f, -24f, -21f, false, pal.Platform);
            AddArenaBox(parent, arena, "LowSlideBarrier_PillarR", 5f, 6.5f, 0f, 4.0f, -24f, -21f, false, pal.Platform);

            // 2. West Downhill Slide Mega-Ramp & Slam-Bounce Drop Tower
            AddArenaRamp(parent, arena, "WestClimbRamp", -24f, -15f, -34f, -18f, 0f, 8f, RampRiseDir.PosZ, pal.Platform);
            AddArenaBox(parent, arena, "WestHighDeck", -24f, -15f, 0f, 8f, -18f, -8f, false, pal.Platform);
            AddArenaRamp(parent, arena, "WestDownhillChute", -24f, -15f, -8f, 16f, 0f, 8f, RampRiseDir.NegZ, pal.Ramp);
            // Adjacent 6.5m Slam-Bounce Drop Deck (falling off gives ~17 m/s impact >= 11 m/s)
            AddArenaBox(parent, arena, "SlamBounceDeck", -13f, -6f, 0f, 6.5f, -16f, -8f, false, pal.Platform);
            AddLaunchPad(parent, arena, "Pad_WestDeck", -9.5f, 0f, -26f, 2.2f, 17.5f, 0f, 3.5f, pal.LaunchPad);

            // Secondary Mid-Court Fun Ramp (east-west slope)
            AddArenaRamp(parent, arena, "CrossSlideRamp", -14f, 4f, 20f, 28f, 0f, 4.5f, RampRiseDir.NegX, pal.Ramp);
            AddArenaBox(parent, arena, "CrossSlidePlatform", -20f, -14f, 0f, 4.5f, 20f, 28f, false, pal.Platform);

            // 3. East Wall-Run Corridor (parallel wall-runnable walls + exit deck)
            AddArenaBox(parent, arena, "WallRun_Left", 11f, 12.6f, 0f, 7.5f, -16f, 22f, true, pal.WallRun);
            AddArenaBox(parent, arena, "WallRun_Right", 21.4f, 23f, 0f, 7.5f, -12f, 26f, true, pal.WallRun);
            AddArenaBox(parent, arena, "WallRun_ExitDeck", 12.6f, 23f, 0f, 4.5f, 26f, 36f, false, pal.Platform);
            AddArenaRamp(parent, arena, "WallRun_ExitRamp", 12.6f, 23f, 36f, 48f, 0f, 4.5f, RampRiseDir.NegZ, pal.Ramp);
            AddLaunchPad(parent, arena, "Pad_EastWallRun", 17f, 0f, -22f, 2.2f, 12.5f, 0f, 10f, pal.LaunchPad);

            // 4. Center-North Kinetic Speed Pole Slingshot Chain + Skywalk Deck
            AddLaunchPad(parent, arena, "Pad_CenterToPoles", 0f, 0f, -6f, 2.2f, 13.5f, 0f, 11f, pal.LaunchPad);
            AddSpeedPole(parent, arena, "Pole_01", 0f, 0f, 8f, 12f, 0.35f, pal.Pole);
            AddSpeedPole(parent, arena, "Pole_02", -3.5f, 2f, 21f, 12f, 0.35f, pal.Pole);
            AddSpeedPole(parent, arena, "Pole_03", 3.5f, 4f, 33f, 12f, 0.35f, pal.Pole);
            AddArenaBox(parent, arena, "Skywalk_Deck", -6f, 8f, 9f, 10f, 41f, 51f, false, pal.Platform);
            AddArenaBox(parent, arena, "Skywalk_SupportL", -5.5f, -4f, 0f, 9f, 42f, 50f, true, pal.WallRun);
            AddArenaBox(parent, arena, "Skywalk_SupportR", 6f, 7.5f, 0f, 9f, 42f, 50f, true, pal.WallRun);
        }

        private static void AddArenaBox(
            Transform parent,
            ArenaGeometry arena,
            string id,
            float minX, float maxX,
            float minY, float maxY,
            float minZ, float maxZ,
            bool wallRunnable,
            Material mat)
        {
            arena.Boxes.Add(new ArenaBox
            {
                Id = id,
                MinX = minX, MaxX = maxX,
                MinY = minY, MaxY = maxY,
                MinZ = minZ, MaxZ = maxZ,
                WallRunnable = wallRunnable
            });

            Vector3 center = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f);
            Vector3 size = new Vector3(maxX - minX, maxY - minY, maxZ - minZ);
            CreateProBuilderBoxVisualOnly(parent, id, center, size, mat);
        }

        private static void CreateProBuilderBoxVisualOnly(Transform parent, string name, Vector3 center, Vector3 size, Material mat)
        {
            ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.position = center;
            FinalizeProBuilderMesh(pb, mat, addCollider: true);
        }

        private static void AddArenaRamp(
            Transform parent,
            ArenaGeometry arena,
            string id,
            float minX, float maxX,
            float minZ, float maxZ,
            float baseY, float topY,
            RampRiseDir riseDir,
            Material mat)
        {
            arena.Ramps.Add(new ArenaRamp
            {
                Id = id,
                MinX = minX, MaxX = maxX,
                MinZ = minZ, MaxZ = maxZ,
                BaseY = baseY, TopY = topY,
                RiseDir = riseDir
            });

            float sizeX = maxX - minX;
            float sizeZ = maxZ - minZ;
            float rise = Mathf.Max(0.05f, topY - baseY);

            bool alongX = riseDir == RampRiseDir.PosX || riseDir == RampRiseDir.NegX;
            float width = alongX ? sizeZ : sizeX;
            float run = alongX ? sizeX : sizeZ;

            float hw = width * 0.5f;
            float hr = run * 0.5f;

            // Canonical right-triangular wedge rising along +Z from y=0 to y=rise
            var verts = new Vector3[]
            {
                new Vector3(-hw, 0f, -hr),   // 0: bottom-left-low
                new Vector3(hw, 0f, -hr),    // 1: bottom-right-low
                new Vector3(hw, 0f, hr),     // 2: bottom-right-high
                new Vector3(-hw, 0f, hr),    // 3: bottom-left-high
                new Vector3(hw, rise, hr),   // 4: top-right-high
                new Vector3(-hw, rise, hr)   // 5: top-left-high
            };

            var faces = new Face[]
            {
                new Face(new[] { 0, 5, 4, 0, 4, 1 }), // Slope (+Y, -Z)
                new Face(new[] { 3, 2, 4, 3, 4, 5 }), // Back (+Z)
                new Face(new[] { 0, 3, 5 }),          // Left (-X)
                new Face(new[] { 1, 4, 2 }),          // Right (+X)
                new Face(new[] { 0, 1, 2, 0, 2, 3 })  // Bottom (-Y)
            };

            ProBuilderMesh pb = ProBuilderMesh.Create(verts, faces);
            pb.gameObject.name = id;
            pb.transform.SetParent(parent, false);
            pb.transform.position = new Vector3((minX + maxX) * 0.5f, baseY, (minZ + maxZ) * 0.5f);

            float rotY = riseDir switch
            {
                RampRiseDir.PosZ => 0f,
                RampRiseDir.PosX => 90f,
                RampRiseDir.NegZ => 180f,
                RampRiseDir.NegX => 270f,
                _ => 0f
            };
            pb.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            FinalizeProBuilderMesh(pb, mat, addCollider: true);
        }

        private static void AddSpeedPole(
            Transform parent,
            ArenaGeometry arena,
            string id,
            float x, float y, float z,
            float height, float radius,
            Material mat)
        {
            arena.Poles.Add(new SpeedPole
            {
                Id = id,
                X = x, Y = y, Z = z,
                Height = height,
                Radius = radius
            });

            ProBuilderMesh pb = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 16, radius, height, 1, 0);
            pb.gameObject.name = id;
            pb.transform.SetParent(parent, false);
            pb.transform.position = new Vector3(x, y + height * 0.5f, z);
            FinalizeProBuilderMesh(pb, mat, addCollider: false);

            // Beacon ring near upper-mid height of the pole
            ProBuilderMesh ring = ShapeGenerator.GenerateTorus(PivotLocation.Center, 12, 16, radius * 2.2f, radius * 0.55f, true, 360f, 360f, true);
            ring.gameObject.name = id + "_Halo";
            ring.transform.SetParent(pb.transform, false);
            ring.transform.localPosition = new Vector3(0f, height * 0.25f, 0f);
            FinalizeProBuilderMesh(ring, mat, addCollider: false);
        }

        private static void AddLaunchPad(
            Transform parent,
            ArenaGeometry arena,
            string id,
            float x, float y, float z,
            float radius,
            float impulseY, float impulseX, float impulseZ,
            Material mat)
        {
            arena.LaunchPads.Add(new LaunchPad
            {
                Id = id,
                X = x, Y = y, Z = z,
                Radius = radius,
                ImpulseY = impulseY,
                ImpulseX = impulseX,
                ImpulseZ = impulseZ
            });

            ProBuilderMesh pb = ShapeGenerator.GenerateCylinder(PivotLocation.Center, 20, radius, 0.22f, 0, 0);
            pb.gameObject.name = id;
            pb.transform.SetParent(parent, false);
            pb.transform.position = new Vector3(x, y + 0.11f, z);
            FinalizeProBuilderMesh(pb, mat, addCollider: false);
        }

        private static void FinalizeProBuilderMesh(ProBuilderMesh pb, Material mat, bool addCollider)
        {
            pb.ToMesh();
            pb.Refresh();

            var mr = pb.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
                mr.sharedMaterial = mat;

            if (addCollider)
            {
                var col = pb.gameObject.GetComponent<MeshCollider>();
                if (col == null) col = pb.gameObject.AddComponent<MeshCollider>();
                var mf = pb.GetComponent<MeshFilter>();
                if (mf != null) col.sharedMesh = mf.sharedMesh;
            }
        }

        private static JunglePlayerController BuildPlayerAndCameras(
            ArenaGeometryProvider provider,
            CharacterPhysicsProfile[] profiles,
            MaterialPalette pal)
        {
            GameObject playerGo = new GameObject("JunglePlayer");
            playerGo.transform.position = provider.SpawnPosition;
            playerGo.layer = 2; // Ignore Raycast so CinemachineDeoccluder never collides with player geometry

            JunglePlayerController controller = playerGo.AddComponent<JunglePlayerController>();
            GreyboxProxyRig rig = BuildProxyRig(playerGo.transform, pal);

            // Camera Pivots
            GameObject camPivotGo = new GameObject("CameraPivot");
            camPivotGo.transform.SetParent(playerGo.transform, false);
            camPivotGo.transform.localPosition = new Vector3(0f, KinetaPhysics.StandEyeOffset, 0f);

            GameObject fpAnchorGo = new GameObject("FirstPersonAnchor");
            fpAnchorGo.transform.SetParent(playerGo.transform, false);
            fpAnchorGo.transform.localPosition = new Vector3(0f, KinetaPhysics.StandEyeOffset, 0f);

            // Main Camera + CinemachineBrain
            GameObject mainCamGo = new GameObject("Main Camera");
            mainCamGo.tag = "MainCamera";
            Camera cam = mainCamGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 500f;
            cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(103f, 16f / 9f);
            mainCamGo.AddComponent<AudioListener>();

            CinemachineBrain brain = mainCamGo.AddComponent<CinemachineBrain>();
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.12f);

            // 3rd-Person Cinemachine Camera (DEFAULT — higher Priority = 20)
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
            deoccluder.CollideAgainst = ~(1 << 2); // All layers except Ignore Raycast (player)
            deoccluder.MinimumDistanceFromTarget = 0.45f;
            deoccluder.AvoidObstacles.Enabled = true;
            deoccluder.AvoidObstacles.CameraRadius = 0.22f;
            deoccluder.AvoidObstacles.DampingWhenOccluded = 0f; // Instant pull-in
            deoccluder.AvoidObstacles.Damping = 0.35f;          // Smooth ease-out

            // 1st-Person Cinemachine Camera (V Toggle — Priority = 10 initially)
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

            controller.ConfigureReferences(
                provider,
                profiles.Length > 0 ? profiles[0] : null,
                profiles,
                rig,
                cam,
                camPivotGo.transform,
                fpAnchorGo.transform,
                thirdCam,
                firstCam);

            return controller;
        }

        private static GreyboxProxyRig BuildProxyRig(Transform playerRoot, MaterialPalette pal)
        {
            GameObject rigGo = new GameObject("ProxyRig");
            rigGo.transform.SetParent(playerRoot, false);
            GreyboxProxyRig rig = rigGo.AddComponent<GreyboxProxyRig>();

            GameObject yawRoot = CreateChild(rigGo.transform, "YawRoot", Vector3.zero);
            GameObject squashPivot = CreateChild(yawRoot.transform, "SquashStretchPivot", Vector3.zero);

            // Pelvis / Lower Mass Pivot
            GameObject pelvisPivot = CreateChild(squashPivot.transform, "PelvisPivot", new Vector3(0f, 0.88f, 0f));
            GameObject lowerVisual = CreatePrimitivePart(pelvisPivot.transform, "LowerMassVisual", PrimitiveType.Cube, Vector3.zero, new Vector3(0.46f, 0.30f, 0.38f), pal.ProxyAccent);

            // Legs
            GameObject leftLegPivot = CreateChild(pelvisPivot.transform, "LeftLegPivot", new Vector3(-0.14f, -0.10f, 0f));
            GameObject leftLegMesh = CreatePrimitivePart(leftLegPivot.transform, "LeftLegMesh", PrimitiveType.Capsule, new Vector3(0f, -0.38f, 0f), new Vector3(0.16f, 0.42f, 0.16f), pal.ProxyDark);
            GameObject rightLegPivot = CreateChild(pelvisPivot.transform, "RightLegPivot", new Vector3(0.14f, -0.10f, 0f));
            GameObject rightLegMesh = CreatePrimitivePart(rightLegPivot.transform, "RightLegMesh", PrimitiveType.Capsule, new Vector3(0f, -0.38f, 0f), new Vector3(0.16f, 0.42f, 0.16f), pal.ProxyDark);

            // Torso / Upper Mass Pivot
            GameObject torsoPivot = CreateChild(pelvisPivot.transform, "TorsoPivot", new Vector3(0f, 0.34f, 0f));
            GameObject upperVisual = CreatePrimitivePart(torsoPivot.transform, "UpperMassVisual", PrimitiveType.Cube, Vector3.zero, new Vector3(0.44f, 0.44f, 0.30f), pal.ProxyDark);
            GameObject chestAccent = CreatePrimitivePart(upperVisual.transform, "ChestAccentStripe", PrimitiveType.Cube, new Vector3(0f, 0.08f, 0.42f), new Vector3(0.88f, 0.28f, 0.24f), pal.ProxyAccent);

            // Arms
            GameObject leftArmPivot = CreateChild(torsoPivot.transform, "LeftArmPivot", new Vector3(-0.30f, 0.16f, 0f));
            GameObject leftArmMesh = CreatePrimitivePart(leftArmPivot.transform, "LeftArmMesh", PrimitiveType.Capsule, new Vector3(0f, -0.26f, 0f), new Vector3(0.12f, 0.30f, 0.12f), pal.ProxyDark);
            GameObject rightArmPivot = CreateChild(torsoPivot.transform, "RightArmPivot", new Vector3(0.30f, 0.16f, 0f));
            GameObject rightArmMesh = CreatePrimitivePart(rightArmPivot.transform, "RightArmMesh", PrimitiveType.Capsule, new Vector3(0f, -0.26f, 0f), new Vector3(0.12f, 0.30f, 0.12f), pal.ProxyDark);

            // Head & Visor (hidden cleanly via ShadowCastingMode.ShadowsOnly in 1st-person)
            GameObject headPivot = CreateChild(torsoPivot.transform, "HeadPivot", new Vector3(0f, 0.36f, 0f));
            GameObject headSphere = CreatePrimitivePart(headPivot.transform, "HeadSphere", PrimitiveType.Sphere, new Vector3(0f, 0.06f, 0f), new Vector3(0.30f, 0.32f, 0.30f), pal.ProxyDark);
            GameObject visor = CreatePrimitivePart(headPivot.transform, "Visor", PrimitiveType.Cube, new Vector3(0f, 0.08f, 0.13f), new Vector3(0.24f, 0.08f, 0.08f), pal.ProxyVisor);

            // Slam-Bounce Shockwave Ring
            GameObject shockRing = CreatePrimitivePart(rigGo.transform, "SlamShockwaveRing", PrimitiveType.Cylinder, Vector3.zero, new Vector3(1f, 0.04f, 1f), pal.Shockwave);
            shockRing.SetActive(false);

            rig.BindParts(
                yawRoot.transform,
                squashPivot.transform,
                pelvisPivot.transform,
                lowerVisual.transform,
                torsoPivot.transform,
                upperVisual.transform,
                headPivot.transform,
                leftLegPivot.transform,
                rightLegPivot.transform,
                leftArmPivot.transform,
                rightArmPivot.transform,
                new[] { headSphere.GetComponent<Renderer>(), visor.GetComponent<Renderer>() },
                new[] { lowerVisual.GetComponent<Renderer>(), chestAccent.GetComponent<Renderer>() },
                new[] { upperVisual.GetComponent<Renderer>(), leftLegMesh.GetComponent<Renderer>(), rightLegMesh.GetComponent<Renderer>(), leftArmMesh.GetComponent<Renderer>(), rightArmMesh.GetComponent<Renderer>() },
                shockRing.transform,
                shockRing.GetComponent<Renderer>());

            return rig;
        }

        private static GameObject CreateChild(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.layer = 2;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go;
        }

        private static GameObject CreatePrimitivePart(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = 2;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static void BuildHudAndEventSystem(JunglePlayerController player, Sprite whiteSprite)
        {
            // EventSystem with InputSystemUIInputModule (Project uses Input System)
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // Root Canvas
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
            SpeedometerHud hud = canvasGo.AddComponent<SpeedometerHud>();

            // --- TOP-LEFT CHARACTER CARD (skewed ZZZ panel) ---
            RectTransform charPanel = CreatePanel(canvasGo.transform, "CharacterCard", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(540f, 114f), Hex("#0F131A", 0.90f), whiteSprite);
            charPanel.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
            AddOutline(charPanel.gameObject, Color.black, 3f);

            UnityEngine.UI.Image charStripe = CreateImage(charPanel, "AccentStripe", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, 0f), Hex("#FFD000"), whiteSprite);
            TMP_Text charNameTxt = CreateTmp(charPanel, "CharacterName", "SOLANA  SLIDE & BOUNCE", 30f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineLeft, Color.white, new Vector2(24f, 24f), new Vector2(500f, 40f), new Vector2(0f, 0.5f));
            TMP_Text charStatsTxt = CreateTmp(charPanel, "CharacterStats", "BOTTOM-BASED  |  TORSO 0.7  GLUTE 2.0", 16f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#CBD5E1"), new Vector2(24f, -10f), new Vector2(500f, 26f), new Vector2(0f, 0.5f));
            TMP_Text camModeTxt = CreateTmp(charPanel, "CameraMode", "CAM: 3RD PERSON [V]  |  [1-4] CAST", 15f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#94A3B8"), new Vector2(24f, -36f), new Vector2(500f, 24f), new Vector2(0f, 0.5f));

            // --- BOTTOM-RIGHT SPEEDOMETER & STATE CARD ---
            RectTransform speedPanel = CreatePanel(canvasGo.transform, "SpeedometerCard", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 24f), new Vector2(416f, 196f), Hex("#0F131A", 0.92f), whiteSprite);
            speedPanel.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
            AddOutline(speedPanel.gameObject, Color.black, 3f);

            UnityEngine.UI.Image speedStripe = CreateImage(speedPanel, "SpeedAccentStripe", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(10f, 0f), Hex("#FFD000"), whiteSprite);

            // State badge pill
            RectTransform stateBadge = CreatePanel(speedPanel, "StateBadge", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(150f, 34f), Hex("#28303D"), whiteSprite);
            AddOutline(stateBadge.gameObject, Color.black, 2f);
            UnityEngine.UI.Image stateBg = stateBadge.GetComponent<UnityEngine.UI.Image>();
            TMP_Text stateTxt = CreateTmp(stateBadge, "StateText", "GROUND", 20f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Color.white, Vector2.zero, new Vector2(146f, 32f), new Vector2(0.5f, 0.5f));

            // Peak speed
            TMP_Text peakTxt = CreateTmp(speedPanel, "PeakSpeed", "PEAK 00.0 m/s", 17f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, Hex("#94A3B8"), new Vector2(-24f, -18f), new Vector2(190f, 26f), new Vector2(1f, 1f));

            // Main Speed readout (clear separation from unit and bars below)
            TMP_Text speedTxt = CreateTmp(speedPanel, "SpeedValue", "00.0", 68f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.MidlineRight, Color.white, new Vector2(-92f, -52f), new Vector2(280f, 76f), new Vector2(1f, 1f));
            CreateTmp(speedPanel, "SpeedUnit", "m/s", 24f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.BottomLeft, Hex("#94A3B8"), new Vector2(-22f, -86f), new Vector2(62f, 34f), new Vector2(1f, 1f));

            // Sprint Pace Bar
            CreateTmp(speedPanel, "SprintLabel", "PACE", 13f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#CBD5E1"), new Vector2(18f, 35f), new Vector2(56f, 18f), new Vector2(0f, 0f));
            UnityEngine.UI.Image sprintBar = CreateFilledBar(speedPanel, "SprintBar", new Vector2(78f, 44f), new Vector2(310f, 12f), Hex("#FFD000"), whiteSprite);

            // Spring Load Bars (Upper / Lower)
            CreateTmp(speedPanel, "SpringLabel", "MASS", 13f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#CBD5E1"), new Vector2(18f, 11f), new Vector2(56f, 18f), new Vector2(0f, 0f));
            UnityEngine.UI.Image upperBar = CreateFilledBar(speedPanel, "UpperSpringBar", new Vector2(78f, 20f), new Vector2(148f, 10f), Hex("#00E5FF"), whiteSprite);
            UnityEngine.UI.Image lowerBar = CreateFilledBar(speedPanel, "LowerSpringBar", new Vector2(240f, 20f), new Vector2(148f, 10f), Hex("#FF2A85"), whiteSprite);

            // --- BOTTOM-LEFT CONTROLS STRIP ---
            RectTransform ctrlPanel = CreatePanel(canvasGo.transform, "ControlsStrip", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 24f), new Vector2(880f, 38f), Hex("#0F131A", 0.85f), whiteSprite);
            AddOutline(ctrlPanel.gameObject, Color.black, 2f);
            CreateTmp(ctrlPanel, "ControlsText", "WASD Move  |  SPACE Jump  |  SHIFT Sprint  |  C Slide  |  Q/E Lean & Pole  |  V Cam  |  R Reset  |  1-4 Cast", 15f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, Hex("#E2E8F0"), new Vector2(16f, 0f), new Vector2(848f, 32f), new Vector2(0f, 0.5f));

            // --- CENTER CROSSHAIR, POLE PROMPT & TECHNIQUE BANNER ---
            CreateImage(canvasGo.transform, "CrosshairDot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.85f), whiteSprite);

            TMP_Text poleTxt = CreateTmp(canvasGo.transform, "PolePrompt", "[E / SPACE] KINETIC SLINGSHOT", 24f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#FFD000"), new Vector2(0f, -64f), new Vector2(460f, 36f), new Vector2(0.5f, 0.5f));
            poleTxt.gameObject.SetActive(false);

            TMP_Text techTxt = CreateTmp(canvasGo.transform, "TechniqueBanner", "SLAM-BOUNCE!", 38f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#FFD000"), new Vector2(0f, 150f), new Vector2(640f, 54f), new Vector2(0.5f, 0.5f));
            techTxt.gameObject.SetActive(false);

            // --- PAUSE OVERLAY ---
            RectTransform pausePanel = CreatePanel(canvasGo.transform, "PauseOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 110f), Hex("#0F131A", 0.92f), whiteSprite);
            AddOutline(pausePanel.gameObject, Color.black, 3f);
            CreateTmp(pausePanel, "PauseTitle", "PAUSED", 34f, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, Hex("#FFD000"), new Vector2(0f, 18f), new Vector2(420f, 42f), new Vector2(0.5f, 0.5f));
            CreateTmp(pausePanel, "PauseHint", "Click Game View or Press ESC to Resume", 18f, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, new Vector2(0f, -24f), new Vector2(420f, 30f), new Vector2(0.5f, 0.5f));
            pausePanel.gameObject.SetActive(false);

            hud.BindElements(
                player,
                speedTxt, peakTxt, stateTxt, stateBg,
                sprintBar, upperBar, lowerBar, speedStripe,
                charNameTxt, charStatsTxt, camModeTxt, charStripe,
                poleTxt, techTxt, pausePanel.gameObject);
        }

        private static RectTransform CreatePanel(
            Transform parent,
            string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 size,
            Color color, Sprite sprite)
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

        private static UnityEngine.UI.Image CreateImage(
            Transform parent,
            string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 size,
            Color color, Sprite sprite)
        {
            RectTransform rt = CreatePanel(parent, name, anchorMin, anchorMax, pivot, anchoredPos, size, color, sprite);
            return rt.GetComponent<UnityEngine.UI.Image>();
        }

        private static UnityEngine.UI.Image CreateFilledBar(
            Transform parent,
            string name,
            Vector2 posFromBottomLeft,
            Vector2 size,
            Color fillColor,
            Sprite sprite)
        {
            RectTransform bg = CreatePanel(parent, name + "_BG", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f), posFromBottomLeft, size, Hex("#1E2530"), sprite);
            RectTransform fillRt = CreatePanel(bg, name + "_Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, fillColor, sprite);
            UnityEngine.UI.Image fillImg = fillRt.GetComponent<UnityEngine.UI.Image>();
            fillImg.type = UnityEngine.UI.Image.Type.Filled;
            fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fillImg.fillOrigin = 0;
            fillImg.fillAmount = 1f;
            return fillImg;
        }

        private static TMP_Text CreateTmp(
            Transform parent,
            string name,
            string text,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions align,
            Color color,
            Vector2 anchoredPos,
            Vector2 size,
            Vector2 anchor)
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

        private static void AddOutline(GameObject go, Color color, float thickness)
        {
            var outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(thickness, -thickness);
        }

        private static void SetBuildScene(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == scenePath)
                {
                    scenes[i].enabled = true;
                    found = true;
                }
            }
            if (!found)
                scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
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
