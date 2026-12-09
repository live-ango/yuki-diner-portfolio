#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// VIP / 加急外观快速测试：Play 模式下点菜单，直接在 0/1 号站位各刷一位。
/// 0 号 = VIP（金色 + 放大 + 账单 ×1.5），1 号 = 加急（红色身体 + 红色文字 + 耐心 ×0.6）。
/// 菜单：Diner/测试 VIP 与加急外观
/// </summary>
public static class VipRushTest
{
    [MenuItem("Diner/测试 VIP 与加急外观")]
    static void Test()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogWarning("[VIP/加急测试] 请先进入 Play 模式再点");
            return;
        }
        var sc = Object.FindFirstObjectByType<RestaurantScene>();
        if (!sc || !sc.guestPrefab || !sc.queueAnchor)
        {
            Debug.LogWarning("[VIP/加急测试] 场景里找不到 RestaurantScene / guestPrefab / queueAnchor");
            return;
        }
        var gm = GameManager.I;
        if (gm == null || gm.menu == null || gm.menu.Count == 0)
        {
            Debug.LogWarning("[VIP/加急测试] GameManager.menu 为空，先在场景里拖几道菜");
            return;
        }

        sc.ResetQueue();                 // 清掉残留客人，避免和现有排队者叠在一起
        var pool = new List<Dish>();
        foreach (var d in gm.menu) if (d) pool.Add(d);
        var counter = CounterScene.I;
        if (counter != null && counter.activeMenuCount > 0 && counter.activeMenuCount < pool.Count)
            pool = pool.GetRange(0, counter.activeMenuCount);
        if (pool.Count == 0)
        {
            Debug.LogWarning("[VIP/加急测试] 当前可用菜单为空");
            return;
        }

        Spawn(sc, gm, pool[0], 0, true, false);
        if (pool.Count > 1) Spawn(sc, gm, pool[1], 1, false, true);

        Debug.Log("[VIP/加急测试] 0号=VIP（金色放大），1号=加急（红色身体+红字）；2 秒后头顶文字应变为「等待」");
    }

    static void Spawn(RestaurantScene sc, GameManager gm, Dish dish, int slot, bool vip, bool rush)
    {
        var o = new Order
        {
            id = gm.TakeOrderId(),
            vip = vip,
            rush = rush,
            billMultiplier = vip ? 1.5f : (rush ? 1.3f : 1f),
            patienceSeconds = LevelConfig.Patience(1, 1) * (rush ? 0.6f : 1f),
        };
        o.dishes.Add(dish);

        var anchor = sc.queueAnchor.position;
        var parent = sc.guestRoot ? sc.guestRoot : sc.transform;
        var g = Object.Instantiate(sc.guestPrefab, parent);
        g.name = "Guest_Test_" + (vip ? "VIP" : "Rush");
        g.transform.position = new Vector3(anchor.x + slot * sc.queueGap, anchor.y, anchor.z);
        g.Init(sc, o);

        while (sc.queue.Count <= slot) sc.queue.Add(null);
        sc.queue[slot] = g;
    }
}
#endif
