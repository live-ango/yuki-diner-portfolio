using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class Guest : MonoBehaviour
{
    public static Guest I;                       // 最近一位（调试用）
    public static readonly List<Guest> All = new List<Guest>();

    [Header("引用")]
    public TMP_Text orderText;
    public Slider patienceBar;
    public GameObject faceRoot;                  // 头顶表情两层（可空）

    [Header("节奏")]
    public float orderingSeconds = 2f;           // 「下单中」持续
    public float eatSeconds = 1.6f;              // 吃饭时长
    public float paySeconds = 1.2f;             // 「美味！+$」停留（原 0.6 太快看不清）
    public float failHoldSeconds = 2f;           // ★ 「-_-||」保持时长
    public float leaveSpeed = 1.5f;              // ★ 离店走动速度
    public float leaveDistance = 6f;             // ★ 往门口（左）走多远销毁

    [Header("头顶菜图标")]
    public float iconWorldSize = 0.45f;          // 头顶图标的世界尺寸
    public float iconRowHeight = 1.55f;          // 头顶图标离地高度

    // ---- 运行时 ----
    public Order myOrder;
    public bool orderPlaced;                     // ★ 已推到点菜板
    public bool eating, done, left;

    RestaurantScene scene;
    float patience = 999f, patienceMax = 999f;
    bool patienceRunning;                         // ★ 只有「等待」阶段才掉耐心
    bool leaving;                                 // ★ 已在离场，防重入

    // ---- 表现力 ----
    SpriteRenderer body;                          // Circle 子物体 = 身体
    Transform bodyT;
    Vector3 bodyBasePos;
    Color bodyBaseColor = Color.white;
    float bobPhase;
    int lastTier = -1;
    TMP_Text emojiPop;                            // 预制体里的第二行字（原闲置，现做表情）
    GameObject orderIcons;                        // 头顶点的菜图标组

    void Awake()
    {
        All.Add(this);
        if (!I) I = this;

        var sr = GetComponentInChildren<SpriteRenderer>();
        if (sr) { body = sr; bodyT = sr.transform; bodyBasePos = bodyT.localPosition; }
        if (bodyT) AddFace();                        // ★ 圆身子加眼睛嘴巴，别再像散落粒子

        var cv = GetComponentInChildren<Canvas>(true);
        if (cv)
            foreach (var t in cv.GetComponentsInChildren<TMP_Text>(true))
                if (t.name == "EmojiPop") { emojiPop = t; break; }
    }

    void OnDestroy()
    {
        All.Remove(this);                        // 只进不出会让列表全是假 null
        if (I == this) I = null;
    }

    // ============ 生成后由 RestaurantScene 调 ============
    public void Init(RestaurantScene sc, Order o)
    {
        scene = sc; myOrder = o;
        orderPlaced = false; eating = false; done = false; left = false; leaving = false;
        patience = o != null ? o.patienceSeconds : 30f;
        patienceMax = patience;
        patienceRunning = false;
        bobPhase = Random.Range(0f, 6.283f);
        lastTier = -1;

        if (patienceBar) { patienceBar.minValue = 0f; patienceBar.maxValue = 1f; patienceBar.value = 1f; }

        // ★ 表现力：随机体色 + 身高；VIP 金色放大，加急红色（与订单文字同色）
        float scale = Random.Range(0.92f, 1.15f);
        if (o != null && o.vip) scale += 0.12f;
        transform.localScale = Vector3.one * scale;

        if (body)
        {
            if (o != null && o.vip)
                bodyBaseColor = new Color(1f, 0.78f, 0.28f);          // VIP：金色
            else if (o != null && o.rush)
                bodyBaseColor = new Color(1f, 0.42f, 0.36f);          // 加急：红色（醒目）
            else
            {
                float h = Random.Range(0f, 1f);
                bodyBaseColor = Color.HSVToRGB(h, Random.Range(0.35f, 0.62f), Random.Range(0.82f, 1f));
            }
            body.color = bodyBaseColor;
        }

        if (orderText)
        {
            if (o != null && o.vip)        orderText.color = new Color(1f, 0.8f, 0.2f);
            else if (o != null && o.rush)  orderText.color = new Color(1f, 0.42f, 0.36f);
            else                           orderText.color = Color.white;
        }
        if (emojiPop) emojiPop.text = "";

        BuildOrderIcons(o);

        SetText(o != null && o.vip ? "VIP 下单中"
              : o != null && o.rush ? "加急 下单中" : "下单中");
        StartCoroutine(OrderingFlow());
    }

    // ★ 给纯色圆身子加一张简笔脸：两眼一嘴，让客人一眼看得出是"人"，而不是漂浮粒子。
    void AddFace()
    {
        var ink = new Color(0.28f, 0.20f, 0.16f, 1f);
        FaceDot("Eye_L", new Vector2(-0.20f, 0.13f), new Vector2(0.10f, 0.14f), ink);
        FaceDot("Eye_R", new Vector2( 0.20f, 0.13f), new Vector2(0.10f, 0.14f), ink);
        FaceDot("Mouth",  new Vector2( 0.00f,-0.13f), new Vector2(0.26f, 0.07f), ink);
    }

    void FaceDot(string name, Vector2 pos, Vector2 scale, Color color)
    {
        var go = new GameObject(name, typeof(SpriteRenderer));
        go.transform.SetParent(bodyT, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, -0.01f);
        go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = WhiteSquare;
        sr.color = color;
        sr.sortingOrder = body ? body.sortingOrder + 1 : 1;
    }

    // ★ 头顶亮出点的菜：有图标显示图标，没生成图标退化成菜卡占位色块
    void BuildOrderIcons(Order o)
    {
        if (orderIcons) Destroy(orderIcons);
        if (o == null || o.dishes == null || o.dishes.Count == 0) return;

        orderIcons = new GameObject("OrderIcons");
        orderIcons.transform.SetParent(transform, false);
        orderIcons.transform.localPosition = new Vector3(0f, iconRowHeight, 0f);

        int n = o.dishes.Count;
        float gap = iconWorldSize + 0.12f;
        for (int i = 0; i < n; i++)
        {
            var d = o.dishes[i];
            var go = new GameObject("DishIcon");
            go.transform.SetParent(orderIcons.transform, false);
            go.transform.localPosition = new Vector3((i - (n - 1) * 0.5f) * gap, 0f, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 12;
            if (d != null && d.icon)
            {
                sr.sprite = d.icon;
                // 用导入器真实 PPU 折算：1024px @ PPU256 = 4 世界单位 → 缩到 iconWorldSize
                float units = d.icon.rect.width / Mathf.Max(1f, d.icon.pixelsPerUnit);
                go.transform.localScale = Vector3.one * (iconWorldSize / Mathf.Max(0.01f, units));
            }
            else
            {
                sr.sprite = WhiteSquare;
                sr.color = d != null ? d.tint : Color.white;     // 无图标时的菜卡占位色
                go.transform.localScale = Vector3.one * (iconWorldSize * 0.7f);
            }
        }
    }

    static Sprite _white;
    static Sprite WhiteSquare
    {
        get
        {
            if (_white == null)
            {
                var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
                var px = new Color32[64];
                for (int i = 0; i < 64; i++) px[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(px);
                tex.Apply();
                _white = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 8f);
            }
            return _white;
        }
    }

    // ①→② 下单中 2 秒 → 等待 → 推点菜板（客人才是订单唯一所有者）
    IEnumerator OrderingFlow()
    {
        yield return new WaitForSeconds(orderingSeconds);
        if (left) yield break;

        SetText("等待");                          // ② 头顶变「等待」
        patienceRunning = true;                   // 从这一刻起才开始掉耐心 ⭐

        if (myOrder != null && !orderPlaced)
        {
            orderPlaced = true;
            if (scene) scene.PublishOrder(myOrder);   // ② 同时右上角亮这一单
        }
    }

    void Update()
    {
        if (left) return;

        if (patienceRunning && !eating && !done)
        {
            patience -= Time.deltaTime;
            if (patienceBar) patienceBar.value = Mathf.Clamp01(patience / patienceMax);

            // ★ 表现力：耐心分档表情 + 浮动 / 濒临跑单抖动
            int tier = patience > patienceMax * 0.5f ? 2
                     : patience > patienceMax * 0.25f ? 1 : 0;
            if (tier != lastTier) { lastTier = tier; ApplyFace(tier); }
            AnimateBody(tier);

            if (patience <= 0f) RunAway();
        }
        else if (bodyT && bodyT.localPosition != bodyBasePos)
        {
            bodyT.localPosition = bodyBasePos;    // 非等待状态：身体归位
        }
    }

    void ApplyFace(int tier)
    {
        if (!emojiPop) return;
        emojiPop.text = tier >= 2 ? "^o^" : tier == 1 ? "⊙_⊙" : ">_<";
        emojiPop.color = tier >= 2 ? new Color(0.55f, 0.85f, 0.45f)
                        : tier == 1 ? new Color(1f, 0.8f, 0.3f)
                                    : new Color(1f, 0.4f, 0.35f);
    }

    void AnimateBody(int tier)
    {
        if (bodyT == null) return;
        if (tier <= 0)
        {
            // 濒临跑单：左右抖 + 脸色红闪
            bodyT.localPosition = bodyBasePos + new Vector3(Mathf.Sin(Time.time * 34f) * 0.045f, 0f, 0f);
            if (body)
                body.color = Color.Lerp(bodyBaseColor, new Color(1f, 0.35f, 0.3f),
                                        (Mathf.Sin(Time.time * 10f) + 1f) * 0.25f);
        }
        else
        {
            // 等待时轻微上下浮动
            bodyT.localPosition = bodyBasePos + Vector3.up * (Mathf.Sin(Time.time * 3f + bobPhase) * 0.05f);
            if (body) body.color = bodyBaseColor;
        }
    }

    // ============ 厨房做好 → 调用 ============
    public void StartEat()
    {
        if (eating || done || left) return;
        eating = true;
        patienceRunning = false;                  // 停表，不再跑单
        if (patienceBar) patienceBar.value = 1f;
        if (bodyT) { bodyT.localPosition = bodyBasePos; bodyT.localRotation = Quaternion.identity; }
        if (body) body.color = bodyBaseColor;
        if (emojiPop) emojiPop.text = "";
        StartCoroutine(EatFlow());
    }

    // ③ 时限内做完 → 「美味！」→ 付钱 → 搞定 → 走人
    IEnumerator EatFlow()
    {
        SetText("^_^");                           // 先给个笑脸
        if (faceRoot) faceRoot.SetActive(true);

        // ★ 吃饭小动画：摇头晃脑吃 eatSeconds 秒
        float t0 = Time.time;
        while (Time.time - t0 < eatSeconds)
        {
            if (bodyT != null)
                bodyT.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin((Time.time - t0) * 9f) * 12f);
            yield return null;
        }
        if (bodyT != null) bodyT.localRotation = Quaternion.identity;

        Pay();                                    // 头顶「+$38」，交付制记账在下面
        yield return new WaitForSeconds(paySeconds);   // 停 1.2 秒，看得清

        done = true;
        if (myOrder != null && OrderBoard.I)
            OrderBoard.I.Complete(myOrder.id);    // 板子那行 →「搞定！」

        yield return Leave(false);                // ★ 起身走人，不再原地蒸发
    }

    void Pay()
    {
        if (left) return;
        int price = myOrder != null ? myOrder.Bill : 0;   // ★ 唯一账单口径（含 VIP/加急乘数）

        // ★ 交付制记账：指标 + 金币走关卡账本（唯一入口），钱包走 GameManager 供 HUD 展示
        if (LevelRunner.I) LevelRunner.I.AddEarned(price);
        if (GameManager.I) GameManager.I.AddMoney(price);

        CoinFX.Play(transform.position, price, LevelRunner.I ? LevelRunner.I.Combo : 1);
        SetText("美味！");
    }

    // ④ 超时没做 → 「-_-||」→ 停 2 秒 → 「跑单」→ 走人
    void RunAway()
    {
        if (left || eating || done) return;
        left = true;
        patienceRunning = false;
        if (body) body.color = new Color(0.95f, 0.45f, 0.4f);
        if (bodyT) bodyT.localPosition = bodyBasePos;
        if (emojiPop) emojiPop.text = "";
        StartCoroutine(RunAwayFlow());
    }

    IEnumerator RunAwayFlow()
    {
        SetText("-_-||");                         // ④ 先摆臭脸
        if (patienceBar) patienceBar.value = 0f;

        if (myOrder != null && OrderBoard.I)
            OrderBoard.I.Fail(myOrder.id);        // 板子那行 →「跑单」

        if (scene) scene.ReleaseSeat(this);       // 立刻腾出站位，下一位顺序补上

        yield return new WaitForSeconds(failHoldSeconds);   // ★ 保持 2 秒

        SetText("跑单");                          // ⑤ 再变「跑单」
        yield return new WaitForSeconds(0.5f);

        yield return Leave(true);                 // ⑥ 离开
    }

    // ★ 统一离场出口：走动 → 出画面 → 销毁
    IEnumerator Leave(bool angry)
    {
        left = true;
        if (leaving) yield break;
        leaving = true;
        patienceRunning = false;

        if (!angry) SetText("走了~");
        if (scene) scene.ReleaseSeat(this);       // 幂等，腾两次无害

        float t = 0f;
        var start = transform.position;
        var end = start + new Vector3(-leaveDistance, 0f, 0f);   // 往门口（左）走

        while (t < 1f)
        {
            if (this == null) yield break;        // 被清场销毁时安全退出
            t += Time.deltaTime * leaveSpeed;
            transform.position = Vector3.Lerp(start, end, Mathf.Clamp01(t));
            yield return null;
        }

        if (this != null) Destroy(gameObject);    // 全工程唯一销毁点
    }

    void SetText(string s) { if (orderText) orderText.text = s; }

    // ---- 静态：给 OrderBoard 按 orderId 找人 ----
    public static void StartEatById(int id)
    {
        foreach (var g in All)
            if (g && g.myOrder != null && g.myOrder.id == id) { g.StartEat(); return; }
    }
}
