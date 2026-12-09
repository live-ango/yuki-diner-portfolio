using System.Collections.Generic;
using UnityEngine;

// 挂在 Restaurant 空物体上：刷客 → 排队（固定站位）→ 离场 → 原位补人
// 座位/后厨投递等旧链路已随死代码清理移除；客人全程由 Guest 自带协程驱动。
public class RestaurantScene : MonoBehaviour
{
    public static RestaurantScene I { get; private set; }

    [Header("挂点（拖场景里的空物体）")]
    public Transform queueAnchor;     // 0 号站位，往右按 queueGap 排开
    public Transform guestRoot;       // 刷出来的客人挂这里

    [Header("看板（拖 Hierarchy 里的 OrderBoard）")]
    public OrderBoard orderBoard;

    [Header("预制体")]
    public Guest guestPrefab;

    // ★ 改 public：LevelRunner 换关 / 结算清场时要动它
    public readonly List<Guest> queue = new();   // 固定长度 = maxGuests，null = 空位

    [Header("节奏")]
    public float spawnInterval = 2f;       // 每补一位的间隔（错开用）
    public int maxGuests = 5;              // ★ 同时最多几位（= 站位总数，关卡会改）
    public float respawnDelay = 1.0f;      // 客人离场后空位冷却多久再补
    public float queueGap = 2.4f;          // 站位间距

    [Header("随机事件")]
    [Range(0f, 1f)] public float vipChance = 0.15f;   // VIP 金主（账单×1.5）
    [Range(0f, 1f)] public float rushChance = 0.12f;  // 加急单（耐心×0.6、账单×1.3）
    public float peakMin = 15f;            // 高峰开始时间区间（秒，自关卡起）
    public float peakMax = 45f;
    public float peakSeconds = 12f;        // 高峰持续时长

    float[] slotNext;                      // 每个站位下次可补人的时间
    float peakStart = float.MaxValue, peakEnd = float.MaxValue;
    bool peakAnnounced;

    // ★ 高峰时段补人节奏 ×2（客人来得更快）
    float CurrentSpawnInterval =>
        (Time.time >= peakStart && Time.time < peakEnd) ? spawnInterval * 0.5f : spawnInterval;

    // ★ 关卡闸：关卡没在跑就完全不刷客
    bool LevelActive
    {
        get { return LevelRunner.I == null || LevelRunner.I.Running; }
    }

    // ============ 生命周期 ============
    void Awake() { I = this; }

    // ============ 刷客：固定站位，谁走了补谁 ============
    void Update()
    {
        if (GameManager.I == null) return;
        if (!LevelActive) return;          // ★ 关卡没跑 / 已结算 → 不刷客

        EnsureSlots();
        for (int i = 0; i < queue.Count; i++)
        {
            if (queue[i])                                  // 这位还在场（含离场动画）→ 压住该位
            {
                slotNext[i] = Time.time + respawnDelay;
                continue;
            }
            if (Time.time < slotNext[i]) continue;         // 空位冷却中
            slotNext[i] = Time.time + CurrentSpawnInterval;    // 先占住时间，生成失败也等一轮
            queue[i] = SpawnAt(i);                         // 只在原坐标补一位
        }

        // ★ 客流高峰开始的一瞬：顶部飘字提醒
        if (!peakAnnounced && Time.time >= peakStart && Time.time < peakEnd)
        {
            peakAnnounced = true;
            if (LevelRunner.I) LevelRunner.I.Banner("客流高峰！客人来得更快了", 2.5f);
        }
    }

    // 保证 queue / slotNext 都是 maxGuests 长度；首次错开时间 → 逐渐站满
    void EnsureSlots()
    {
        int n = Mathf.Max(1, maxGuests);
        while (queue.Count < n) queue.Add(null);                   // 补空位
        while (queue.Count > n) queue.RemoveAt(queue.Count - 1);   // 上限调小也安全

        if (slotNext == null || slotNext.Length != n)
        {
            slotNext = new float[n];
            for (int i = 0; i < n; i++)
                slotNext[i] = Time.time + i * spawnInterval;       // 0号先来，逐个错开
        }
    }

    // ★ 关卡换关 / 结算清场时调用：清站位计时 + 清残留客人（防止一帧刷满 / 叠人）
    public void ResetQueue()
    {
        // true = 连失活的也找，避免上一关离场动画中的客人残留
        foreach (var g in FindObjectsOfType<Guest>(true))
            if (g && g.gameObject != null) Destroy(g.gameObject);
        queue.Clear();
        slotNext = null;                   // ★ 逼 EnsureSlots 重新错开时间
        UnityEngine.Debug.Log("[餐厅] 站位已重置，上限 " + maxGuests + " 位");
    }

    // 在指定站位生成一位客人；失败返回 null（不占人，下一轮重试）
    Guest SpawnAt(int slot)
    {
        if (guestPrefab == null || queueAnchor == null) return null;

        var o = MakeOrder();
        if (o == null || o.dishes == null || o.dishes.Count == 0) return null;

        var p = queueAnchor.position;
        var parent = guestRoot ? guestRoot : transform;
        var g = Instantiate(guestPrefab, parent);
        g.name = "Guest_" + o.id;

        // ★ 坐标只由站位号决定，永不 reflow → 绝不和别人叠
        g.transform.position = new Vector3(p.x + slot * queueGap, p.y, p.z);
        g.Init(this, o);
        return g;
    }

    // ============ 订单 ============
    // 一位客人随机点 1~3 份（只从已解锁的前 N 道菜里点）
    Order MakeOrder()
    {
        var menu = GameManager.I != null ? GameManager.I.menu : null;
        if (menu == null || menu.Count == 0) return null;      // ★ 不发空单

        var pool = new List<Dish>();
        foreach (var d in menu) if (d) pool.Add(d);            // 剔掉没拖满的 null

        // ★ 关卡限定：只从已解锁的前 N 道菜里点（防客人点到未解锁的菜）
        var cs = CounterScene.I;
        if (cs != null && cs.activeMenuCount > 0 && cs.activeMenuCount < pool.Count)
            pool = pool.GetRange(0, cs.activeMenuCount);

        if (pool.Count == 0) return null;

        int cnt = UnityEngine.Random.Range(1, Mathf.Min(3, pool.Count) + 1);

        var o = new Order { id = GameManager.I.TakeOrderId() };

        for (int i = 0; i < cnt; i++)                          // 洗牌取前 cnt 个，不重复
        {
            int j = UnityEngine.Random.Range(i, pool.Count);
            var tmp = pool[i]; pool[i] = pool[j]; pool[j] = tmp;
            o.dishes.Add(pool[i]);
        }

        // ★ 耐心交给关卡公式：第1关 1道16s/2道20s/3道24s
        int lv = LevelRunner.I ? LevelRunner.I.Level : 1;
        o.patienceSeconds = LevelConfig.Patience(lv, cnt);

        // ★ 随机事件：VIP 金主（账单×1.5）/ 加急单（耐心×0.6、账单×1.3）
        if (UnityEngine.Random.value < vipChance)
        { o.vip = true; o.billMultiplier *= 1.5f; }
        else if (UnityEngine.Random.value < rushChance)
        { o.rush = true; o.patienceSeconds *= 0.6f; o.billMultiplier *= 1.3f; }

        return o;
    }

    /// <summary>每关开始时由 LevelRunner 调用：随机安排一段客流高峰</summary>
    public void SchedulePeak()
    {
        peakStart = Time.time + UnityEngine.Random.Range(peakMin, peakMax);
        peakEnd = peakStart + peakSeconds;
        peakAnnounced = false;
    }

    // 客人下单 → 上板（只有「有客人认领」的单才准上，挡幽灵单）
    public void PublishOrder(Order o)
    {
        if (o == null || orderBoard == null) return;

        bool owned = false;
        foreach (var g in Guest.All)
            if (g && !g.left && g.myOrder != null && g.myOrder.id == o.id)
            { owned = true; break; }
        if (!owned) return;

        orderBoard.AddOrder(o);      // 去重交给 AddOrder 自己管
    }

    // ============ 队列维护 ============
    // ★ 不做 Remove：固定站位由 queue[i] = null 表示空位，下标 = 站位号
    public void RemoveFromQueue(Guest g)
    {
        if (g == null) return;
        for (int i = 0; i < queue.Count; i++)
            if (queue[i] == g) { queue[i] = null; return; }
    }

    // ★ 客人离场（吃完走人 / 跑单）时调：腾出他的站位，过一轮补新人
    public void ReleaseSeat(Guest g)
    {
        if (g == null) return;
        RemoveFromQueue(g);
    }
}
