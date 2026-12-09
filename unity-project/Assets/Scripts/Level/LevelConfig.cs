using UnityEngine;

/// <summary>
/// 七关数值表（当前菜单 5 道菜版）。改难度只改这一个文件。
/// 以后补到 9 道菜：把 menuCount 列改成 3,4,5,6,7,8,9 并补 unlockTip 即可。
/// </summary>
public static class LevelConfig
{
    public const int   TOTAL_LEVELS  = 7;
    public const float ROUND_SECONDS = 80f;   // 固定 1 分 20 秒
    public const int   SLOT_COUNT    = 4;     // 存档槽数量

    public struct Lv
    {
        public int    day;            // 第几关
        public int    menuCount;      // 激活前 N 道菜
        public float  goal;           // 今日指标
        public int    maxGuests;      // 同时最多几位客人
        public float  patienceBase;   // 耐心基准秒
        public float  patiencePer;    // 每多一道菜加几秒
        public string unlockTip;      // 开场的飘字，空则不显示
    }

    // 索引 0 占位不用，[1] = 第 1 关
    static readonly Lv[] lv = {
        new Lv(),
        // day menu goal guests pBase pPer unlock
        new Lv{ day=1, menuCount=3, goal= 90, maxGuests=3, patienceBase=12, patiencePer=4, unlockTip="" },
        new Lv{ day=2, menuCount=4, goal=130, maxGuests=3, patienceBase=12, patiencePer=4, unlockTip="咖喱也成功做出来了，要先尝尝看吗？" },
        new Lv{ day=3, menuCount=5, goal=180, maxGuests=4, patienceBase=12, patiencePer=4, unlockTip="唔，五道菜了，总感觉......后面会很忙呢" },
        new Lv{ day=4, menuCount=5, goal=230, maxGuests=4, patienceBase=11, patiencePer=4, unlockTip="客人比昨天多了些，别急，一个个来就好" },
        new Lv{ day=5, menuCount=5, goal=285, maxGuests=5, patienceBase=10, patiencePer=3, unlockTip="五位客人一起进门，你也渐渐习惯了吧" },
        new Lv{ day=6, menuCount=5, goal=345, maxGuests=5, patienceBase= 9, patiencePer=3, unlockTip="大家似乎都赶时间呢，我们再快一点吧" },
        new Lv{ day=7, menuCount=5, goal=410, maxGuests=5, patienceBase= 8, patiencePer=3, unlockTip="一步步走到现在，你也辛苦了呢" },
    };

    public static Lv   Get(int n)     => lv[Mathf.Clamp(n, 1, TOTAL_LEVELS)];
    public static bool IsLast(int n)  => n >= TOTAL_LEVELS;

    /// 第 1 关：1 道 16s / 2 道 20s / 3 道 24s
    public static float Patience(int level, int dishCount)
    {
        var c = Get(level);
        return c.patienceBase + dishCount * c.patiencePer;
    }

    /// 星级按剩余时间
    public static int Stars(float remain)
    {
        if (remain >= 30f) return 3;
        if (remain >= 10f) return 2;
        return 1;
    }

    public static string FormatTime(float t)
    {
        if (t < 0f) t = 0f;
        int m = (int)(t / 60f), s = (int)(t % 60f);
        return m + ":" + s.ToString("00");
    }

    // ===== 结城台词 =====
            public static readonly string[] WinLines = {
        "",
        "「今天生意不错，谢谢你能来帮忙」",
        "「熟客变多了呢，料理也更熟练了」",
        "「太好了，我们的配合更默契了」",
        "「客人们好热情，不能辜负他们呢」",
        "「一次五位客人同时等餐？...…要撑住！」",
        "「不知不觉中开始习惯这种节奏了，你也是一样的吧」",
        "「呵呵......时间过得真快」"
    };

            public static readonly string[] LoseLines = {
        "",
        "「差一点点呢…明天再来一次好吗？」",
        "「这个和...这个，嗯......还是不要让客人等太久比较好」",
        "「不用担心，失败作我会吃完的，不会浪费」",
        "「啊......抱歉，稍微有点累了」"
    };

    public static string WinLine(int lv) => WinLines[Mathf.Clamp(lv, 1, WinLines.Length - 1)];
    public static string LoseLine()      => LoseLines[UnityEngine.Random.Range(1, LoseLines.Length)];
}
