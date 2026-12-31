using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class QuickChecks
{
    public static string CheckPoiyomiAndHub()
    {
        var sb = new StringBuilder();
        string[] allMats = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
        int poi = 0, locked = 0;
        foreach (string g in allMats)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.StartsWith("Assets/_PoiyomiShaders")) continue;
            Material m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m != null && m.shader != null)
            {
                string sn = m.shader.name;
                if (sn.IndexOf("poiyomi", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    poi++;
                    if (sn.IndexOf("Locked", System.StringComparison.OrdinalIgnoreCase) >= 0) locked++;
                }
            }
        }
        sb.AppendLine($"Poiyomi mats (outside _PoiyomiShaders): total={poi}, locked={locked}");

        EditorSceneManager.OpenScene("Assets/_JungleMomentum/Scenes/JungleHub.unity", OpenSceneMode.Single);
        var prov = Object.FindAnyObjectByType<JungleMomentum.Physics.ArenaGeometryProvider>();
        if (prov != null && prov.Geometry != null)
        {
            sb.AppendLine($"Hub Spawn={prov.SpawnPosition}, Yaw={prov.SpawnYawRad * Mathf.Rad2Deg:F1}");
            sb.AppendLine($"Hub Boxes={prov.Geometry.Boxes.Count}, Ramps={prov.Geometry.Ramps.Count}, Poles={prov.Geometry.Poles.Count}, Pads={prov.Geometry.LaunchPads.Count}");
            foreach (var b in prov.Geometry.Boxes)
                sb.AppendLine($"  Box {b.Id}: X=[{b.MinX:F1},{b.MaxX:F1}] Y=[{b.MinY:F1},{b.MaxY:F1}] Z=[{b.MinZ:F1},{b.MaxZ:F1}] yaw={b.YawDeg:F1}");
            foreach (var r in prov.Geometry.Ramps)
                sb.AppendLine($"  Ramp {r.Id}: X=[{r.MinX:F1},{r.MaxX:F1}] Z=[{r.MinZ:F1},{r.MaxZ:F1}] Y=[{r.BaseY:F1},{r.TopY:F1}]");
            foreach (var p in prov.Geometry.Poles)
                sb.AppendLine($"  Pole {p.Id}: ({p.X:F1},{p.Y:F1},{p.Z:F1}) h={p.Height:F1}");
        }
        var npcs = Object.FindObjectsByType<JungleMomentum.Player.HubCharacterStandNpc>(FindObjectsInactive.Include);
        sb.AppendLine($"HubCharacterStandNpc count={npcs.Length}");
        foreach (var n in npcs) sb.AppendLine($"  NPC: {n.gameObject.name} parent={n.transform.parent?.name}");

        var solMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_JungleMomentum/Art/Materials/Temple/Mat_TemplePole.mat");
        if (solMat != null) sb.AppendLine($"Mat_TemplePole shader={solMat.shader?.name}, color={solMat.color}");

        return sb.ToString();
    }
}
