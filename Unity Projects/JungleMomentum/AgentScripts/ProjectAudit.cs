using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ProjectAudit
{
    public static string InspectAll()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== 1. POIYOMI CHARACTER MATS CHECK ===");
        string[] poiGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/_JungleMomentum/Art/Materials/Characters" });
        int lockedCount = 0;
        foreach (string g in poiGuids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            Material m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m != null && m.shader != null && m.shader.name.Contains("Locked"))
                lockedCount++;
        }
        sb.AppendLine($"Total character mats={poiGuids.Length}, locked={lockedCount}");

        sb.AppendLine("\n=== 2. IMPORTED PACK PREFAB/MESH BOUNDS ===");
        string[] packRoots = { "Assets/Polytope Studio", "Assets/AssetPacks-FS", "Assets/MaxiBrut" };
        string[] prefabs = AssetDatabase.FindAssets("t:Prefab", packRoots);
        foreach (string g in prefabs)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) continue;
            Bounds b = default;
            bool hasB = false;
            int audio = go.GetComponentsInChildren<AudioSource>(true).Length;
            int cols = go.GetComponentsInChildren<Collider>(true).Length;
            var shaders = new HashSet<string>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds lb = mf.sharedMesh.bounds;
                Vector3 s = mf.transform.lossyScale;
                Vector3 size = new Vector3(Mathf.Abs(lb.size.x * s.x), Mathf.Abs(lb.size.y * s.y), Mathf.Abs(lb.size.z * s.z));
                Bounds wb = new Bounds(mf.transform.position + Vector3.Scale(lb.center, s), size);
                if (!hasB) { b = wb; hasB = true; }
                else b.Encapsulate(wb);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.shader != null) shaders.Add(m.shader.name);
            }
            sb.AppendLine($"  {p} | size=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2}) | cols={cols} | aud={audio} | shaders=[{string.Join(", ", shaders)}]");
        }

        sb.AppendLine("\n=== 3. EXISTING IMPORTEDURP PREFABS ===");
        string[] urpPrefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_JungleMomentum/Prefabs/ImportedURP" });
        foreach (string g in urpPrefabs)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            int cols = go.GetComponentsInChildren<Collider>(true).Length;
            int aud = go.GetComponentsInChildren<AudioSource>(true).Length;
            var shaders = new HashSet<string>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    shaders.Add(m == null ? "NULL" : (m.shader == null ? "NULL_SHADER" : m.shader.name));
            sb.AppendLine($"  {p} | cols={cols} | aud={aud} | shaders=[{string.Join(", ", shaders)}]");
        }

        sb.AppendLine("\n=== 4. FANTASY SKYBOX FREE SUNSET/SUNRISE/DAY MATS ===");
        string[] skyMats = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Fantasy Skybox FREE" });
        foreach (string g in skyMats)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.Contains("Sunrise") || p.Contains("Sunset") || p.Contains("Day"))
            {
                Material m = AssetDatabase.LoadAssetAtPath<Material>(p);
                sb.AppendLine($"  {p} | shader={m?.shader?.name}");
            }
        }

        sb.AppendLine("\n=== 5. JUNGLEHUB ROOT HIERARCHY ===");
        Scene prevScene = SceneManager.GetActiveScene();
        string prevPath = prevScene.path;
        Scene hub = EditorSceneManager.OpenScene("Assets/_JungleMomentum/Scenes/JungleHub.unity", OpenSceneMode.Single);
        foreach (GameObject root in hub.GetRootGameObjects())
        {
            sb.AppendLine($"  [Root] {root.name} (active={root.activeSelf}, children={root.transform.childCount}, pos={root.transform.position})");
            if (root.transform.childCount <= 40)
            {
                for (int i = 0; i < root.transform.childCount; i++)
                {
                    Transform ch = root.transform.GetChild(i);
                    sb.AppendLine($"      - {ch.name} (active={ch.gameObject.activeSelf}, pos={ch.position}, scale={ch.lossyScale})");
                }
            }
        }

        sb.AppendLine("\n=== 6. AP4-DEMO SCENE SUMMARY ===");
        if (System.IO.File.Exists("Assets/AssetPacks-FS/Ruins1_AP4/Demo/AP4-Demo.unity"))
        {
            Scene demo = EditorSceneManager.OpenScene("Assets/AssetPacks-FS/Ruins1_AP4/Demo/AP4-Demo.unity", OpenSceneMode.Single);
            foreach (GameObject root in demo.GetRootGameObjects())
                sb.AppendLine($"  [AP4-Demo Root] {root.name} (children={root.transform.childCount})");
        }

        if (!string.IsNullOrEmpty(prevPath))
            EditorSceneManager.OpenScene(prevPath, OpenSceneMode.Single);

        return sb.ToString();
    }
}
