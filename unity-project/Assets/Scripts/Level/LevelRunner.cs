using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>关卡状态机：80 秒倒计时 → 达标即通关 / 到点判定</summary>
public class LevelRunner : MonoBehaviour
{
    public static LevelRunner I { get; private set; }

    [Header("HUD（拖 Canvas/HudPanel 里的）")]
    public TMP_Text txtDay;        // 结城小馆 · 第 1 天
    public TMP_Text txtTimer;      // 01:20
    public TMP_Text txtGoal;       // 今日指标 $90（RefreshHUD 每帧统一写）
    public TMP_Text txtProgress;   // $0 / $90
    public UnityEngine.UI.Image barFill;
    public TMP_Text txtUnlock;     // 解锁飘字 / 结城台词

    [Header("结算")]
    public ResultPanel resultPanel;

    [Header("连击")]
    public float comboWindow = 8f;   // 两次交付间隔小于它 → 连击 +1

    [Header("当前存档槽")]
    public int currentSlot = 1;

    public int   Level   { get; private set; } = 1;
    public float Goal    { get; private set; }
    public float Earned  { get; private set; }
    public float Remain  { get; private set; }
    public int   Coin    { get; private set; }
    public int   Combo   { get; private set; }   // 连击数（音效变调用）
    public bool  Running { get; private set; }

    bool finished, alarmOn;
    float lastPayTime = -999f;
    float playTimeAcc;              // ★ v2：游玩时长累计器，满 5 秒落盘

    void Awake()
    {
        if (I != null && I != this) { Destroy(gameObject); return; }
        I = this;
    }

    void Start()
    {
        // 直接按 ▶ 调试（没走开始页）时自动开档
        if (!Running && Time.timeScale > 0f)
            StartLevel(SaveSlot.AnySave() ? SaveSlot.Level(currentSlot) : 1);
    }

    /// 开一关：把数值推给全场
    public void StartLevel(int level)
    {
        var cfg = LevelConfig.Get(level);
        Level    = level;
        Goal     = cfg.goal;
        Earned   = 0f;
        Remain   = LevelConfig.ROUND_SECONDS;
        Coin     = SaveSlot.Coin(currentSlot);
        Running  = true;
        finished = false;
        alarmOn  = false;
        Combo    = 0;
        lastPayTime = -999f;

        // ① 推给餐厅：人数 / 间距 / 清空残留站位 + 随机客流高峰
        var rs = RestaurantScene.I;
        if (rs)
        {
            rs.maxGuests = cfg.maxGuests;    // 只改人数；queueGap 保留 Inspector 里调好的值
            rs.ResetQueue();                 // ★ 连 slotNext 一起重置，防一帧刷满
            rs.SchedulePeak();               // ★ 每天随机安排一段高峰
        }

        // ★ 天气窗：每天随机 晴/雨/雪（同一天重开不变，换天必换）
        var ww = WeatherWindow.I;
        if (ww) ww.RollWeather(level);

        // ② 推给点餐台：激活前 N 道菜 + 指标
        var cs = FindObjectOfType<CounterScene>();
        if (cs) cs.ApplyLevel(cfg);

        // ③ HUD（指标文字由 RefreshHUD 每帧统一写，含「已完成」状态）
        if (txtDay)  txtDay.text  = "结城小馆 · 第 " + level + " 天";
        if (txtTimer) txtTimer.color = new Color(0.78f, 0.27f, 0.35f);   // 复位上一关的红

        string tip = cfg.unlockTip;
        if (level == 1 && string.IsNullOrEmpty(tip)) tip = "「欢迎光临....诶？抱歉，手上这份是非卖品」";
        Banner(tip, 2.5f);

        RefreshHUD();
        UnityEngine.Debug.Log("[关卡] 第 " + level + " 天开始：指标 $" + cfg.goal
                            + " / " + LevelConfig.ROUND_SECONDS + "s");
    }

    void HideUnlock() { if (txtUnlock) txtUnlock.gameObject.SetActive(false); }

    /// <summary>顶部飘字（解锁提示 / 高峰提示 / 事件），seconds 秒后自动收起</summary>
    public void Banner(string msg, float seconds = 2.5f)
    {
        if (!txtUnlock) return;
        CancelInvoke(nameof(HideUnlock));
        txtUnlock.text = msg;
        txtUnlock.gameObject.SetActive(!string.IsNullOrEmpty(msg));
        if (!string.IsNullOrEmpty(msg)) Invoke(nameof(HideUnlock), seconds);
    }

    void Update()
    {
        if (!Running || finished) return;

        Remain -= Time.deltaTime;

        // ★ v2：累计游玩时长，每 5 秒落盘一次（避免每帧写 PlayerPrefs）
        playTimeAcc += Time.deltaTime;
        if (playTimeAcc >= 5f)
        {
            SaveSlot.AddPlayTime(currentSlot, playTimeAcc);
            playTimeAcc = 0f;
        }

        if (Remain <= 15f && !alarmOn)
        {
            alarmOn = true;
            if (txtTimer) txtTimer.color = new Color(1f, 0.25f, 0.2f);
        }

        RefreshHUD();

        if (Earned >= Goal) { Win(); return; }                  // ★ 达标即通关
        if (Remain <= 0f) { Remain = 0f; if (Earned >= Goal) Win(); else Lose(); }
    }

    void FlushPlayTime()
    {
        if (playTimeAcc > 0f)
        {
            SaveSlot.AddPlayTime(currentSlot, playTimeAcc);
            playTimeAcc = 0f;
        }
    }

    void RefreshHUD()
    {
        if (txtTimer)    txtTimer.text = LevelConfig.FormatTime(Remain);
        if (txtProgress) txtProgress.text = "$" + Earned.ToString("0") + " / $" + Goal.ToString("0");
        if (txtGoal)     txtGoal.text = Goal > 0f && Earned >= Goal
                                      ? "今日指标已完成 ❤"
                                      : "今日指标 $" + Goal.ToString("0");
        if (barFill)
        {
            float p = Goal > 0f ? Mathf.Clamp01(Earned / Goal) : 0f;
            barFill.fillAmount = p;
            barFill.color = p >= 1f   ? new Color(0.30f, 0.90f, 0.40f)   // 绿
                          : p >= 0.6f ? new Color(1f, 0.75f, 0.20f)      // 黄
                                      : new Color(1f, 0.45f, 0.20f);      // 橙
        }
    }

    /// 客人交付吃到后由 Guest.Pay 调用（唯一记账口：今日指标 + 金币 + 连击）
    public void AddEarned(float amount)
    {
        if (finished) return;
        Earned += amount;
        Coin   += Mathf.RoundToInt(amount);

        float now = Time.time;                            // ★ 连击：8 秒窗口内连续交付 +1
        Combo = now - lastPayTime <= comboWindow ? Combo + 1 : 1;
        lastPayTime = now;

        RefreshHUD();
    }

    void Win()
    {
        finished = true; Running = false;
        ClearField();                            // ★ 清场：客人全撤 + 板上单清空，结算画面干净

        // ★ 先飘「达标！」，结算面板自身 0.35s 渐入，正好构成过关演出
        if (txtUnlock)
        {
            CancelInvoke(nameof(HideUnlock));
            txtUnlock.text = "★ 达标！";
            txtUnlock.gameObject.SetActive(true);
        }

        FlushPlayTime();

        float remain = Mathf.Max(0f, Remain);
        int   stars  = LevelConfig.Stars(remain);

        // ★ v2：星级记在「刚通关的第 Level 关」名下（修复 v1 错记到下一关）
        SaveSlot.Write(currentSlot, Mathf.Min(Level + 1, LevelConfig.TOTAL_LEVELS),
                       Coin, Level, stars, Earned);

        int  winLevel = Level;
        float winEarned = Earned;
        float winGoal = Goal;
        bool isLast = LevelConfig.IsLast(Level);

        // ★ 第七关：先播结局过场（黑屏逐句 + 二选一），播完再显示结算弹窗
        if (isLast && !StoryConfig.EndingSeen(currentSlot))
        {
            int s = currentSlot;
            UnityEngine.Debug.Log("[关卡] 🎬 结局过场播放：槽" + s);
            CutscenePlayer.PlayEnding(s, choice =>
            {
                UnityEngine.Debug.Log("[关卡] 结局选项 " + choice + " → 结算");
                if (resultPanel) resultPanel.ShowWin(winLevel, winEarned, winGoal, remain, stars, true);
            });
        }
        else if (resultPanel)
        {
            resultPanel.ShowWin(winLevel, winEarned, winGoal, remain, stars, isLast);
        }
        UnityEngine.Debug.Log("[关卡] 第 " + winLevel + " 天通关！★" + stars
                            + " 剩余 " + remain.ToString("0") + "s");
    }

    void Lose()
    {
        FlushPlayTime();
        finished = true; Running = false;
        ClearField();
        SaveSlot.Write(currentSlot, Level, Coin, 0, 0, Earned);   // 关卡不前进、不记星
        if (resultPanel) resultPanel.ShowLose(Level, Earned, Goal);
        UnityEngine.Debug.Log("[关卡] 第 " + Level + " 天未达标：$" + Earned + " / $" + Goal);
    }

    // ★ 结算前清场：销毁全部客人（ResetQueue 内含清站位计时）+ 清订单板
    void ClearField()
    {
        if (RestaurantScene.I) RestaurantScene.I.ResetQueue();
        if (OrderBoard.I) OrderBoard.I.ClearRows();
    }

    public void ForceStop() { finished = true; Running = false; }
}
