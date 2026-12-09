// Assets/Scripts/Editor/MakePetal.cs   ← 必须放 Editor 文件夹！
using UnityEditor;
using UnityEngine;

public class MakePetal
{
    [MenuItem("Tools/生成樱花花瓣贴图")]
    static void Make()
    {
        int s = 64;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x - s / 2f) / (s / 2f);
                float v = (y - s / 2f) / (s / 2f);
                float narrow = Mathf.Lerp(0.35f, 1f, (v + 1f) * 0.5f);       // 上宽下尖
                float d = (u * u) / (narrow * narrow) + v * v;
                float notch = Mathf.Clamp01(1f - Mathf.Abs(u) * 3f) * Mathf.Clamp01(v - 0.75f) * 2f;
                d += notch * 1.2f;                                           // 顶端凹口
                tex.SetPixel(x, y, d <= 1f
                    ? new Color(1f, 0.78f, 0.84f, Mathf.Clamp01((1f - d) * 4f))
                    : Color.clear);
            }
        tex.Apply();

        var dir = System.IO.Path.Combine(Application.dataPath, "UI");
        System.IO.Directory.CreateDirectory(dir);
        var path = System.IO.Path.Combine(dir, "Petal_Sakura.png");
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.Refresh();

        var imp = AssetImporter.GetAtPath("Assets/UI/Petal_Sakura.png") as TextureImporter;
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Sprite;   // ⭐ 必须
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
        }
        Debug.Log("✔ 已生成 Assets/UI/Petal_Sakura.png");
    }
}