using System;
using System.Collections.Generic;
using System.Linq;

// 一张订单。故意不引用 Guest / RestaurantScene，避免「类还没建就编译报错」。
// 订单和客人的对应关系由 id 在 RestaurantScene 里查，逻辑一样，编译零依赖。
public class Order
{
    public int id;
    public List<Dish> dishes = new();
    public float patienceSeconds = 45f;

    // ★ 随机事件标记（RestaurantScene.MakeOrder 里掷骰子）
    public bool vip;                    // VIP 金主：账单 ×1.5
    public bool rush;                   // 加急单：耐心 ×0.6、账单 ×1.3
    public float billMultiplier = 1f;   // 账单乘数（VIP/加急叠加后一次生效）

    /// <summary>账单（含事件乘数）。Guest.Pay 交付记账走这里，全工程唯一口径。</summary>
    public int Bill => (int)Math.Round(dishes.Sum(d => d.price) * billMultiplier,
                                       MidpointRounding.AwayFromZero);
}
