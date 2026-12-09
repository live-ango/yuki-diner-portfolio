#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 金币星芒快速测试：Play 模式下点菜单，不用真的做单即可看效果。
/// 菜单：
///   Diner/测试金币星芒（完整交付）  —— 走 CoinFX.Play 的五帧流程：起飞→飞行→峰值星芒→汇聚→入袋星芒→钱袋弹跳
///   Diner/测试金币星芒（星芒特写）  —— 只反复爆星芒，方便盯材质（应为淡黄软圆点，无洋红小方块）
/// </summary>
public static class CoinFxTest
{
    [MenuItem("Diner/测试金币星芒（完整交付）")]
    static void TestFull()
    {
        if (!Ready()) return;
        Vector3 from = PickPoint(2.2f, 0.6f);
        CoinFX.Play(from, 37, 3);
        Debug.Log("[金币星芒测试] 已播放完整交付特效：+$37 飘字、6 枚金币飞向钱包、峰值与入袋各爆一次星芒、钱袋弹跳");
    }

    [MenuItem("Diner/测试金币星芒（星芒特写）")]
    static void TestSpark()
    {
        if (!Ready()) return;
        var mi = typeof(CoinFX).GetMethod("Spark", BindingFlags.NonPublic | BindingFlags.Instance);
        if (mi == null)
        {
            Debug.LogWarning("[金币星芒测试] 找不到 CoinFX.Spark()，请检查脚本是否改动");
            return;
        }
        Vector3 at = PickPoint(2f, 0f);
        CoinFX.I.StartCoroutine(Burst(mi, at));
        Debug.Log("[金币星芒测试] 每隔 0.35 秒在镜头前爆一次星芒，共 8 次；请确认是淡黄软圆小点、无洋红小方块");
    }

    static IEnumerator Burst(MethodInfo spark, Vector3 at)
    {
        for (int i = 0; i < 8; i++)
        {
            spark.Invoke(CoinFX.I, new object[] { at });
            yield return new WaitForSeconds(0.35f);
        }
    }

    static bool Ready()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogWarning("[金币星芒测试] 请先进入 Play 模式再点");
            return false;
        }
        if (CoinFX.I == null)
        {
            Debug.LogWarning("[金币星芒测试] 场景里没有挂 CoinFX 的 _FX 物体，无法播放");
            return false;
        }
        return true;
    }

    static Vector3 PickPoint(float ahead, float up)
    {
        Camera cam = Camera.main;
        if (cam == null) return new Vector3(0f, 1f + up, 0f);
        return cam.transform.position + cam.transform.forward * ahead + Vector3.up * up;
    }
}
#endif
