using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>挂在 Boot 空物体上：进游戏先 timeScale=0 冻住，等开始页放行。</summary>
public class Boot : MonoBehaviour
{
    [Header("面板")]
    public StartMenu startMenu;     // 拖 StartPanel
    public GameObject startPanel;    // 兜底
    public GameObject gamePanel;     // 拖 GamePanel
    public GameObject hudPanel;      // 拖 HudPanel

    void Awake()
    {
        Time.timeScale = 0f;
        AudioListener.pause = true;

        if (startMenu) startMenu.Open();
        else if (startPanel) startPanel.SetActive(true);
        else { Time.timeScale = 1f; Debug.LogWarning("[Boot] ⚠ 什么都没挂，已解冻"); }

        // 游戏页先关着，等 BeginRun 放行
        if (gamePanel) gamePanel.SetActive(false);
        if (hudPanel) hudPanel.SetActive(false);
    }

    /// StartMenu 选定「槽位 + 关卡」后调用：第一关先播序章（各存档槽独立记录），播完再真正开跑
    public void BeginRun(int slot, int level)
    {
        if (level == 1 && !StoryConfig.IntroSeen(slot))
        {
            Debug.Log("[Boot] 🎬 序章播放：槽" + slot);
            Sprite cover = startMenu && startMenu.standImage ? startMenu.standImage.sprite : null;
            int s = slot;
            CutscenePlayer.PlayIntro(slot, cover, () => DoBeginRun(s, level));
            return;
        }
        DoBeginRun(slot, level);
    }

    /// 原有开局流程：存档 → 开面板 → 解冻 → StartLevel
    void DoBeginRun(int slot, int level)
    {
        Debug.Log($"[Boot] 🚀 槽{slot} 第{level}关  gamePanel={(gamePanel ? gamePanel.name : "❌NULL")}  lr={(LevelRunner.I ? "OK" : "NULL")}");

        SaveSlot.Write(slot, level, SaveSlot.Coin(slot), 0, 0, 0f);

        // ★① 先开面板：SetActive 同帧触发 OrderBoard.Awake，静态实例才赋得上
        if (gamePanel) { gamePanel.SetActive(true); Debug.Log("[Boot] ✅ GamePanel 已开"); }
        else Debug.LogError("[Boot] ❌ gamePanel 没拖 → 画面不跳！");

        if (hudPanel) { hudPanel.SetActive(true); Debug.Log("[Boot] ✅ HudPanel 已开"); }

        // ★② 先解冻：订单生成若用了协程 / Invoke，timeScale=0 时会一直卡住
        Time.timeScale = 1f;
        AudioListener.pause = false;

        Debug.Log($"[Boot] ✅ 面板已开，OrderBoard.I={(OrderBoard.I != null ? "True" : "False")}，准备开局");

        // ★③ 最后才开局：这时 ApplyLevel 里 I=True，客人订单当场生成
        var lr = LevelRunner.I;
        if (lr) { lr.currentSlot = slot; lr.StartLevel(level); }
        else Debug.LogWarning("[Boot] ⚠ LevelRunner.I = null，只切画面不开局");

        if (startMenu) startMenu.Close();
        else if (startPanel) startPanel.SetActive(false);

        Debug.Log("[Boot] ✅ 交接完成 timeScale=1");
    }

    /// <summary>回到开始页时收起游戏画面（GamePanel + HudPanel）；BeginRun 会重新放行</summary>
    public void HideGame()
    {
        if (gamePanel) gamePanel.SetActive(false);
        if (hudPanel) hudPanel.SetActive(false);
    }
}