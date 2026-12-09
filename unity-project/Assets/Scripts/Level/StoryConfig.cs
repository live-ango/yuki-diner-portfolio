using UnityEngine;

/// <summary>
/// 过场剧本：序章（第一关开始前，结城 6 句）与结局（第七关结束后，黑屏两页 + 二选一）。
/// 台词集中在此，已接入「Diner/台词速改」窗口，可直接编辑。
/// 播放标记按存档槽分别记录：换档重开仍会播，同一槽看完不再重复。
/// </summary>
public static class StoryConfig
{
    // ===== 序章：第一关开始前，全部使用开始页封面立绘 =====
    public static readonly string[] IntroLines = {
        "这里是...?",
        "餐馆，是新的打工吗？",
        "但是为什么我会在这里？",
        "......算了，怎么样都好。",
        "啊，你也一样吗？",
        "...那么，一起加油吧。"
    };
    public const string IntroSpeaker = "结城";

    // ===== 结局第一页：黑屏居中，逐句点击显示 =====
    public static readonly string[] EndingPage1 = {
        "......（很）辛苦呢，看来怎么样的工作都不轻松",
        "不如说，这里的人气比我想象中还要（高）",
        "（幸）好能够和你一起",
        "客人们会（认）为自己享受了幸福的一餐吗？",
        "大概会吧，毕竟我们花了很多（时）间来准备这些饭菜呢",
        "呵呵....真温暖啊，与（你）共有的这份记忆"
    };

    // ===== 结局第二页 =====
    public static readonly string[] EndingPage2 = {
        "好像，时间差不多了",
        "（要道别吗？）"
    };

    // ===== 结局二选一 =====
    public static readonly string[] EndingChoices = {
        "嗯！再见了",
        ".......一定会再见的"
    };

    // ===== 按存档槽的播放标记 =====
    static string IntroKey(int slot)  => "Story_Intro_Slot" + slot;
    static string EndKey(int slot)    => "Story_Ending_Slot" + slot;

    public static bool IntroSeen(int slot)  => slot > 0 && PlayerPrefs.GetInt(IntroKey(slot), 0) == 1;
    public static bool EndingSeen(int slot) => slot > 0 && PlayerPrefs.GetInt(EndKey(slot), 0) == 1;

    public static void MarkIntro(int slot)
    {
        if (slot <= 0) return;
        PlayerPrefs.SetInt(IntroKey(slot), 1);
        PlayerPrefs.Save();
    }

    public static void MarkEnding(int slot)
    {
        if (slot <= 0) return;
        PlayerPrefs.SetInt(EndKey(slot), 1);
        PlayerPrefs.Save();
    }

    /// <summary>删档/覆盖存档时清掉过场标记，让新一档能重新看剧情</summary>
    public static void ClearSlot(int slot)
    {
        if (slot <= 0) return;
        PlayerPrefs.DeleteKey(IntroKey(slot));
        PlayerPrefs.DeleteKey(EndKey(slot));
    }
}
