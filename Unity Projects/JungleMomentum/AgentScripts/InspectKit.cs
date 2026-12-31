using System.Text;
using UnityEditor;
using UnityEngine;

public static class InspectKit
{
    public static string DumpExistingMats()
    {
        var sb = new StringBuilder();
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/_JungleMomentum/Art/Materials/ImportedURP" });
        foreach (string g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            Material m = AssetDatabase.LoadAssetAtPath<Material>(p);
            Texture baseMap = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            Texture bumpMap = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
            Color col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
            float clip = m.HasProperty("_AlphaClip") ? m.GetFloat("_AlphaClip") : 0f;
            float sm = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0f;
            sb.AppendLine($"{System.IO.Path.GetFileName(p)} | shader={m.shader?.name} | base={AssetDatabase.GetAssetPath(baseMap)} | bump={AssetDatabase.GetAssetPath(bumpMap)} | col={col} | clip={clip} | smooth={sm:F2}");
        }
        return sb.ToString();
    }
}
