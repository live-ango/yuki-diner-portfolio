using UnityEngine;

// 菜品数据卡片。字段名与你已建好的 Dish_Hamburger.asset 完全一致，替换后卡片不丢数值。
[CreateAssetMenu(menuName = "Diner/Dish", fileName = "Dish_")]
public class Dish : ScriptableObject
{
    public int id;
    public string dishName = "汉堡";
    public Sprite icon;

    [Header("数值")]
    public float prepSeconds = 2.5f;   // 后厨进度条时长
    public int price = 12;             // 卖价
    public int cost = 5;               // 成本

    [Header("表现")]
    public Color tint = Color.white;   // 没图标时的占位色

    public int Profit => price - cost;
}
