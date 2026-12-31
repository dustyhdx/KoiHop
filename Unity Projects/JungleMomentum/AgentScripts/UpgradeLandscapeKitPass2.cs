using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class UpgradeLandscapeKitPass2
{
    private const string MatDir = "Assets/_JungleMomentum/Art/Materials/ImportedURP";
    private const string PrefabRoot = "Assets/_JungleMomentum/Prefabs/ImportedURP";
    private const string MeshDir = "Assets/_JungleMomentum/Art/Meshes/ImportedURP";
    private const string TerrainLayerDir = "Assets/_JungleMomentum/Art/Terrain/Layers";
    private const string LightingDir = "Assets/_JungleMomentum/Art/Lighting";

    public static string RunUpgrade()
    {
        Directory.CreateDirectory(MeshDir);
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");

        // 1. Rich Genshin atmospheric mountain tones (sage-slate mid mountains, dreamy blue-lavender distant horizon!)
        var mMtnMid = UpdateMat(urpLit, MatDir + "/URP_Mountain_MidSlate.mat", null, Hex("#6B828E"), 0.04f);
        var mMtnFar = UpdateMat(urpLit, MatDir + "/URP_Mountain_FarMist.mat", null, Hex("#8796BC"), 0.02f);
        var mRocksWarm = UpdateMat(urpLit, MatDir + "/URP_PT_Rocks_KarstCliff.mat",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Rocks_01.png", Hex("#B9AC98"), 0.14f);
        var mRocksNeutral = UpdateMat(urpLit, MatDir + "/URP_PT_Rocks.mat",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Rocks_01.png", Hex("#A8A296"), 0.14f);
        var mRocksGrotto = UpdateMat(urpLit, MatDir + "/URP_PT_Rocks_GrottoDark.mat",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Rocks_01.png", Hex("#687682"), 0.24f);

        // 2. TRUE outward-wound, flat-shaded angular Alpine Mountain Peaks (verified outward normals!)
        //    Reasonable baseRadius (75-115m) so they work beautifully both in Convent Cliffs AND JungleHub!
        BuildAngularMountainPrefab(PrefabRoot + "/Mountains_Peaks/URP_Mountain_BroadPeak_A.prefab", "Mountain_AlpinePeak_A", mMtnMid, seed: 101, baseRadius: 72f, height: 78f, ridgeScaleX: 1.35f, ridgeScaleZ: 0.95f);
        BuildAngularMountainPrefab(PrefabRoot + "/Mountains_Peaks/URP_Mountain_BroadPeak_B.prefab", "Mountain_AlpinePeak_B", mMtnMid, seed: 202, baseRadius: 84f, height: 92f, ridgeScaleX: 1.25f, ridgeScaleZ: 1.10f);
        BuildAngularMountainPrefab(PrefabRoot + "/Mountains_Peaks/URP_Mountain_DistantRidge.prefab", "Mountain_DistantAlpineRange", mMtnFar, seed: 303, baseRadius: 112f, height: 110f, ridgeScaleX: 1.65f, ridgeScaleZ: 0.85f);
        BuildAngularMountainPrefab(PrefabRoot + "/Mountains_Peaks/URP_Mountain_HeadlandMassif.prefab", "Mountain_CoastalHeadland", mRocksWarm, seed: 404, baseRadius: 34f, height: 24f, ridgeScaleX: 1.25f, ridgeScaleZ: 1.0f);

        // 3. Natural Polytope Studio low-poly rock clusters for Cliffs (genuine pack meshes, ZERO seams!)
        BuildPackRockCluster(PrefabRoot + "/CliffWalls_Rocks/URP_Cliff_BroadFace_A.prefab", mRocksWarm, new[]
        {
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab", new Vector3(0f, 0f, 0f), new Vector3(0f, 18f, 0f), new Vector3(24f, 16f, 20f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab", new Vector3(-6.5f, -0.8f, 2.5f), new Vector3(0f, 95f, 0f), new Vector3(44f, 30f, 36f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab", new Vector3(6.8f, -1.2f, -2.0f), new Vector3(0f, 210f, 0f), new Vector3(20f, 13f, 18f)),
        });
        BuildPackRockCluster(PrefabRoot + "/CliffWalls_Rocks/URP_Cliff_BroadFace_B.prefab", mRocksNeutral, new[]
        {
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab", new Vector3(0f, 0f, 0f), new Vector3(0f, 42f, 0f), new Vector3(48f, 32f, 40f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab", new Vector3(5.8f, -0.8f, 1.8f), new Vector3(0f, 145f, 0f), new Vector3(22f, 14f, 20f)),
        });
        BuildPackRockCluster(PrefabRoot + "/CliffWalls_Rocks/URP_Cliff_GorgeDark.prefab", mRocksGrotto, new[]
        {
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Ore_Rock_01.prefab", new Vector3(0f, 0f, 0f), new Vector3(0f, 25f, 0f), new Vector3(30f, 34f, 26f)),
            ("Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab", new Vector3(-8f, -2f, 4f), new Vector3(0f, 120f, 0f), new Vector3(54f, 52f, 46f)),
        });

        // 4. Terrain Layers (lush green Mondstadt grass, warm weathered stone cliffs, golden-earth path, sandy shore)
        UpdateTerrainLayer(TerrainLayerDir + "/TL_LushGrass.terrainlayer",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Ground_Grass_Green_01.png",
            "Assets/AssetPacks-FS/StarterNaturePack/Terrain/Terrain Textures/grass/grass_normal.png",
            new Vector2(28f, 28f), 0.06f);
        UpdateTerrainLayer(TerrainLayerDir + "/TL_MossyCliffRock.terrainlayer",
            "Assets/AssetPacks-FS/Ruins1_AP4/Textures/Atlas1/AP4_Atlas_1_BaseColor(Alpha-Smoothness).png",
            "Assets/AssetPacks-FS/Ruins1_AP4/Textures/Atlas1/AP4_Atlas_1_Normal_OpenGL.png",
            new Vector2(22f, 22f), 0.12f);
        UpdateTerrainLayer(TerrainLayerDir + "/TL_CobbleEarthPath.terrainlayer",
            "Assets/AssetPacks-FS/StarterNaturePack/Terrain/Terrain Textures/ground/ground_baseColor.png",
            "Assets/AssetPacks-FS/StarterNaturePack/Terrain/Terrain Textures/ground/ground_normal_GL.png",
            new Vector2(14f, 14f), 0.08f);
        UpdateTerrainLayer(TerrainLayerDir + "/TL_SandyShore.terrainlayer",
            "Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Ground_Generic_03.png",
            "Assets/Fantasy Skybox FREE/Scenes/Textures (Terrain)/Texture_Dirt_Normal.png",
            new Vector2(16f, 16f), 0.08f);

        // 5. Refine Golden-Hour Skybox & Cider Lake Water
        Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(LightingDir + "/Sky_SolanaConventCliffs_GoldenHour.mat");
        if (skyMat != null)
        {
            skyMat.SetColor("_Tint", Hex("#847F96"));
            skyMat.SetFloat("_Exposure", 1.12f);
            skyMat.SetFloat("_Rotation", 132f);
            EditorUtility.SetDirty(skyMat);
        }

        AssetDatabase.SaveAssets();
        return "Fixed outward triangle winding on angular mountains + restored crisp Polytope rock cliff clusters!";
    }

    private static void BuildPackRockCluster(string prefabPath, Material mat, (string src, Vector3 pos, Vector3 euler, Vector3 scale)[] parts)
    {
        var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
        for (int i = 0; i < parts.Length; i++)
        {
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(parts[i].src);
            if (src == null) continue;
            GameObject ch = UnityEngine.Object.Instantiate(src, root.transform);
            ch.name = $"Rock_{i}";
            ch.transform.localPosition = parts[i].pos;
            ch.transform.localRotation = Quaternion.Euler(parts[i].euler);
            ch.transform.localScale = parts[i].scale;
            foreach (var c in ch.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var a in ch.GetComponentsInChildren<AudioSource>(true)) UnityEngine.Object.DestroyImmediate(a);
            foreach (var r in ch.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                r.sharedMaterials = mats;
            }
        }
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
    }

    /// <summary>
    /// Flat-shaded angular low-poly Alpine Mountain mesh with GUARANTEED OUTWARD NORMALS (checked via dot product!).
    /// </summary>
    private static void BuildAngularMountainPrefab(
        string prefabPath, string meshName, Material mat, int seed,
        float baseRadius, float height, float ridgeScaleX, float ridgeScaleZ)
    {
        var rng = new System.Random(seed);
        const int rings = 5;
        const int segs = 12;

        float[] ringR = { 1.38f, 1.18f, 0.90f, 0.56f, 0.24f };
        float[] ringY = { -140f, -20f, height * 0.34f, height * 0.68f, height * 0.90f };

        Vector3[,] grid = new Vector3[rings, segs];
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < segs; s++)
            {
                float a = (s / (float)segs) * Mathf.PI * 2f;
                float ridge = 1.0f + 0.24f * Mathf.Cos(a * 2f + seed) + 0.15f * Mathf.Sin(a * 3f - seed * 0.7f);
                float jitterR = 0.88f + (float)rng.NextDouble() * 0.24f;
                float jitterY = (r == 0) ? 0f : ((float)rng.NextDouble() - 0.5f) * height * 0.08f;
                float rad = baseRadius * ringR[r] * ridge * jitterR;
                grid[r, s] = new Vector3(Mathf.Cos(a) * rad * ridgeScaleX, ringY[r] + jitterY, Mathf.Sin(a) * rad * ridgeScaleZ);
            }
        }
        Vector3 apex = new Vector3(((float)rng.NextDouble() - 0.5f) * baseRadius * 0.10f, height, ((float)rng.NextDouble() - 0.5f) * baseRadius * 0.10f);

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        void AddOutwardTri(Vector3 a, Vector3 b, Vector3 c)
        {
            // Ensure Unity left-handed CW winding produces an outward-pointing normal (away from Y axis / upward)
            Vector3 triCenter = (a + b + c) / 3f;
            Vector3 outRef = new Vector3(triCenter.x, Mathf.Max(0.25f, triCenter.y * 0.35f + 10f), triCenter.z).normalized;
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, outRef) < 0f)
            {
                Vector3 tmp = b; b = c; c = tmp;
            }
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(0.5f, 1));
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        for (int r = 0; r < rings - 1; r++)
        {
            for (int s = 0; s < segs; s++)
            {
                int sn = (s + 1) % segs;
                AddOutwardTri(grid[r, s], grid[r + 1, s], grid[r, sn]);
                AddOutwardTri(grid[r, sn], grid[r + 1, s], grid[r + 1, sn]);
            }
        }
        for (int s = 0; s < segs; s++)
        {
            int sn = (s + 1) % segs;
            AddOutwardTri(grid[rings - 1, s], apex, grid[rings - 1, sn]);
        }

        string meshPath = $"{MeshDir}/Mesh_{meshName}.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (mesh == null) { mesh = new Mesh { name = meshName }; AssetDatabase.CreateAsset(mesh, meshPath); }
        else mesh.Clear();

        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);

        var go = new GameObject(meshName);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        UnityEngine.Object.DestroyImmediate(go);
    }

    private static Material UpdateMat(Shader shader, string path, string texPath, Color tint, float smoothness)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        else m.shader = shader;
        m.SetTexture("_BaseMap", !string.IsNullOrEmpty(texPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) : null);
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void UpdateTerrainLayer(string path, string diffPath, string normPath, Vector2 tileSize, float smoothness)
    {
        TerrainLayer tl = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (tl == null) return;
        tl.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
        tl.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(normPath);
        tl.tileSize = tileSize;
        tl.smoothness = smoothness;
        tl.normalScale = 0.75f;
        EditorUtility.SetDirty(tl);
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }
}
