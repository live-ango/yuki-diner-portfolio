using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// 金币特效：帧①起飞 → 帧②飞行 → 帧③峰值 → 帧④汇聚 → 帧⑤入袋，一条协程串起。
/// 用法：场景建空物体 _FX 挂本脚本；再建 WalletAnchor 空物体（不在 Canvas 下）拖进 wallet 槽。
/// 调用：CoinFX.Play(transform.position, price, combo);   // 放在 Guest.Pay() 里，只调一次
/// </summary>
public class CoinFX : MonoBehaviour
{
    public static CoinFX I;

    [Header("落点：场景空物体，禁止放 Canvas 下")]
    public Transform wallet;                 // ★ 世界坐标，避免 UI 像素 / 世界坐标混算
    public TMP_Text walletText;              // 可选：左上角 $0 那个文字，用于弹跳

    [Header("节奏")]
    public float flySeconds   = 0.55f;      // 单枚金币飞行时长
    public int   coinCount    = 6;          // 金币数量
    public float spread       = 0.8f;       // 起飞爆开半径
    public float arcHeight    = 1.6f;       // 抛物线抬高
    public float floatSeconds = 0.9f;       // 飘字存活
    public float floatRise    = 1.2f;       // 飘字上升距离

    [Header("外观")]
    public Color coinColor = new Color(1f, 0.82f, 0.2f);
    public Color textColor = new Color(1f, 0.72f, 0.1f);

    void Awake() { I = this; }

    // ================= 唯一入口 =================
    public static void Play(Vector3 worldFrom, int amount, int combo = 1)
    {
        if (I == null) { Debug.LogWarning("[CoinFX] 场景里没有挂 CoinFX 的 _FX 物体"); return; }
        I.StartCoroutine(I.Flow(worldFrom, amount, combo));
    }

    IEnumerator Flow(Vector3 from, int amount, int combo)
    {
        Vector3 end = wallet ? wallet.position : from + new Vector3(-5f, 2f, 0f);
        int n = Mathf.Max(1, coinCount);

        // 帧① 起飞：飘字 + 金币爆开
        SpawnFloatText(from + Vector3.up * 1.1f, "+$" + amount);
        for (int i = 0; i < n; i++)
        {
            float a = 360f / n * i + Random.Range(-12f, 12f);
            var dir = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad), 0f);
            var burst = from + dir * spread * Random.Range(0.6f, 1.1f) + Vector3.up * 0.6f;
            StartCoroutine(CoinFly(burst, end, i * 0.02f, i));
        }

        // 帧⑤ 入袋：等全部金币落地（单枚 dur 有 ±15% 随机，留余量）
        yield return new WaitForSeconds(flySeconds * 1.25f);
        Spark(end);                 // 入袋冲击波
        PunchWallet();              // 钱数放大弹回
        Sfx.PlayRise("coin", Mathf.Max(1, combo));   // ★ 连击音高递增，越忙越"叮铃"
    }

    // ============ 单枚金币：①→②→③→④ 全在这一个协程里 ============
    IEnumerator CoinFly(Vector3 start, Vector3 end, float delay, int seed)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);

        // 帧① Spawn：零美术资源，球体压扁成金币片
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Coin";
        Destroy(go.GetComponent<Collider>());                 // 不挡射线
        var mr = go.GetComponent<MeshRenderer>();
        var sh = Shader.Find("Sprites/Default");
        mr.material = new Material(sh ? sh : Shader.Find("Unlit/Color")) { color = coinColor };
        mr.sortingOrder = 100;
        // 不设 layer：没建 UI Layer 时 NameToLayer("UI") 会返回 -1

        var r = go.transform;
        r.position = start;
        r.localScale = new Vector3(0.26f, 0.26f, 0.06f);

        var mid = Vector3.Lerp(start, end, 0.5f) + Vector3.up * arcHeight;
        float t = 0f, dur = flySeconds * Random.Range(0.85f, 1.15f);
        bool sparked = false;

        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            float u = 1f - k;

            // 帧② 飞行 + 帧③ 峰值：二次贝塞尔 = 天然抛物线
            var pos = u * u * start + 2f * u * k * mid + k * k * end;

            // 帧④ 汇聚：过 60% 后额外向钱袋吸拢，越近越快
            if (k > 0.6f)
                pos = Vector3.Lerp(pos, end, Mathf.SmoothStep(0f, 1f, (k - 0.6f) / 0.4f));

            r.position = pos;
            r.Rotate(0f, (720f + seed * 60f) * Time.deltaTime, 0f);        // 翻面旋转
            r.localScale = new Vector3(0.26f, 0.26f, 0.06f) * (1f - 0.45f * k); // 越近越小

            // 帧③ 峰值那一瞬：星芒爆发
            if (!sparked && k >= 0.5f) { sparked = true; Spark(mid); }

            yield return null;
        }

        Destroy(go);
    }

    // ============ 飘字「+$37」 ============
    void SpawnFloatText(Vector3 at, string s)
    {
        var go = new GameObject("FloatText");
        go.transform.position = at;
        var tmp = go.AddComponent<TextMeshPro>();   // ★ 具体类；TMP_Text 是抽象类不能 AddComponent
        tmp.text = s;
        tmp.fontSize = 4f;                          // 世界空间单位，不是 UI 的 72
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = textColor;
        tmp.outlineWidth = 0.25f;
        tmp.outlineColor = Color.white;
        tmp.rectTransform.sizeDelta = new Vector2(2.2f, 0.6f);
        tmp.GetComponent<MeshRenderer>().sortingOrder = 102;
        StartCoroutine(FloatUp(tmp, go.transform));
    }

    IEnumerator FloatUp(TMP_Text tmp, Transform t)
    {
        float d = 0f;
        var p0 = t.position;
        while (d < floatSeconds)
        {
            d += Time.deltaTime;
            float k = d / floatSeconds;
            t.position = p0 + Vector3.up * floatRise * k;
            tmp.color = new Color(textColor.r, textColor.g, textColor.b, 1f - k * k);
            yield return null;
        }
        Destroy(tmp.gameObject);
    }

    // ★ 星芒专用材质：默认粒子材质在有些渲染管线下会渲染成洋红小方块，
    //   这里显式给一张圆形软边纹理 + Sprites/Default，星芒变成淡黄小圆点。
    static Material sparkMat;
    static Material SparkMaterial
    {
        get
        {
            if (sparkMat) return sparkMat;
            var sh = Shader.Find("Sprites/Default");
            sparkMat = new Material(sh ? sh : Shader.Find("Unlit/Color"));
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var px = new Color32[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 16f;
                    px[y * 32 + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(1f - d) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            sparkMat.mainTexture = tex;
            return sparkMat;
        }
    }

    // ============ 星芒（峰值 + 入袋各炸一次）============
    void Spark(Vector3 at)
    {
        var go = new GameObject("Spark");
        go.transform.position = at;
        var ps = go.AddComponent<ParticleSystem>();
        var m = ps.main;
        m.loop = false;
        m.startLifetime = 0.28f; m.startSpeed = 2.2f;
        m.startSize = 0.09f; m.startColor = coinColor; m.maxParticles = 10;
        var em = ps.emission; em.enabled = false;      // 只靠 Emit，不自动喷
        var pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.material = SparkMaterial;                   // ★ 不再用默认材质，避免洋红方块
        pr.sortingOrder = 101;
        ps.Emit(8);
        Destroy(go, 0.5f);
    }

    // ============ 帧⑤ 钱袋弹跳 ============
    Coroutine punchCo;
    void PunchWallet()
    {
        if (!walletText) walletText = FindCashText();
        if (!walletText) return;
        if (punchCo != null) StopCoroutine(punchCo);
        punchCo = StartCoroutine(Punch(walletText.rectTransform));
    }

    IEnumerator Punch(RectTransform t)
    {
        float d = 0f;
        while (d < 0.28f)
        {
            d += Time.unscaledDeltaTime;
            float k = Mathf.Sin(d / 0.28f * Mathf.PI);   // 0→1→0
            t.localScale = Vector3.one * (1f + 0.35f * k);
            yield return null;
        }
        t.localScale = Vector3.one;
    }

    TMP_Text FindCashText()
    {
        foreach (var t in FindObjectsOfType<TMP_Text>(true))
            if (t.name.Contains("Cash")) return t;
        return null;
    }
}
