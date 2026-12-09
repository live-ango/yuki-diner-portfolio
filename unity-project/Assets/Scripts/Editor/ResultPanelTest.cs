#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// 失败弹窗快速测试：Play 模式下点菜单即可弹出，不用真去玩到失败。
/// 菜单：Diner/测试失败弹窗
/// </summary>
public static class ResultPanelTest
{
    [MenuItem("Diner/测试失败弹窗")]
    static void TestLose()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogWarning("[失败弹窗测试] 请先进入 Play 模式再点");
            return;
        }
        var rp = Object.FindFirstObjectByType<ResultPanel>(FindObjectsInactive.Include);
        if (!rp)
        {
            Debug.LogWarning("[失败弹窗测试] 场景里找不到 ResultPanel");
            return;
        }
        rp.ShowLose(1, 0f, 90f);   // 用第 1 天 0/90 做样例
        Debug.Log("[失败弹窗测试] 已弹出失败弹窗（第 1 天 赚得 $0 / 指标 $90）");
    }
}
#endif
