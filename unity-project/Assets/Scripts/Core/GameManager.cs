using System.Collections.Generic;
using UnityEngine;

// 全局唯一。挂在 _GameManager 空物体上。
// 所有跨脚本调用都走这里，别在别处直接 ++ 属性（那是之前报错的根源）。
public class GameManager : MonoBehaviour
{
    public static GameManager I { get; private set; }

    [Header("菜单：把 5 个 Dish_xxx.asset 拖进来")]
    public List<Dish> menu = new();

    [Header("经济")]
    public int cash;                      // 钱包总额（HUD 显示用；今日指标账本在 LevelRunner）

    int _orderId = 1000;
    public int TakeOrderId() => ++_orderId;   // 方法，随便调，不会 CS0272

    // 静态事件：外部只能 += / -=，要触发必须走 Fire
    public static event System.Action<int> OnCashChanged;
    public static void FireCashChanged(int n) => OnCashChanged?.Invoke(n);

    void Awake()
    {
        if (I && I != this) { Destroy(gameObject); return; }
        I = this;
        DontDestroyOnLoad(gameObject);
    }

    // 客人吃到餐付钱（Guest.Pay 交付制记账的钱包侧）
    public void AddMoney(int v)
    {
        cash += v;
        FireCashChanged(cash);
    }
}
