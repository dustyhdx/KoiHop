using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildImportedUrpKit
{
    private const string MatDir = "Assets/_JungleMomentum/Art/Materials/ImportedURP";
    private const string PrefabRoot = "Assets/_JungleMomentum/Prefabs/ImportedURP";
    private const string TerrainLayerDir = "Assets/_JungleMomentum/Art/Terrain/Layers";
    private const string LightingDir = "Assets/_JungleMomentum/Art/Lighting";

    public static string BuildAll()
    {
        EnsureDir(MatDir);
        EnsureDir(PrefabRoot);
        EnsureDir(PrefabRoot + "/Mountains_Peaks");
        EnsureDir(PrefabRoot + "/CliffWalls_Rocks");
        EnsureDir(PrefabRoot + "/Ruins_Arches_Towers");
        EnsureDir(PrefabRoot + "/Bridges_Steps");
        EnsureDir(PrefabRoot + "/Trees_Bushes_Grass_Flowers");
        EnsureDir(PrefabRoot + "/Props");
        EnsureDir(TerrainLayerDir);
        EnsureDir(LightingDir);

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) throw new InvalidOperationException("Universal Render Pipeline/Lit shader not found!");

        // 1. Build/Refresh URP Materials (NEVER touch Poiyomi character materials or original pack materials!)
        var mRocksWarm = MakeLitMat(urpLit, "URP_PT_Rocks_KarstCliff",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Rocks_01.png", null,
            Hex("#DFD2BE"), 0.14f, 0f);
        var mRocksNeutral = MakeLitMat(urpLit, "URP_PT_Rocks",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Rocks_01.png", null,
            Hex("#CFC9BE"), 0.16f, 0f);
        var mRocksGrotto = MakeLitMat(urpLit, "URP_PT_Rocks_GrottoDark",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Rocks_01.png", null,
            Hex("#6D7D88"), 0.28f, 0f);
        var mMountainMid = MakeLitMat(urpLit, "URP_Mountain_MidSlate",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Rocks_01.png", null,
            Hex("#8D9894"), 0.08f, 0f);
        var mMountainFar = MakeLitMat(urpLit, "URP_Mountain_FarMist",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Rocks_01.png", null,
            Hex("#8A96B4"), 0.05f, 0f);

        var mPineLeaves = MakeLitMat(urpLit, "URP_PT_Pine_Leaves",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Pine_Tree_01.png", null,
            Hex("#78B86A"), 0.10f, 0f);
        var mFruitLeaves = MakeLitMat(urpLit, "URP_PT_Fruit_Leaves",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Fruit_Tree_Leaves_01.png", null,
            Hex("#8DD15E"), 0.12f, 0f);
        var mGenericLeaves = MakeLitMat(urpLit, "URP_PT_Generic_Leaves",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Generic_Leaves_01.png", null,
            Hex("#78C458"), 0.12f, 0f);
        var mTreeTrunk = MakeLitMat(urpLit, "URP_PT_Tree_Trunk",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Tree_Trunk_01.png", null,
            Hex("#B69474"), 0.08f, 0f);
        var mPtGrass = MakeLitMat(urpLit, "URP_PT_Grass",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Grass_01.png", null,
            Hex("#8BD454"), 0.10f, 0f, alphaClip: true, doubleSided: true);
        var mPtPoppy = MakeLitMat(urpLit, "URP_PT_Poppy",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Poppy_01.png", null,
            Hex("#FFE8B8"), 0.12f, 0f, alphaClip: true, doubleSided: true);

        var mPtVillageWood = MakeLitMat(urpLit, "URP_PT_Village_Wood",
            "Assets/Polytope Studio/Lowpoly_Village/Sources/Textures/PT_Medieval_Buildings_Texture_01.png", null,
            Hex("#E2D4C0"), 0.16f, 0f);
        var mPtVillageProps = MakeLitMat(urpLit, "URP_PT_Village_Props",
            "Assets/Polytope Studio/Lowpoly_Village/Sources/Textures/PT_texture.tga", null,
            Hex("#EFE6D6"), 0.16f, 0f);

        var mAp4Atlas1 = MakeLitMat(urpLit, "URP_AP4_Atlas1",
            "Assets/AssetPacks-FS/Ruins1_AP4/Textures/Atlas1/AP4_Atlas_1_BaseColor(Alpha-Smoothness).png",
            "Assets/AssetPacks-FS/Ruins1_AP4/Textures/Atlas1/AP4_Atlas_1_Normal_OpenGL.png",
            Hex("#EFE8DC"), 0.16f, 0f);
        var mAp4Atlas2 = MakeLitMat(urpLit, "URP_AP4_Atlas2",
            "Assets/AssetPacks-FS/Ruins1_AP4/Textures/Atlas2/AP4_Atlas_2_BaseColor(Alpha-Smoothness).png",
            "Assets/AssetPacks-FS/Ruins1_AP4/Textures/Atlas2/AP4_Atlas_2_Normal_OpenGL.png",
            Hex("#EDE6D9"), 0.16f, 0f);
        var mAp4Atlas3 = MakeLitMat(urpLit, "URP_AP4_Atlas3",
            "Assets/AssetPacks-FS/Ruins1_AP4/Textures/Atlas3/AP4_Atlas_3_BaseColor(Alpha-Smoothness).png",
            "Assets/AssetPacks-FS/Ruins1_AP4/Textures/Atlas3/AP4_Atlas_3_Normal_OpenGL.png",
            Hex("#ECE4D6"), 0.16f, 0f);

        var mFsBark = MakeLitMat(urpLit, "URP_FS_Bark1",
            "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Textures/Bark1/bark1_baseColor.png",
            "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Textures/Bark1/bark1_normal_GL.png",
            Hex("#B89B7E"), 0.08f, 0f);
        var mFsTreeLeaves = MakeLitMat(urpLit, "URP_FS_FoliageLeaves",
            "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Textures/F1_Leaves_Map1.png", null,
            Hex("#90D462"), 0.12f, 0f, alphaClip: true, doubleSided: true, cutoff: 0.42f);
        var mFsFoliageCards = MakeLitMat(urpLit, "URP_FS_FoliageCards",
            "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Textures/F1_Foliage_Map1.png", null,
            Hex("#DCE6B8"), 0.12f, 0f, alphaClip: true, doubleSided: true, cutoff: 0.38f);

        var mMbBridgeRock = MakeLitMat(urpLit, "URP_MB_BridgeRock",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/BridgeRock/bridge_rock_01_AlbedoTransparency.png",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/BridgeRock/bridge_rock_01_Normal.png",
            Hex("#EAE2D3"), 0.18f, 0f);
        var mMbBridgeBroken = MakeLitMat(urpLit, "URP_MB_BridgeRockBroken",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/BridgeRockBroken/bridge_rock_broken_01_AlbedoTransparency.png",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/BridgeRockBroken/bridge_rock_broken_01_Normal.png",
            Hex("#E8E0D1"), 0.18f, 0f);
        var mMbBridgeHanging = MakeLitMat(urpLit, "URP_MB_BridgeHanging",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/BridgeHanging/bridge_hanging_01_AlbedoTransparency.png",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/BridgeHanging/bridge_hanging_01_Normal.png",
            Hex("#E6DAC4"), 0.18f, 0f);
        var mMbBridgePontoon = MakeLitMat(urpLit, "URP_MB_BridgePontoon",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/BridgePontoon/bridge_pontoon_01_AlbedoTransparency.png",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/BridgePontoon/bridge_pontoon_01_Normal.png",
            Hex("#E6DAC4"), 0.18f, 0f);
        var mMbPedestal = MakeLitMat(urpLit, "URP_MB_Pedestal",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/Pedestal/pedestal_Albedo.png",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/Pedestal/pedestal_Normal.png",
            Hex("#EAE4D6"), 0.14f, 0f);
        var mMbSmallBoat = MakeLitMat(urpLit, "URP_MB_SmallBoat",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/SmallBoat/small_boat_01_AlbedoTransparency.png",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/SmallBoat/small_boat_01_Normal.png",
            Hex("#E2D4C0"), 0.18f, 0f);
        var mMbWell = MakeLitMat(urpLit, "URP_MB_Well",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/Well/well_01_AlbedoTransparency.png",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/Well/well_01_Normal.png",
            Hex("#ECE5D8"), 0.16f, 0f);
        var mMbTreeTrunk = MakeLitMat(urpLit, "URP_MB_TreeTrunk",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/Tree/trunk_01_AlbedoTransparency.png",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/Tree/trunk_01_Normal.png",
            Hex("#C0A488"), 0.10f, 0f);
        var mMbTreeFoliage = MakeLitMat(urpLit, "URP_MB_TreeFoliage",
            "Assets/MaxiBrut/BridgesPack/Art/Textures/Tree/foliage_01.png", null,
            Hex("#8CD464"), 0.12f, 0f, alphaClip: true, doubleSided: true, cutoff: 0.42f);

        // Grounded Natural Architectural / Trail / Bronze Materials (ZERO NEON!)
        var mTrailCobble = MakeLitMat(urpLit, "URP_Trail_Cobblestone",
            "Assets/Fantasy Skybox FREE/Scenes/Textures (Terrain)/Texture_Rock_Diffuse.png",
            "Assets/Fantasy Skybox FREE/Scenes/Textures (Terrain)/Texure_Rock_Normal.png",
            Hex("#D9CEBA"), 0.14f, 0f, tiling: new Vector2(0.35f, 0.35f));
        var mTrailEarth = MakeLitMat(urpLit, "URP_Trail_PackedEarth",
            "Assets/AssetPacks-FS/StarterNaturePack/Terrain/Terrain Textures/ground/ground_baseColor.png",
            "Assets/AssetPacks-FS/StarterNaturePack/Terrain/Terrain Textures/ground/ground_normal_GL.png",
            Hex("#D8BE94"), 0.12f, 0f, tiling: new Vector2(0.35f, 0.35f));
        var mTrailWallRun = MakeLitMat(urpLit, "URP_Trail_CliffWallRun",
            "Assets/Fantasy Skybox FREE/Scenes/Textures (Terrain)/Texture_Rock_Diffuse.png",
            "Assets/Fantasy Skybox FREE/Scenes/Textures (Terrain)/Texure_Rock_Normal.png",
            Hex("#ACA69B"), 0.15f, 0f, tiling: new Vector2(0.25f, 0.25f));
        var mBronze = MakeLitMat(urpLit, "URP_Metal_WeatheredBronze", null, null, Hex("#3C352E"), 0.36f, 0.72f);
        var mBrass = MakeLitMat(urpLit, "URP_Metal_WarmBrass", null, null, Hex("#B89146"), 0.52f, 0.84f);
        var mTerracotta = MakeLitMat(urpLit, "URP_Convent_TerracottaRoof",
            "Assets/Polytope Studio/Lowpoly_Village/Sources/Textures/PT_Medieval_Buildings_Texture_01.png", null,
            Hex("#B44D3D"), 0.18f, 0f);
        var mCreamPlaster = MakeLitMat(urpLit, "URP_Convent_CreamPlaster",
            "Assets/Fantasy Skybox FREE/Scenes/Textures (Terrain)/Texture_Rock_Diffuse.png", null,
            Hex("#EAE0CE"), 0.12f, 0f);
        var mDarkSlate = MakeLitMat(urpLit, "URP_Convent_SlateTrim",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Rocks_01.png", null,
            Hex("#4A505A"), 0.22f, 0.1f);

        // Golden-hour Mondstadt Water & Skybox Materials (clean copies, original pack assets untouched)
        BuildGoldenHourWaterAndSky();

        // 2. Terrain Layers (4 rich URP layers)
        BuildTerrainLayer("TL_LushGrass",
            "Assets/AssetPacks-FS/StarterNaturePack/Terrain/Terrain Textures/grass/grass_baseColor.png",
            "Assets/AssetPacks-FS/StarterNaturePack/Terrain/Terrain Textures/grass/grass_normal.png",
            new Vector2(16f, 16f), 0.08f, 0f);
        BuildTerrainLayer("TL_MossyCliffRock",
            "Assets/Fantasy Skybox FREE/Scenes/Textures (Terrain)/Texture_Rock_Diffuse.png",
            "Assets/Fantasy Skybox FREE/Scenes/Textures (Terrain)/Texure_Rock_Normal.png",
            new Vector2(22f, 22f), 0.12f, 0f);
        BuildTerrainLayer("TL_CobbleEarthPath",
            "Assets/AssetPacks-FS/StarterNaturePack/Terrain/Terrain Textures/ground/ground_baseColor.png",
            "Assets/AssetPacks-FS/StarterNaturePack/Terrain/Terrain Textures/ground/ground_normal_GL.png",
            new Vector2(12f, 12f), 0.10f, 0f);
        BuildTerrainLayer("TL_SandyShore",
            "Assets/Fantasy Skybox FREE/Scenes/Textures (Terrain)/Texture_Dirt_Diffuse.png",
            "Assets/Fantasy Skybox FREE/Scenes/Textures (Terrain)/Texture_Dirt_Normal.png",
            new Vector2(14f, 14f), 0.10f, 0f);

        // 3. Build Organized, Collider-Sanitized, 0-AudioSource Prefab Variants by Role
        var created = new List<string>();

        // --- CliffWalls_Rocks ---
        created.Add(BuildSingleVariant("CliffWalls_Rocks/URP_Rock_Boulder_A",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab",
            _ => mRocksWarm));
        created.Add(BuildSingleVariant("CliffWalls_Rocks/URP_Rock_Boulder_B",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab",
            _ => mRocksWarm));
        created.Add(BuildSingleVariant("CliffWalls_Rocks/URP_Rock_SplitSlab",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01_split.prefab",
            _ => mRocksNeutral));
        created.Add(BuildSingleVariant("CliffWalls_Rocks/URP_Rock_RiverPile",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_River_Rock_Pile_02.prefab",
            _ => mRocksNeutral));
        created.Add(BuildSingleVariant("CliffWalls_Rocks/URP_Cliff_GorgeDark",
            "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab",
            _ => mRocksGrotto));

        // Broad, grounded faceted cliff faces & mountain massifs (NEVER skinny cones!)
        created.Add(BuildCompositeRockPrefab("CliffWalls_Rocks/URP_Cliff_BroadFace_A", mRocksWarm, new[]
        {
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab", new Vector3(0f, 0f, 0f), new Vector3(0f, 15f, 0f), new Vector3(26f, 18f, 20f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab", new Vector3(-7f, -1f, 3f), new Vector3(4f, 80f, -6f), new Vector3(42f, 32f, 34f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab", new Vector3(7.5f, -1.5f, -2f), new Vector3(-3f, 205f, 5f), new Vector3(24f, 15f, 18f)),
        }));
        created.Add(BuildCompositeRockPrefab("CliffWalls_Rocks/URP_Cliff_BroadFace_B", mRocksNeutral, new[]
        {
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab", new Vector3(0f, 0f, 0f), new Vector3(0f, 40f, 0f), new Vector3(52f, 38f, 42f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab", new Vector3(6f, -1f, 2f), new Vector3(0f, 140f, 0f), new Vector3(22f, 16f, 22f)),
        }));

        // --- Mountains_Peaks (WIDE, BROAD, LAYERED mountain ranges — ratio width >> height!) ---
        created.Add(BuildCompositeRockPrefab("Mountains_Peaks/URP_Mountain_BroadPeak_A", mMountainMid, new[]
        {
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab", new Vector3(0f, -8f, 0f), new Vector3(0f, 20f, 0f), new Vector3(170f, 105f, 145f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab", new Vector3(-34f, -10f, 12f), new Vector3(0f, 105f, 0f), new Vector3(260f, 145f, 220f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab", new Vector3(36f, -12f, -10f), new Vector3(0f, 240f, 0f), new Vector3(145f, 82f, 130f)),
        }));
        created.Add(BuildCompositeRockPrefab("Mountains_Peaks/URP_Mountain_BroadPeak_B", mMountainMid, new[]
        {
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab", new Vector3(0f, -10f, 0f), new Vector3(0f, 55f, 0f), new Vector3(310f, 175f, 250f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab", new Vector3(-42f, -12f, -14f), new Vector3(0f, 195f, 0f), new Vector3(155f, 92f, 140f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab", new Vector3(44f, -14f, 16f), new Vector3(0f, 320f, 0f), new Vector3(140f, 78f, 125f)),
        }));
        created.Add(BuildCompositeRockPrefab("Mountains_Peaks/URP_Mountain_DistantRidge", mMountainFar, new[]
        {
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab", new Vector3(0f, -14f, 0f), new Vector3(0f, 10f, 0f), new Vector3(240f, 130f, 170f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab", new Vector3(-58f, -16f, 8f), new Vector3(0f, 82f, 0f), new Vector3(340f, 160f, 240f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab", new Vector3(56f, -18f, -6f), new Vector3(0f, 210f, 0f), new Vector3(320f, 145f, 230f)),
        }));
        created.Add(BuildCompositeRockPrefab("Mountains_Peaks/URP_Mountain_HeadlandMassif", mRocksWarm, new[]
        {
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab", new Vector3(0f, -6f, 0f), new Vector3(0f, 35f, 0f), new Vector3(95f, 52f, 88f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab", new Vector3(-18f, -8f, 10f), new Vector3(0f, 135f, 0f), new Vector3(160f, 86f, 145f)),
        }));

        // --- Ruins_Arches_Towers ---
        Func<Material, Material> ap4Map = orig =>
        {
            string n = orig != null ? orig.name : "";
            if (n.Contains("Atlas2")) return mAp4Atlas2;
            if (n.Contains("Atlas3")) return mAp4Atlas3;
            return mAp4Atlas1;
        };
        created.Add(BuildSingleVariant("Ruins_Arches_Towers/URP_Ruin_StoneWall1", "Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A1_StoneWall1.prefab", ap4Map));
        created.Add(BuildSingleVariant("Ruins_Arches_Towers/URP_Ruin_StoneWall2", "Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_StoneWall2.prefab", ap4Map));
        created.Add(BuildSingleVariant("Ruins_Arches_Towers/URP_Ruin_StoneWall3", "Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A1_StoneWall3.prefab", ap4Map));
        created.Add(BuildSingleVariant("Ruins_Arches_Towers/URP_Ruin_StoneWall4", "Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_StoneWall4.prefab", ap4Map));
        created.Add(BuildSingleVariant("Ruins_Arches_Towers/URP_Ruin_StoneWall5", "Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A1_StoneWall5.prefab", ap4Map));
        created.Add(BuildSingleVariant("Ruins_Arches_Towers/URP_Ruin_StoneWall6", "Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_StoneWall6.prefab", ap4Map));
        created.Add(BuildSingleVariant("Ruins_Arches_Towers/URP_Ruin_DoorArch", "Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/Door.prefab", ap4Map));
        created.Add(BuildSingleVariant("Ruins_Arches_Towers/URP_Ruin_LongStone1", "Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A3_LongStone1.prefab", ap4Map));
        created.Add(BuildSingleVariant("Ruins_Arches_Towers/URP_Ruin_LongStone2", "Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A3_LongStone2.prefab", ap4Map));
        created.Add(BuildSingleVariant("Ruins_Arches_Towers/URP_Ruin_StoneBlock1", "Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone1.prefab", ap4Map));
        created.Add(BuildSingleVariant("Ruins_Arches_Towers/URP_Ruin_StoneBlock4", "Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone4.prefab", ap4Map));
        created.Add(BuildSingleVariant("Ruins_Arches_Towers/URP_Ruin_StoneBlock7", "Assets/AssetPacks-FS/Ruins1_AP4/Prefabs/AP4_A2_Stone7.prefab", ap4Map));
        created.Add(BuildMeshPrefab("Ruins_Arches_Towers/URP_Ruin_GothicArch", "Assets/AssetPacks-FS/Ruins1_AP4/Meshes/Architecture/A3/AP4_A3_Gothic1.fbx", mAp4Atlas3));
        created.Add(BuildMeshPrefab("Ruins_Arches_Towers/URP_Ruin_StoneRing", "Assets/AssetPacks-FS/Ruins1_AP4/Meshes/Architecture/A3/AP4_A3_StoneRing1.fbx", mAp4Atlas3));

        // Grounded Mondstadt-inspired Convent Architecture Prefabs (ZERO neon yellow blocks!)
        created.Add(BuildConventWatchTurret("Ruins_Arches_Towers/URP_Convent_WatchTurret", mAp4Atlas1, mCreamPlaster, mTerracotta, mDarkSlate));
        created.Add(BuildConventBellTower("Ruins_Arches_Towers/URP_Convent_BellTower", mAp4Atlas1, mAp4Atlas3, mCreamPlaster, mTerracotta, mDarkSlate, mBronze));
        created.Add(BuildConventChapelHall("Ruins_Arches_Towers/URP_Convent_ChapelHall", mAp4Atlas1, mAp4Atlas2, mCreamPlaster, mTerracotta, mDarkSlate));

        // --- Bridges_Steps ---
        created.Add(BuildSingleVariant("Bridges_Steps/URP_Bridge_RockArch", "Assets/MaxiBrut/BridgesPack/Prefabs/BridgeRock.prefab", _ => mMbBridgeRock));
        created.Add(BuildSingleVariant("Bridges_Steps/URP_Bridge_RockBroken", "Assets/MaxiBrut/BridgesPack/Prefabs/BridgeRockBroken.prefab", _ => mMbBridgeBroken));
        created.Add(BuildSingleVariant("Bridges_Steps/URP_Bridge_Hanging", "Assets/MaxiBrut/BridgesPack/Prefabs/BridgeHanging.prefab", _ => mMbBridgeHanging));
        created.Add(BuildSingleVariant("Bridges_Steps/URP_Bridge_Pontoon", "Assets/MaxiBrut/BridgesPack/Prefabs/BridgePontoon.prefab", _ => mMbBridgePontoon));
        created.Add(BuildSingleVariant("Bridges_Steps/URP_Bridge_Wood", "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Bridge/PT_Wooden_Bridge_02.prefab", _ => mPtVillageWood));

        // --- Trees_Bushes_Grass_Flowers ---
        Func<Material, Material> pineMap = orig =>
        {
            string n = orig != null ? orig.name.ToLowerInvariant() : "";
            return n.Contains("trunk") || n.Contains("opaque") ? mTreeTrunk : mPineLeaves;
        };
        Func<Material, Material> fruitMap = orig =>
        {
            string n = orig != null ? orig.name.ToLowerInvariant() : "";
            return n.Contains("trunk") || n.Contains("opaque") ? mTreeTrunk : mFruitLeaves;
        };
        Func<Material, Material> shrubMap = orig =>
        {
            string n = orig != null ? orig.name.ToLowerInvariant() : "";
            return n.Contains("trunk") || n.Contains("opaque") ? mTreeTrunk : mGenericLeaves;
        };
        Func<Material, Material> fsTreeMap = orig =>
        {
            string n = orig != null ? orig.name.ToLowerInvariant() : "";
            return n.Contains("bark") ? mFsBark : mFsTreeLeaves;
        };
        Func<Material, Material> mbTreeMap = orig =>
        {
            string n = orig != null ? orig.name.ToLowerInvariant() : "";
            return n.Contains("trunk") ? mMbTreeTrunk : mMbTreeFoliage;
        };

        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Tree_PineGreen", "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_green.prefab", pineMap));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Tree_PineCut", "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_green_cut.prefab", pineMap));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Tree_BroadleafGreen", "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Fruit_Tree_01_green.prefab", fruitMap));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Tree_BroadleafApples", "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Fruit_Tree_01_apples.prefab", fruitMap));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Tree_BroadleafPears", "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Fruit_Tree_01_pears.prefab", fruitMap));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Tree_Coastal1", "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Tree1.prefab", fsTreeMap));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Tree_Coastal2", "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Tree2.prefab", fsTreeMap));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Tree_Coastal4", "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Tree4.prefab", fsTreeMap));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Tree_OakBroadleaf", "Assets/MaxiBrut/BridgesPack/Prefabs/Tree01LOD.prefab", mbTreeMap));

        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Bush_Green", "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Shrubs/PT_Generic_Shrub_01_green.prefab", shrubMap));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Bush_CoastalHigh", "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_BushHigh.prefab", _ => mFsTreeLeaves));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Bush_CoastalMid", "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_BushMid.prefab", _ => mFsTreeLeaves));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Bush_CoastalLow", "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_BushLow.prefab", _ => mFsTreeLeaves));

        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Grass_Tuft", "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Plants/PT_Grass_02.prefab", _ => mPtGrass));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Grass_High", "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_HighGrass.prefab", _ => mFsFoliageCards));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Grass_Mid", "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_MidGrass.prefab", _ => mFsFoliageCards));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Flower_Poppy", "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Flowers/PT_Poppy_02.prefab", _ => mPtPoppy));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Flower_WildPatch1", "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Flower3Patch.prefab", _ => mFsFoliageCards));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Flower_WildPatch2", "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Flower4Patch.prefab", _ => mFsFoliageCards));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Foliage_FernPatch1", "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Foliage1Patch.prefab", _ => mFsFoliageCards));
        created.Add(BuildSingleVariant("Trees_Bushes_Grass_Flowers/URP_Foliage_FernPatch2", "Assets/AssetPacks-FS/StarterNaturePack/FoliageKit1_F1/Prefabs/F1_Foliage2Patch.prefab", _ => mFsFoliageCards));

        // --- Props ---
        created.Add(BuildSingleVariant("Props/URP_Prop_FenceWood1", "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Fence_Wood_01.prefab", _ => mPtVillageProps));
        created.Add(BuildSingleVariant("Props/URP_Prop_FenceWood2", "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Fence_Wood_02.prefab", _ => mPtVillageProps));
        created.Add(BuildSingleVariant("Props/URP_Prop_GateWood", "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Gate_Wood_01.prefab", _ => mPtVillageProps));
        created.Add(BuildSingleVariant("Props/URP_Prop_Pedestal", "Assets/MaxiBrut/BridgesPack/Prefabs/Pedestal.prefab", _ => mMbPedestal));
        created.Add(BuildSingleVariant("Props/URP_Prop_Well", "Assets/MaxiBrut/BridgesPack/Prefabs/Well.prefab", _ => mMbWell));
        created.Add(BuildSingleVariant("Props/URP_Prop_SmallBoat", "Assets/MaxiBrut/BridgesPack/Prefabs/SmallBoat.prefab", _ => mMbSmallBoat));
        created.Add(BuildSingleVariant("Props/URP_Prop_TreeStump", "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_stump.prefab", _ => mTreeTrunk));
        created.Add(BuildSingleVariant("Props/URP_Prop_TreeLogs", "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_logs.prefab", _ => mTreeTrunk));
        created.Add(BuildSpeedPoleBronze("Props/URP_Prop_SpeedPole_Bronze", mBronze, mBrass, mAp4Atlas1));

        // Update Mat_TemplePole.mat in-place so NO scene anywhere ever renders a hot-pink Speed Pole!
        Material legacyPoleMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_JungleMomentum/Art/Materials/Temple/Mat_TemplePole.mat");
        if (legacyPoleMat != null)
        {
            legacyPoleMat.color = Hex("#3E362E");
            if (legacyPoleMat.HasProperty("_BaseColor")) legacyPoleMat.SetColor("_BaseColor", Hex("#3E362E"));
            if (legacyPoleMat.HasProperty("_Metallic")) legacyPoleMat.SetFloat("_Metallic", 0.72f);
            if (legacyPoleMat.HasProperty("_Smoothness")) legacyPoleMat.SetFloat("_Smoothness", 0.36f);
            if (legacyPoleMat.HasProperty("_EmissionColor")) legacyPoleMat.SetColor("_EmissionColor", Color.black);
            legacyPoleMat.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(legacyPoleMat);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var sb = new StringBuilder();
        sb.AppendLine($"=== IMPORTED URP LANDSCAPE KIT BUILT ({created.Count} categorized prefabs) ===");
        foreach (string p in created) sb.AppendLine("  " + p);
        return sb.ToString();
    }

    private static void BuildGoldenHourWaterAndSky()
    {
        // Golden-hour panoramic skybox copy from Fantasy Skybox FREE (FS003_Sunset)
        string skyPath = LightingDir + "/Sky_SolanaConventCliffs_GoldenHour.mat";
        Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        Shader panoShader = Shader.Find("Skybox/Panoramic");
        if (skyMat == null)
        {
            skyMat = new Material(panoShader);
            AssetDatabase.CreateAsset(skyMat, skyPath);
        }
        else if (panoShader != null)
        {
            skyMat.shader = panoShader;
        }
        Texture2D skyTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Fantasy Skybox FREE/Panoramics/FS003/FS003_Sunset.png");
        if (skyTex != null) skyMat.SetTexture("_MainTex", skyTex);
        skyMat.SetColor("_Tint", Hex("#8E8898")); // subtle warm-lavender boost (Panoramic tint 0.5 = neutral, >0.5 brightens!)
        skyMat.SetFloat("_Exposure", 1.18f);
        skyMat.SetFloat("_Rotation", 42f); // align bright golden sun & backlit cumulus clouds with our directional light!
        skyMat.SetFloat("_Mapping", 1f); // Latitude Longitude Layout
        skyMat.SetFloat("_ImageType", 0f); // 360 Degrees
        EditorUtility.SetDirty(skyMat);

        // Sunlit Golden-Hour Cider Lake Water (using existing StylizedTropicalWaterURP shader)
        string waterPath = MatDir + "/URP_Water_CiderLake.mat";
        Material waterMat = AssetDatabase.LoadAssetAtPath<Material>(waterPath);
        Shader waterShader = Shader.Find("JungleMomentum/StylizedTropicalWaterURP");
        if (waterShader != null)
        {
            if (waterMat == null)
            {
                waterMat = new Material(waterShader);
                AssetDatabase.CreateAsset(waterMat, waterPath);
            }
            else
            {
                waterMat.shader = waterShader;
            }
            waterMat.SetColor("_ShallowColor", new Color(0.24f, 0.72f, 0.78f, 0.72f));
            waterMat.SetColor("_DeepColor", new Color(0.14f, 0.36f, 0.56f, 0.94f));
            waterMat.SetColor("_FoamColor", new Color(0.98f, 0.97f, 0.93f, 1.0f));
            waterMat.SetColor("_CausticsColor", new Color(0.88f, 0.96f, 0.98f, 1.0f));
            waterMat.SetColor("_SpecularColor", new Color(1.0f, 0.90f, 0.68f, 1.0f)); // warm golden sun glints!
            waterMat.SetFloat("_DepthMaxDistance", 6.5f);
            waterMat.SetFloat("_FoamDistance", 1.6f);
            waterMat.SetFloat("_FoamCutoff", 0.44f);
            waterMat.SetFloat("_RefractionStrength", 0.018f);
            waterMat.SetFloat("_WaveScale", 0.18f);
            waterMat.SetFloat("_WaveSpeed", 0.38f);
            waterMat.SetFloat("_WaveAmplitude", 0.06f);
            waterMat.SetFloat("_CausticsScale", 0.42f);
            waterMat.SetFloat("_CausticsStrength", 0.32f);
            waterMat.SetFloat("_FoamThreshold", 0.84f);
            waterMat.SetFloat("_SpecSharpness", 0.92f);
            waterMat.SetFloat("_NormalStrength", 0.52f);
            waterMat.SetFloat("_EmissionBoost", 0.08f);
            EditorUtility.SetDirty(waterMat);
        }
    }

    private static void BuildTerrainLayer(string name, string diffusePath, string normalPath, Vector2 tileSize, float smoothness, float metallic)
    {
        string path = $"{TerrainLayerDir}/{name}.terrainlayer";
        TerrainLayer tl = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (tl == null)
        {
            tl = new TerrainLayer();
            AssetDatabase.CreateAsset(tl, path);
        }
        tl.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(diffusePath);
        tl.normalMapTexture = !string.IsNullOrEmpty(normalPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath) : null;
        tl.tileSize = tileSize;
        tl.tileOffset = Vector2.zero;
        tl.smoothness = smoothness;
        tl.metallic = metallic;
        tl.normalScale = 0.85f;
        EditorUtility.SetDirty(tl);
    }

    private static Material MakeLitMat(
        Shader shader,
        string matName,
        string baseTexPath,
        string normalTexPath,
        Color tint,
        float smoothness,
        float metallic,
        bool alphaClip = false,
        bool doubleSided = false,
        float cutoff = 0.4f,
        Vector2? tiling = null)
    {
        string path = $"{MatDir}/{matName}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else
        {
            m.shader = shader;
        }

        Texture2D baseTex = !string.IsNullOrEmpty(baseTexPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(baseTexPath) : null;
        Texture2D normTex = !string.IsNullOrEmpty(normalTexPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(normalTexPath) : null;

        m.SetTexture("_BaseMap", baseTex);
        m.SetColor("_BaseColor", tint);
        if (tiling.HasValue) m.SetTextureScale("_BaseMap", tiling.Value);

        if (normTex != null)
        {
            m.SetTexture("_BumpMap", normTex);
            m.SetFloat("_BumpScale", 0.9f);
            m.EnableKeyword("_NORMALMAP");
        }
        else
        {
            m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
        }

        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_AlphaClip", alphaClip ? 1f : 0f);
        if (alphaClip)
        {
            m.SetFloat("_Cutoff", cutoff);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.AlphaTest;
        }
        else
        {
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.Geometry;
        }
        m.SetFloat("_Cull", doubleSided ? 0f : 2f);
        m.SetColor("_EmissionColor", Color.black);
        m.DisableKeyword("_EMISSION");

        EditorUtility.SetDirty(m);
        return m;
    }

    private static string BuildSingleVariant(string relPath, string sourcePrefabPath, Func<Material, Material> matRemap)
    {
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePrefabPath);
        if (src == null) throw new FileNotFoundException("Missing source prefab: " + sourcePrefabPath);

        GameObject temp = UnityEngine.Object.Instantiate(src);
        temp.name = Path.GetFileName(relPath);
        SanitizeAndRemap(temp, matRemap);

        string outPath = $"{PrefabRoot}/{relPath}.prefab";
        PrefabUtility.SaveAsPrefabAsset(temp, outPath);
        UnityEngine.Object.DestroyImmediate(temp);
        return outPath;
    }

    private static string BuildMeshPrefab(string relPath, string fbxPath, Material mat)
    {
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (src == null) throw new FileNotFoundException("Missing source mesh: " + fbxPath);

        GameObject temp = UnityEngine.Object.Instantiate(src);
        temp.name = Path.GetFileName(relPath);
        SanitizeAndRemap(temp, _ => mat);

        string outPath = $"{PrefabRoot}/{relPath}.prefab";
        PrefabUtility.SaveAsPrefabAsset(temp, outPath);
        UnityEngine.Object.DestroyImmediate(temp);
        return outPath;
    }

    private static string BuildCompositeRockPrefab(string relPath, Material rockMat, (string prefabPath, Vector3 pos, Vector3 euler, Vector3 scale)[] parts)
    {
        var root = new GameObject(Path.GetFileName(relPath));
        for (int i = 0; i < parts.Length; i++)
        {
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(parts[i].prefabPath);
            if (src == null) continue;
            GameObject child = UnityEngine.Object.Instantiate(src, root.transform);
            child.name = $"Part_{i}";
            child.transform.localPosition = parts[i].pos;
            child.transform.localRotation = Quaternion.Euler(parts[i].euler);
            child.transform.localScale = parts[i].scale;
            SanitizeAndRemap(child, _ => rockMat);
        }

        string outPath = $"{PrefabRoot}/{relPath}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, outPath);
        UnityEngine.Object.DestroyImmediate(root);
        return outPath;
    }

    private static string BuildConventWatchTurret(string relPath, Material stoneMat, Material plasterMat, Material roofMat, Material slateMat)
    {
        var root = new GameObject(Path.GetFileName(relPath));
        // Octagonal / cylindrical weathered stone base + cream plaster upper story + Mondstadt conical terracotta spire!
        AddPrim(root.transform, "StonePlinth", PrimitiveType.Cylinder, new Vector3(0f, 3.5f, 0f), new Vector3(6.8f, 3.5f, 6.8f), stoneMat);
        AddPrim(root.transform, "PlasterShaft", PrimitiveType.Cylinder, new Vector3(0f, 9.5f, 0f), new Vector3(5.8f, 3.0f, 5.8f), plasterMat);
        AddPrim(root.transform, "StoneCornice", PrimitiveType.Cylinder, new Vector3(0f, 12.6f, 0f), new Vector3(6.5f, 0.45f, 6.5f), slateMat);

        // Stepped conical terracotta spire (3 clean tapered tiers + finial)
        AddConeMesh(root.transform, "TerracottaSpire", new Vector3(0f, 13.0f, 0f), 3.7f, 8.8f, 10, roofMat);
        AddPrim(root.transform, "Finial", PrimitiveType.Cylinder, new Vector3(0f, 22.1f, 0f), new Vector3(0.22f, 1.0f, 0.22f), slateMat);

        string outPath = $"{PrefabRoot}/{relPath}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, outPath);
        UnityEngine.Object.DestroyImmediate(root);
        return outPath;
    }

    private static string BuildConventBellTower(string relPath, Material stoneMat, Material archMat, Material plasterMat, Material roofMat, Material slateMat, Material bronzeMat)
    {
        var root = new GameObject(Path.GetFileName(relPath));
        // Grounded sturdy stone tower base + cream plaster middle + open belfry with 4 real AP4 gothic arches + warm terracotta spire + bronze bell
        AddPrim(root.transform, "TowerBase", PrimitiveType.Cube, new Vector3(0f, 5.0f, 0f), new Vector3(9.6f, 10.0f, 9.6f), stoneMat);
        AddPrim(root.transform, "TowerMid", PrimitiveType.Cube, new Vector3(0f, 13.5f, 0f), new Vector3(8.4f, 7.5f, 8.4f), plasterMat);
        AddPrim(root.transform, "BelfryCornice", PrimitiveType.Cube, new Vector3(0f, 17.5f, 0f), new Vector3(9.4f, 0.9f, 9.4f), slateMat);

        // 4 Belfry corner stone piers
        float pOff = 3.5f;
        AddPrim(root.transform, "PierNW", PrimitiveType.Cube, new Vector3(-pOff, 21.2f, pOff), new Vector3(1.5f, 7.0f, 1.5f), stoneMat);
        AddPrim(root.transform, "PierNE", PrimitiveType.Cube, new Vector3(pOff, 21.2f, pOff), new Vector3(1.5f, 7.0f, 1.5f), stoneMat);
        AddPrim(root.transform, "PierSW", PrimitiveType.Cube, new Vector3(-pOff, 21.2f, -pOff), new Vector3(1.5f, 7.0f, 1.5f), stoneMat);
        AddPrim(root.transform, "PierSE", PrimitiveType.Cube, new Vector3(pOff, 21.2f, -pOff), new Vector3(1.5f, 7.0f, 1.5f), stoneMat);
        AddPrim(root.transform, "BelfryCap", PrimitiveType.Cube, new Vector3(0f, 25.0f, 0f), new Vector3(9.4f, 0.9f, 9.4f), slateMat);

        // Real AP4 Gothic Arches framing the belfry faces
        GameObject gothicSrc = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetPacks-FS/Ruins1_AP4/Meshes/Architecture/A3/AP4_A3_Gothic1.fbx");
        if (gothicSrc != null)
        {
            for (int side = 0; side < 4; side++)
            {
                GameObject g = UnityEngine.Object.Instantiate(gothicSrc, root.transform);
                g.name = $"GothicArch_{side}";
                float ang = side * 90f;
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                g.transform.localPosition = dir * 3.85f + new Vector3(0f, 17.8f, 0f);
                g.transform.localRotation = Quaternion.Euler(0f, ang + 90f, 0f);
                g.transform.localScale = new Vector3(1.4f, 1.65f, 1.55f);
                SanitizeAndRemap(g, _ => archMat);
            }
        }

        // Weathered bronze sanctuary bell hanging inside the belfry (ZERO neon!)
        AddPrim(root.transform, "BellYoke", PrimitiveType.Cube, new Vector3(0f, 23.6f, 0f), new Vector3(5.0f, 0.45f, 0.55f), slateMat);
        AddConeMesh(root.transform, "BronzeBell", new Vector3(0f, 20.6f, 0f), 1.45f, 2.6f, 12, bronzeMat);

        // Tall steep Mondstadt-style warm terracotta roof pyramid + iron spire finial
        AddConeMesh(root.transform, "TerracottaSpire", new Vector3(0f, 25.4f, 0f), 6.2f, 13.5f, 4, roofMat, yawOffsetDeg: 45f);
        AddPrim(root.transform, "SpirePole", PrimitiveType.Cylinder, new Vector3(0f, 40.5f, 0f), new Vector3(0.24f, 2.2f, 0.24f), bronzeMat);

        string outPath = $"{PrefabRoot}/{relPath}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, outPath);
        UnityEngine.Object.DestroyImmediate(root);
        return outPath;
    }

    private static string BuildConventChapelHall(string relPath, Material stoneMat, Material wall2Mat, Material plasterMat, Material roofMat, Material slateMat)
    {
        var root = new GameObject(Path.GetFileName(relPath));
        AddPrim(root.transform, "StoneBase", PrimitiveType.Cube, new Vector3(0f, 2.5f, 0f), new Vector3(13.5f, 5.0f, 22.0f), stoneMat);
        AddPrim(root.transform, "PlasterBody", PrimitiveType.Cube, new Vector3(0f, 7.2f, 0f), new Vector3(12.2f, 5.2f, 20.6f), plasterMat);
        AddPrim(root.transform, "EavesTrim", PrimitiveType.Cube, new Vector3(0f, 9.9f, 0f), new Vector3(13.8f, 0.6f, 22.2f), slateMat);

        // Pitched terracotta gable roof
        AddPitchedRoofMesh(root.transform, "TerracottaRoof", new Vector3(0f, 10.1f, 0f), 14.4f, 6.2f, 23.2f, roofMat);

        // Buttresses along flanks using AP4 stone wall proportions
        for (int i = -1; i <= 1; i++)
        {
            float z = i * 7.2f;
            AddPrim(root.transform, $"ButtressL_{i}", PrimitiveType.Cube, new Vector3(-6.7f, 4.8f, z), new Vector3(1.5f, 9.2f, 1.8f), wall2Mat);
            AddPrim(root.transform, $"ButtressR_{i}", PrimitiveType.Cube, new Vector3(6.7f, 4.8f, z), new Vector3(1.5f, 9.2f, 1.8f), wall2Mat);
        }

        string outPath = $"{PrefabRoot}/{relPath}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, outPath);
        UnityEngine.Object.DestroyImmediate(root);
        return outPath;
    }

    private static string BuildSpeedPoleBronze(string relPath, Material bronzeMat, Material brassMat, Material stoneMat)
    {
        var root = new GameObject(Path.GetFileName(relPath));
        // Weathered carved stone base pedestal (unit height pole scaled to target height at placement, or fixed 14m standard!)
        // Make standard 14m tall weathered bronze grapple/speed pole with stone plinth & warm brushed brass rings
        AddPrim(root.transform, "StonePlinth", PrimitiveType.Cylinder, new Vector3(0f, 0.65f, 0f), new Vector3(1.65f, 0.65f, 1.65f), stoneMat);
        AddPrim(root.transform, "StoneCollar", PrimitiveType.Cylinder, new Vector3(0f, 1.45f, 0f), new Vector3(1.22f, 0.25f, 1.22f), stoneMat);
        AddPrim(root.transform, "BronzeShaft", PrimitiveType.Cylinder, new Vector3(0f, 7.5f, 0f), new Vector3(0.46f, 7.2f, 0.46f), bronzeMat);

        // Understated warm brushed brass rings (3 tiered bands + finial cap — ZERO neon, ZERO hot-pink!)
        AddPrim(root.transform, "BrassRing_Low", PrimitiveType.Cylinder, new Vector3(0f, 4.2f, 0f), new Vector3(0.76f, 0.16f, 0.76f), brassMat);
        AddPrim(root.transform, "BrassRing_Mid", PrimitiveType.Cylinder, new Vector3(0f, 8.6f, 0f), new Vector3(0.84f, 0.20f, 0.84f), brassMat);
        AddPrim(root.transform, "BrassRing_Top", PrimitiveType.Cylinder, new Vector3(0f, 12.8f, 0f), new Vector3(0.92f, 0.24f, 0.92f), brassMat);
        AddPrim(root.transform, "BrassFinial", PrimitiveType.Sphere, new Vector3(0f, 14.8f, 0f), new Vector3(0.72f, 0.95f, 0.72f), brassMat);

        string outPath = $"{PrefabRoot}/{relPath}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, outPath);
        UnityEngine.Object.DestroyImmediate(root);
        return outPath;
    }

    private static void AddPrim(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void AddConeMesh(Transform parent, string name, Vector3 basePos, float radius, float height, int sides, Material mat, float yawOffsetDeg = 0f)
    {
        string meshDir = "Assets/_JungleMomentum/Art/Meshes/ImportedURP";
        EnsureDir(meshDir);
        string meshPath = $"{meshDir}/Mesh_{name}_{sides}.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (mesh == null)
        {
            mesh = new Mesh { name = name };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            Vector3 apex = new Vector3(0f, height, 0f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i * 360f / sides + yawOffsetDeg) * Mathf.Deg2Rad;
                float a1 = ((i + 1) * 360f / sides + yawOffsetDeg) * Mathf.Deg2Rad;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                int idx = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(apex);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(0.5f, 1));
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
            }
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, meshPath);
        }

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = basePos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private static void AddPitchedRoofMesh(Transform parent, string name, Vector3 basePos, float width, float height, float length, Material mat)
    {
        string meshDir = "Assets/_JungleMomentum/Art/Meshes/ImportedURP";
        EnsureDir(meshDir);
        string meshPath = $"{meshDir}/Mesh_{name}.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (mesh == null)
        {
            mesh = new Mesh { name = name };
            float hw = width * 0.5f;
            float hl = length * 0.5f;
            Vector3 fl = new Vector3(-hw, 0f, -hl);
            Vector3 fr = new Vector3(hw, 0f, -hl);
            Vector3 bl = new Vector3(-hw, 0f, hl);
            Vector3 br = new Vector3(hw, 0f, hl);
            Vector3 ridgeF = new Vector3(0f, height, -hl);
            Vector3 ridgeB = new Vector3(0f, height, hl);

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(0.5f, 1));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }
            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                AddTri(a, b, c);
                AddTri(a, c, d);
            }
            // Left slope
            AddQuad(fl, bl, ridgeB, ridgeF);
            // Right slope
            AddQuad(br, fr, ridgeF, ridgeB);
            // Front gable
            AddTri(fr, fl, ridgeF);
            // Back gable
            AddTri(bl, br, ridgeB);

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, meshPath);
        }

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = basePos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private static void SanitizeAndRemap(GameObject root, Func<Material, Material> matRemap)
    {
        foreach (AudioSource aud in root.GetComponentsInChildren<AudioSource>(true))
            UnityEngine.Object.DestroyImmediate(aud);
        foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
            UnityEngine.Object.DestroyImmediate(col);
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material mapped = matRemap(mats[i]);
                if (mapped != null)
                {
                    mats[i] = mapped;
                    changed = true;
                }
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    private static void EnsureDir(string assetPath)
    {
        if (!Directory.Exists(assetPath))
            Directory.CreateDirectory(assetPath);
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }
}
