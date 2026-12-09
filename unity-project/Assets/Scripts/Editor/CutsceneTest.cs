#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// 过场快速测试：Play 模式下点菜单即可直接播放，不用真去通关。
/// 菜单：Diner/测试过场/播放序章（第一关前）、播放结局（第七关后）
/// </summary>
public static class CutsceneTest
{
    const int TestSlot = 1;

    [MenuItem("Diner/测试过场/播放序章（第一关前）")]
    static void TestIntro()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogWarning("[过场测试] 请先进入 Play 模式再点");
            return;
        }
        var sm = Object.FindFirstObjectByType<StartMenu>();
        Sprite cover = sm && sm.standImage ? sm.standImage.sprite : null;
        CutscenePlayer.PlayIntro(TestSlot, cover, () =>
            Debug.Log("[过场测试] 序章播完 → 正常会开第一关（此处仅测试，不开局）"));
        Debug.Log("[过场测试] 序章已开始");
    }

    [MenuItem("Diner/测试过场/播放结局（第七关后）")]
    static void TestEnding()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogWarning("[过场测试] 请先进入 Play 模式再点");
            return;
        }
        CutscenePlayer.PlayEnding(TestSlot, choice =>
            Debug.Log("[过场测试] 结局播完，选项下标=" + choice + "（正常会进结算弹窗）"));
        Debug.Log("[过场测试] 结局已开始");
    }

    [MenuItem("Diner/测试过场/清除本槽观看记录")]
    static void ClearFlags()
    {
        StoryConfig.ClearSlot(TestSlot);
        Debug.Log("[过场测试] 已清除槽 " + TestSlot + " 的序章/结局观看记录，可重复播放");
    }
}
#endif
