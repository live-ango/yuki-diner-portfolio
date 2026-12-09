using TMPro;
using UnityEngine;

/// <summary>
/// 运行时环境搭建器：进游戏自动生成三区装饰（地面 / 墙面 / 招牌 / 灯串 /
/// 盆栽 / 点餐台 / 挂牌 / 货架 / 天气窗），全部纯色 quad + Sprites/Default，
/// 零美术资源，风格与现有简笔画面一致。
/// RuntimeInitializeOnLoadMethod 自启动，无需挂任何场景物体；已建过则跳过。
/// </summary>
public static class DinerDecor
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBuild()
    {
        if (GameObject.Find("DinerDecor_Root")) return;     // 防重复（场景重载）

        var root = new GameObject("DinerDecor_Root");
        BuildRestaurant(root.transform);
        BuildCounter(root.transform);
        BuildStorage(root.transform);

        // 天气窗（餐厅墙上，站在队伍后面）
        var wwGo = new GameObject("WeatherWindow");
        wwGo.transform.SetParent(root.transform, false);
        var ww = wwGo.AddComponent<WeatherWindow>();
        ww.Build(new Vector3(-5.3f, 1.7f, 0f));
    }

    // ================= 纯色 quad 生成器（全工程共用） =================
    public static GameObject Quad(string name, Vector3 pos, Vector2 size, Color color, int order, Transform parent)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Object.Destroy(go.GetComponent<Collider>());          // 装饰不挡射线
        var mr = go.GetComponent<MeshRenderer>();
        var sh = Shader.Find("Sprites/Default");
        mr.material = new Material(sh) { color = color };
        mr.sortingOrder = order;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        return go;
    }

    static TMP_FontAsset _cjk;

    /// <summary>
    /// 世界空间文字用的中文字体：TMP 默认字体（LiberationSans）没有中文字形，
    /// 会渲染成方块。这里复用场景里 UI 文字用的 msyh SDF。
    /// </summary>
    static TMP_FontAsset CjkFont()
    {
        if (_cjk != null) return _cjk;
        foreach (var t in Object.FindObjectsOfType<TMP_Text>(true))
            if (t != null && t.font != null && t.font.name.Contains("msyh")) { _cjk = t.font; break; }
        if (_cjk == null) _cjk = TMP_Settings.defaultFontAsset;   // 兜底：至少别报错
        return _cjk;
    }

    // 世界空间文字（招牌 / 挂牌）
    public static void MakeWorldText(string content, Vector3 pos, float size, Color color, int order, Transform parent)
    {
        var go = new GameObject("Txt_" + content);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.font = CjkFont();                                // ★ 不设的话是 LiberationSans → 中文变方块
        tmp.text = content;
        tmp.fontSize = size;                                 // 世界空间字号
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.rectTransform.sizeDelta = new Vector2(5f, 1.5f);
        tmp.GetComponent<MeshRenderer>().sortingOrder = order;
    }

    // ================= 餐厅区（x ≈ -8） =================
    static void BuildRestaurant(Transform root)
    {
        Quad("R_Wall",   new Vector3(-8f,  2.2f, 0f),  new Vector2(9.2f, 7.0f),  new Color(0.985f, 0.905f, 0.885f), -60, root);
        Quad("R_Skirt",  new Vector3(-8f, -1.05f, 0f),  new Vector2(9.2f, 0.35f), new Color(0.86f, 0.70f, 0.62f),  -59, root);
        Quad("R_Sign",   new Vector3(-8f,  4.35f, 0f),  new Vector2(4.2f, 1.15f), new Color(0.36f, 0.26f, 0.22f),  -58, root);
        MakeWorldText("结城小馆", new Vector3(-8f, 4.35f, 0f), 2.4f, new Color(1f, 0.92f, 0.55f), 50, root);

        // 灯串：横线 + 8 颗暖色小灯
        Quad("R_LampLine", new Vector3(-8f, 3.45f, 0f), new Vector2(7.6f, 0.05f), new Color(0.55f, 0.42f, 0.35f), -57, root);
        for (int i = 0; i < 8; i++)
        {
            float x = -11.6f + i * 1.02f;
            Quad("R_Bulb", new Vector3(x, 3.18f, 0f), new Vector2(0.18f, 0.26f),
                 i % 2 == 0 ? new Color(1f, 0.85f, 0.45f) : new Color(1f, 0.72f, 0.78f), -56, root);
        }

        // 门口盆栽
        Quad("R_Pot",    new Vector3(-11.7f, -1.62f, 0f), new Vector2(0.55f, 0.6f),  new Color(0.78f, 0.45f, 0.35f), -55, root);
        Quad("R_Leaves", new Vector3(-11.7f, -1.02f, 0f), new Vector2(0.75f, 0.65f), new Color(0.42f, 0.72f, 0.50f), -55, root);
    }

    // ================= 点餐台（x ≈ 0） =================
    static void BuildCounter(Transform root)
    {
        Quad("C_Wall",   new Vector3(0f,  2.6f,  0f),  new Vector2(8.6f, 7.6f),  new Color(0.98f, 0.93f, 0.86f),  -60, root);
        Quad("C_Skirt",  new Vector3(0f, -1.05f, 0f),  new Vector2(8.6f, 0.35f), new Color(0.86f, 0.70f, 0.62f), -59, root);

        // 台身 + 台面 + 台上小物
        Quad("C_Body",   new Vector3(0f,  -1.35f, 0f), new Vector2(7.4f, 1.1f),  new Color(0.62f, 0.45f, 0.34f), -50, root);
        Quad("C_Top",    new Vector3(0f,  -0.72f, 0f), new Vector2(7.8f, 0.42f), new Color(0.74f, 0.55f, 0.40f), -49, root);
        Quad("C_Sauce",  new Vector3(0.9f, -0.42f, 0f), new Vector2(0.26f, 0.44f), new Color(0.98f, 0.88f, 0.40f), -48, root);
        Quad("C_Cup",    new Vector3(-1.2f, -0.40f, 0f), new Vector2(0.30f, 0.38f), new Color(0.95f, 0.95f, 0.92f), -48, root);

        // 挂牌（小黑板）—— 字再放大：黑板 3.0x2.0，字号 1.7→2.5、1.35→2.0，
        //   两行 y 拉到 2.55/1.72 避免放大后重叠。
        Quad("C_Board",  new Vector3(0f, 2.15f, 0f), new Vector2(3.0f, 2.0f), new Color(0.30f, 0.42f, 0.34f), -56, root);
        MakeWorldText("今日推荐", new Vector3(0f, 2.55f, 0f), 2.5f, new Color(1f, 0.95f, 0.80f), 51, root);
        MakeWorldText("欢迎光临", new Vector3(0f, 1.72f, 0f), 2.0f, new Color(0.92f, 0.87f, 0.72f, 0.95f), 51, root);

        // 两盏吊灯
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -3.3f : 3.3f;
            Quad("C_LampLine", new Vector3(x, 3.55f, 0f), new Vector2(0.06f, 1.3f), new Color(0.55f, 0.42f, 0.35f), -55, root);
            Quad("C_Lamp",     new Vector3(x, 2.65f, 0f), new Vector2(0.9f, 0.55f), new Color(0.99f, 0.78f, 0.45f), -54, root);
        }
    }

    // ================= 储物角（x ≈ 8，后厨已拆除改为置物架） =================
    static void BuildStorage(Transform root)
    {
        Quad("S_Wall",   new Vector3(8f,  2.2f,  0f),  new Vector2(8.8f, 7.0f),  new Color(0.94f, 0.90f, 0.86f), -60, root);
        Quad("S_Skirt",  new Vector3(8f, -1.05f, 0f),  new Vector2(8.8f, 0.35f), new Color(0.80f, 0.66f, 0.58f), -59, root);

        Quad("S_Shelf1", new Vector3(8f, 0.42f, 0f), new Vector2(3.6f, 0.16f), new Color(0.62f, 0.45f, 0.34f), -52, root);
        Quad("S_Shelf2", new Vector3(8f, 1.72f, 0f), new Vector2(3.6f, 0.16f), new Color(0.62f, 0.45f, 0.34f), -52, root);

        var boxColors = new[]
        {
            new Color(0.90f, 0.60f, 0.50f),
            new Color(0.60f, 0.75f, 0.90f),
            new Color(0.80f, 0.85f, 0.60f),
        };
        for (int i = 0; i < 3; i++)
        {
            Quad("S_BoxA", new Vector3(6.9f + i * 1.1f, 0.82f, 0f), new Vector2(0.62f, 0.60f), boxColors[i],          -51, root);
            Quad("S_BoxB", new Vector3(7.2f + i * 1.1f, 2.10f, 0f), new Vector2(0.62f, 0.50f), boxColors[(i + 1) % 3], -51, root);
        }
    }
}
