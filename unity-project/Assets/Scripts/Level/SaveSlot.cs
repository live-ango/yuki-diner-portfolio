using UnityEngine;

/// <summary>
/// 4 个存档槽。PlayerPrefs key 规则：slot{槽号}_{字段名}
/// v2：新增累计营收/历史最佳/游玩时长/通关次数/星级按当前关正确记录。
/// 全部新字段带默认值读取，兼容 v1 旧存档。
/// </summary>
public class SaveSlot : MonoBehaviour
{
    public static SaveSlot I { get; private set; }

    public const int SLOT_COUNT = LevelConfig.SLOT_COUNT;

    static string K(int s, string f) => "slot" + s + "_" + f;

    void Awake()
    {
        if (I != null && I != this) { Destroy(gameObject); return; }
        I = this;
        DontDestroyOnLoad(gameObject);
    }

    public static bool Has(int s) => PlayerPrefs.GetInt(K(s, "has"), 0) == 1;

    /// <summary>
    /// 核心写盘接口。
    /// slot       : 存档槽
    /// nextLevel  : 下次要进的关卡（通关=当前关+1，失败=当前关）
    /// coin       : 当前总资产
    /// clearedLevel: 本次刚通关的关卡（0=没通关，不记星）
    /// stars      : 本次通关获得的星（0=不记）
    /// earnedToday: 本次今日营收
    /// </summary>
    public static void Write(int slot, int nextLevel, int coin, int clearedLevel, int stars, float earnedToday)
    {
        // 星级记在「刚通关的关」名下，修复 v1 记到下一关的错位 bug
        if (clearedLevel > 0 && stars > 0)
        {
            int old = PlayerPrefs.GetInt(K(slot, "star" + clearedLevel), 0);
            PlayerPrefs.SetInt(K(slot, "star" + clearedLevel), Mathf.Max(old, stars));
        }

        // 累计营收 / 历史最佳：只在有营收时累加，避免结算页重复落盘翻倍
        float oldEarned = PlayerPrefs.GetFloat(K(slot, "earned"), 0f);
        if (earnedToday > 0f && !Mathf.Approximately(earnedToday, oldEarned))
        {
            PlayerPrefs.SetFloat(K(slot, "totalEarned"),
                PlayerPrefs.GetFloat(K(slot, "totalEarned"), 0f) + earnedToday);
            PlayerPrefs.SetFloat(K(slot, "bestEarned"),
                Mathf.Max(PlayerPrefs.GetFloat(K(slot, "bestEarned"), 0f), earnedToday));
        }

        // 通关次数：只在真通关时 +1（通过 star 提升判断新纪录更安全，这里用显式标记）
        if (clearedLevel > 0 && stars > 0)
            PlayerPrefs.SetInt(K(slot, "clears"), PlayerPrefs.GetInt(K(slot, "clears"), 0) + 1);

        PlayerPrefs.SetInt   (K(slot, "has"), 1);
        PlayerPrefs.SetInt   (K(slot, "level"), nextLevel);
        PlayerPrefs.SetInt   (K(slot, "coin"), coin);
        PlayerPrefs.SetFloat (K(slot, "earned"), earnedToday);
        PlayerPrefs.SetString(K(slot, "time"), System.DateTime.Now.ToString("MM-dd HH:mm"));
        PlayerPrefs.SetInt   (K(slot, "ver"), 2);
        PlayerPrefs.Save();
    }

    /// <summary>v1 兼容重载：stars 视为「记在 nextLevel-1 关」的历史写法已废弃。
    /// 保留仅为旧代码兜底；新逻辑一律走上面的 6 参版本。</summary>
    public static void Write(int slot, int level, int coin, int stars, float earnedToday)
    {
        int cleared = stars > 0 ? Mathf.Max(0, level - 1) : 0;
        Write(slot, level, coin, cleared, stars, earnedToday);
    }

    /// <summary>记录游玩时长（秒），由 LevelRunner 定时累加</summary>
    public static void AddPlayTime(int slot, float seconds)
    {
        if (slot <= 0 || seconds <= 0f) return;
        PlayerPrefs.SetFloat(K(slot, "playTime"),
            PlayerPrefs.GetFloat(K(slot, "playTime"), 0f) + seconds);
    }

    public static void ClearSlot(int s)
    {
        for (int lv = 1; lv <= LevelConfig.TOTAL_LEVELS; lv++)
            PlayerPrefs.DeleteKey(K(s, "star" + lv));
        string[] keys = { "has", "level", "coin", "earned", "time",
                          "totalEarned", "bestEarned", "playTime", "clears", "ver" };
        foreach (var k in keys) PlayerPrefs.DeleteKey(K(s, k));
        StoryConfig.ClearSlot(s);          // ★ 过场标记随存档一起清：删档/覆盖后能重新看序章与结局
        PlayerPrefs.Save();
    }

    public static void DeleteAll()
    { for (int s = 1; s <= LevelConfig.SLOT_COUNT; s++) ClearSlot(s); }

    public static int    Level(int s)  => Mathf.Clamp(PlayerPrefs.GetInt(K(s, "level"), 1), 1, LevelConfig.TOTAL_LEVELS);
    public static int    Coin(int s)   => PlayerPrefs.GetInt(K(s, "coin"), 0);
    public static float  Earned(int s) => PlayerPrefs.GetFloat(K(s, "earned"), 0);
    public static string Time(int s)   => PlayerPrefs.GetString(K(s, "time"), "");
    public static int    Stars(int s, int lv) => PlayerPrefs.GetInt(K(s, "star" + lv), 0);
    public static float  TotalEarned(int s) => PlayerPrefs.GetFloat(K(s, "totalEarned"), Earned(s));
    public static float  BestEarned(int s)  => PlayerPrefs.GetFloat(K(s, "bestEarned"), 0);
    public static float  PlayTime(int s)    => PlayerPrefs.GetFloat(K(s, "playTime"), 0);
    public static int    Clears(int s)      => PlayerPrefs.GetInt(K(s, "clears"), 0);
    public static int    Version(int s)     => PlayerPrefs.GetInt(K(s, "ver"), 1);

    public static int TotalStars(int s)
    {
        int n = 0;
        for (int lv = 1; lv <= LevelConfig.TOTAL_LEVELS; lv++) n += Stars(s, lv);
        return n;
    }

    /// <summary>当前关卡拿到的最高星（存档卡主显示用）</summary>
    public static int StarsAtCurrent(int s) => Stars(s, Level(s) - 1 < 1 ? 1 : Level(s) - 1);

    /// 存档卡片四行文字：状态 + 进度 + 资产 + 统计 + 时间
    public static string Summary(int s)
    {
        if (!Has(s)) return "— 空 · 点击从第 1 天开始 —";
        int lv = Level(s);
        int star = Stars(s, Mathf.Max(1, lv - 1));
        string stars = new string('★', star) + new string('☆', 3 - star);
        int secs = Mathf.RoundToInt(PlayTime(s));
        string dur = secs >= 60 ? (secs / 60) + "分" + (secs % 60) + "秒" : secs + "秒";
        return $"第 {lv} 天 · 指标 ${LevelConfig.Get(lv).goal:0}\n"
             + $"资产 ${Coin(s)} · 本关 {stars}\n"
             + $"累计 ${TotalEarned(s):0} · 最佳 ${BestEarned(s):0}\n"
             + $"通关 {Clears(s)} 次 · 时长 {dur}\n"
             + Time(s);
    }

    /// 单行精简版，供小卡片/按钮标题用
    public static string OneLine(int s)
    {
        if (!Has(s)) return "空档";
        return $"第 {Level(s)} 天 · ${Coin(s)} · ★{TotalStars(s)}";
    }

    public static int FirstFreeSlot()
    { for (int s = 1; s <= LevelConfig.SLOT_COUNT; s++) if (!Has(s)) return s; return 1; }

    public static bool AnySave()
    { for (int s = 1; s <= LevelConfig.SLOT_COUNT; s++) if (Has(s)) return true; return false; }

    /// <summary>★ overflow：4 个槽是否全部占用（新游戏需要让玩家选一份覆盖）</summary>
    public static bool IsFull()
    { for (int s = 1; s <= LevelConfig.SLOT_COUNT; s++) if (!Has(s)) return false; return true; }
}
