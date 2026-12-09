#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Unity 顶部菜单：Diner → 一键搭骨架
// 只生成 3 个空物体（后厨小票系统已移除），锚点/预制体/UI 仍按教程手动摆。
public static class DinerSetup
{
    [MenuItem("Diner/一键搭骨架")]
    static void Build()
    {
        var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(DinerCamera));
        cam.tag = "MainCamera";
        cam.transform.position = new Vector3(0f, 0f, -10f);

        new GameObject("_GameManager", typeof(GameManager));

        var r = new GameObject("Restaurant", typeof(RestaurantScene));
        r.transform.position = new Vector3(-8f, 0f, 0f);
        var c = new GameObject("Counter", typeof(CounterScene));
        c.transform.position = new Vector3(0f, 0f, 0f);

        Debug.Log("骨架好了：接着按教程建菜卡片、锚点、Guest 预制体和 UI");
    }
}
#endif
