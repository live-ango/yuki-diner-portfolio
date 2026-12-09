using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>开始页：右侧立绘 + 左侧竖排菜单 + 4 存档槽 + 新游戏确认</summary>
public class StartMenu : MonoBehaviour
{
    [Header("面板")]
    public GameObject  panel;
    public CanvasGroup group;
    public UnityEngine.UI.Image standImage;   // 立绘（可换自己的图）；写全名防歧义

    [Header("标题")]
    public TMP_Text txtTitle;           // 结城为你服务❤️
    public TMP_Text txtSub;             // YŪKI · AT YOUR SERVICE

    [Header("主菜单（左侧竖排）")]
    public Button btnNewGame;
    public Button btnContinue;
    public Button btnSettings;
    public Button btnQuit;

    [Header("存档槽面板")]
    public GameObject  slotPanel;
    public Button[]    slotBtns  = new Button[4];
    public TMP_Text[]  slotTexts = new TMP_Text[4];
    public Button      btnSlotClose;

    [Header("确认框")]
    public GameObject confirmPanel;
    public TMP_Text   confirmText;
    public Button     btnConfirmYes;
    public Button     btnConfirmNo;

    [Header("钩子")]
    public Boot        boot;
    public LevelRunner runner;

    bool pendingNewGame;
    int  pendingSlot = -1;
    int  pendingDeleteSlot = -1;              // ★ 删除存档确认（>0 表示待删槽）

    Button[]       slotDelBtns  = new Button[4];   // ★ 每卡删除按钮
    UnityEngine.UI.Image[] slotCardImgs = new UnityEngine.UI.Image[4];  // ★ 卡片底色
    TMP_Text[]     slotBadgeTexts = new TMP_Text[4];  // ★ 卡片右上状态徽标

    GameObject settingsPanel;               // ★ 运行时构建，不动场景 UI
    GameObject backHomePanel;               // ★ 返回主页选项面板（运行时构建，挂 Canvas 根，不受 StartPanel 透明影响）
    GameObject backHomeLayer;                // ★ 返回主页独立 Canvas 层（遮罩+面板），保证居中与置顶
    GameObject backHomeShade;               // ★ 返回主页全屏遮罩，挡住底层游戏 UI
    GameObject overwritePanel;              // ★ 满档覆盖选择面板（运行时构建，独立 Canvas 层）
    GameObject overwriteConfirmBox;         // ★ 覆盖面板内嵌二次确认条（避免跨 Canvas 被遮挡）
    TMP_Text   overwriteConfirmTitle;       // ★ 覆盖二次确认标题
    int        pendingOverwriteSlot = -1;   // ★ 待覆盖的存档槽
    float prevTimeScale = 1f;                // 弹选项前的 timescale，取消时恢复
    TMP_FontAsset cjkFont;                   // ★ 中文字体（默认 LiberationSans 会把中文渲染成方块）

    void Reset() { group = GetComponent<CanvasGroup>(); panel = gameObject; }

    void Awake()
    {
        if (!group) group = GetComponent<CanvasGroup>();   // ★ 漏拖槽也不至于失控
        EnsureBackdrop();                                    // ★ 全屏不透明底：挡住开始页后面的游戏世界
        InitCjkFont();                                       // ★ 找场景里现成的 msyh 字体，给运行时文字用
    }

    // ★ 运行时新建的 TMP 默认用 LiberationSans，不含中文字形 → 显示成红框。
    //   从场景已有 TMP 借用 msyh SDF 字体资源。
    void InitCjkFont()
    {
        if (cjkFont) return;
        foreach (var t in FindObjectsOfType<TMP_Text>(true))
            if (t && t.font && t.font.name.Contains("msyh")) { cjkFont = t.font; break; }
    }

    // ★ 开始页最底层垫一张全屏不透明图：点「是」进游戏前看不到任何游戏内容，
    //   顺带挡住对世界的误点击。作为第一个子物体，不遮挡立绘/樱花/菜单。
    void EnsureBackdrop()
    {
        var t = panel != null ? panel.transform : transform;
        var old = t.Find("MenuBackdrop");
        if (old) return;

        var go = new GameObject("MenuBackdrop", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(t, false);
        rt.SetAsFirstSibling();                 // 垫在最底层
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = new Color(0.99f, 0.95f, 0.89f, 1f);   // 暖米色，与游戏底色一致
        img.raycastTarget = true;               // 挡住对后面世界的点击
    }

    void Start()
    {
        if (btnNewGame)    btnNewGame.onClick.AddListener(OnNewGameClicked);
        if (btnContinue)   btnContinue.onClick.AddListener(OnContinueClicked);
        if (btnSettings)   btnSettings.onClick.AddListener(OnSettings);
        if (btnQuit)       btnQuit.onClick.AddListener(OnQuit);
        if (btnSlotClose)  btnSlotClose.onClick.AddListener(CloseSlotPanel);
        if (btnConfirmYes) btnConfirmYes.onClick.AddListener(OnConfirmYes);
        if (btnConfirmNo)
            btnConfirmNo.onClick.AddListener(CloseConfirmPanel);
        else
            UnityEngine.Debug.LogWarning("[开始菜单] btnConfirmNo 没拖引用 → 红叉不会响应");

        if (!confirmPanel)
            UnityEngine.Debug.LogWarning("[开始菜单] confirmPanel 没拖引用 → 确认框关不掉");


        for (int i = 0; i < slotBtns.Length; i++)
        {
            int slot = i + 1;                    // ★ 闭包必须存局部变量
            if (slotBtns[i]) slotBtns[i].onClick.AddListener(() => OnSlotPicked(slot));
            DecorateSlotCard(i);                 // ★ v2：给存档卡加删除按钮 + 徽标 + 配色
        }
        RelayoutSlotPanel();                     // ★ v3：4 卡 2×2 居中重排 + 关闭按钮置底，不再互相遮挡
        MoveBackHomeButton();                    // ★ v4：返回主页按钮运行时锁到左上，防场景旧坐标还原

        if (slotPanel)    slotPanel.SetActive(false);
        if (confirmPanel) confirmPanel.SetActive(false);
        Refresh();
    }

    void Refresh()
    {
        for (int s = 1; s <= SaveSlot.SLOT_COUNT; s++)
        {
            int i = s - 1;
            bool has = SaveSlot.Has(s);

            // ★ 每次刷新都确保隐藏白色 Icon 占位图（防止场景重载后复活）
            if (i < slotBtns.Length && slotBtns[i])
            {
                var icon = slotBtns[i].transform.Find("Icon");
                if (icon) icon.gameObject.SetActive(false);
            }
            if (i < slotTexts.Length && slotTexts[i])
                slotTexts[i].text = "存档 " + s + "\n" + SaveSlot.Summary(s);

            // ★ v2：卡片配色——有档暖橙、空档灰蓝
            if (i < slotCardImgs.Length && slotCardImgs[i])
                slotCardImgs[i].color = has ? new Color(1f, 0.88f, 0.70f, 0.97f)
                                            : new Color(0.90f, 0.90f, 0.90f, 0.85f);
            // ★ v2：徽标 + 删除按钮只在有档时显示
            if (i < slotBadgeTexts.Length && slotBadgeTexts[i])
            {
                slotBadgeTexts[i].text = has ? "★" + SaveSlot.TotalStars(s) + "  Lv." + SaveSlot.Level(s) : "";
                slotBadgeTexts[i].gameObject.SetActive(has);
            }
            if (i < slotDelBtns.Length && slotDelBtns[i])
            {
                slotDelBtns[i].gameObject.SetActive(has);   // 空档不显示删除
                slotDelBtns[i].interactable = has;
            }
        }

        if (btnContinue) btnContinue.interactable = SaveSlot.AnySave();   // 无档置灰
    }

    /// <summary>v2：运行时给每张存档卡加「删除按钮 + 星级徽标」，并调整文字位置避开按钮。
    /// 不动场景 YAML，全部代码生成，跟随按钮生命周期。</summary>
    void DecorateSlotCard(int i)
    {
        if (i < 0 || i >= slotBtns.Length || !slotBtns[i]) return;
        var card = slotBtns[i];
        var crt = card.GetComponent<RectTransform>();

        // ① 记住卡片底色 Image，Refresh 时改色
        slotCardImgs[i] = card.GetComponent<UnityEngine.UI.Image>();

        // ★ 隐藏卡片里原有的白色 Icon 占位图（它会垫在文字下形成突兀白块）
        var icon = card.transform.Find("Icon");
        if (icon) icon.gameObject.SetActive(false);

        // ② 让原文字缩小上移，给底部徽标/删除让位
        if (i < slotTexts.Length && slotTexts[i])
        {
            var txt = slotTexts[i];
            txt.fontSize = 22;
            txt.color = new Color(0.28f, 0.20f, 0.14f);   // 深棕，橙/灰底上都清晰
            var tr = txt.rectTransform;
            tr.anchorMin = new Vector2(0f, 0.18f);
            tr.anchorMax = new Vector2(0.80f, 0.94f);
            tr.offsetMin = new Vector2(14f, 0f);
            tr.offsetMax = new Vector2(-8f, -6f);
            txt.alignment = TextAlignmentOptions.TopLeft;
            if (cjkFont) txt.font = cjkFont;
        }

        // ③ 右上角星级徽标
        var badgeGo = new GameObject("Badge_" + (i + 1), typeof(RectTransform));
        var brt = (RectTransform)badgeGo.transform;
        brt.SetParent(card.transform, false);
        brt.anchorMin = new Vector2(0.55f, 0.72f);
        brt.anchorMax = new Vector2(0.96f, 0.96f);
        brt.offsetMin = brt.offsetMax = Vector2.zero;
        var badge = badgeGo.AddComponent<TextMeshProUGUI>();
        if (cjkFont) badge.font = cjkFont;
        badge.fontSize = 24;
        badge.fontStyle = FontStyles.Bold;
        badge.alignment = TextAlignmentOptions.MidlineRight;
        badge.color = new Color(0.85f, 0.45f, 0.10f);
        badge.raycastTarget = false;
        slotBadgeTexts[i] = badge;

        // ④ 右下角删除按钮（红色小 X）
        var delGo = new GameObject("Del_" + (i + 1), typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(Button));
        var drt = (RectTransform)delGo.transform;
        drt.SetParent(card.transform, false);
        drt.anchorMin = drt.anchorMax = new Vector2(0.86f, 0.14f);
        drt.pivot = new Vector2(0.5f, 0.5f);
        drt.sizeDelta = new Vector2(104f, 54f);   // ★ 放大按钮，容纳更大字号
        drt.anchoredPosition = Vector2.zero;
        delGo.GetComponent<UnityEngine.UI.Image>().color = new Color(0.82f, 0.25f, 0.22f, 0.95f);
        var delTxtGo = new GameObject("X", typeof(RectTransform));
        var dtrt = (RectTransform)delTxtGo.transform;
        dtrt.SetParent(delGo.transform, false);
        dtrt.anchorMin = Vector2.zero; dtrt.anchorMax = Vector2.one;
        dtrt.offsetMin = dtrt.offsetMax = Vector2.zero;
        var delTxt = delTxtGo.AddComponent<TextMeshProUGUI>();
        if (cjkFont) delTxt.font = cjkFont;
        delTxt.text = "删除";
        delTxt.fontSize = 30;   // ★ 删除字号再调大
        delTxt.alignment = TextAlignmentOptions.Center;
        delTxt.color = Color.white;
        delTxt.raycastTarget = false;
        var delBtn = delGo.GetComponent<Button>();
        int slot = i + 1;
        delBtn.onClick.RemoveAllListeners();
        delBtn.onClick.AddListener(() => OnDeleteSlot(slot));
        slotDelBtns[i] = delBtn;
    }

    /// <summary>v3：把存档面板从 MenuCol 里抽到全屏根 Canvas 下居中；
    ///   4 张卡改成 2×2 网格，关闭按钮缩到面板下方居中，彻底解决"关闭按钮挡住存档3/4"和面板偏右被裁切。</summary>
    void RelayoutSlotPanel()
    {
        if (!slotPanel) return;

        // ① 找根 Canvas（ScreenSpaceOverlay 且无父物体）——存档面板要挂这里才能全屏居中，
        //    原来挂在 MenuCol（左侧竖排菜单列）下，跟着菜单列偏移到右侧且被裁切。
        Canvas root = null;
        foreach (var c in FindObjectsOfType<Canvas>())
            if (c.renderMode == RenderMode.ScreenSpaceOverlay && c.transform.parent == null) { root = c; break; }

        // ② 面板根改全屏 stretch：中心锚点 + 0 偏移 + 100% 尺寸
        var prt = slotPanel.GetComponent<RectTransform>();
        if (root && prt) slotPanel.transform.SetParent(root.transform, false);
        if (prt)
        {
            prt.anchorMin = Vector2.zero;
            prt.anchorMax = Vector2.one;
            prt.offsetMin = prt.offsetMax = Vector2.zero;
            prt.pivot = new Vector2(0.5f, 0.5f);
        }

        // ③ 4 张卡 2×2 网格：中心锚点，卡 520×200，列距 ±270、行距 ±120
        //    Canvas 参考 1920×1080，中心原点。上排 y=+130、下排 y=-130。
        for (int i = 0; i < slotBtns.Length && i < 4; i++)
        {
            if (!slotBtns[i]) continue;
            var rt = slotBtns[i].GetComponent<RectTransform>();
            if (!rt) continue;
            // ★ 关键：卡片原挂在 SlotGrid 下，被 GridLayoutGroup 每帧强制定位，
            //   这里设的 anchoredPosition 会被覆盖。必须 reparent 到全屏面板根脱离布局组件。
            if (prt) rt.SetParent(prt, false);
            int col = i % 2;         // 0 左 1 右
            int row = i / 2;         // 0 上 1 下
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(520f, 200f);
            rt.anchoredPosition = new Vector2(col == 0 ? -270f : 270f, row == 0 ? 130f : -130f);
            rt.SetAsLastSibling();   // 卡片盖住底下的 MenuCol 装饰
        }

        // ④ 关闭按钮：从 1080×72 横条缩成 240×60，居中放在两排卡下方（y=-290）
        if (btnSlotClose)
        {
            var crt = btnSlotClose.GetComponent<RectTransform>();
            if (crt)
            {
                if (prt && crt.parent != prt) crt.SetParent(prt, false);
                crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
                crt.pivot = new Vector2(0.5f, 0.5f);
                crt.sizeDelta = new Vector2(240f, 60f);
                crt.anchoredPosition = new Vector2(0f, -290f);
                crt.SetAsLastSibling();
            }
        }

        UnityEngine.Debug.Log("[开始菜单] 存档面板已重排：2×2 居中 + 关闭按钮置底");
    }

    /// <summary>v2：点删除 → 复用确认框问一句 → 是则清档并刷新</summary>
    void OnDeleteSlot(int slot)
    {
        if (!SaveSlot.Has(slot)) return;
        pendingDeleteSlot = slot;
        pendingNewGame = false; pendingSlot = -1;
        if (confirmText)
            confirmText.text = $"确定删除存档 {slot} 吗？\n此操作不可恢复。";
        if (confirmPanel) confirmPanel.SetActive(true);
    }

    // ★ 只用 CanvasGroup 控制主面板显隐，物体保持 Active，监听才不会丢
    public void Open()
    {
        if (boot) boot.HideGame();          // ★ 回开始页必收起游戏画面：确认框/槽位后面不再露出游戏内容
        if (group) { group.alpha = 1; group.interactable = true; group.blocksRaycasts = true; }
        if (slotPanel)    slotPanel.SetActive(false);
        if (confirmPanel) confirmPanel.SetActive(false);
        if (settingsPanel) settingsPanel.SetActive(false);
        if (backHomeLayer) backHomeLayer.SetActive(false);
        if (overwritePanel) CloseOverwritePanel();
        Refresh();
    }

    public void Close()
    {
        if (group) { group.alpha = 0; group.interactable = false; group.blocksRaycasts = false; }
        if (slotPanel)    slotPanel.SetActive(false);
        if (confirmPanel) confirmPanel.SetActive(false);
        if (settingsPanel) settingsPanel.SetActive(false);
        if (backHomeLayer) backHomeLayer.SetActive(false);
        if (overwritePanel) CloseOverwritePanel();
    }

    /// 从结算页回来时展开槽位
    public void FocusSlot(int slot)
    {
        if (slot <= 0) return;
        if (slotPanel) slotPanel.SetActive(true);
        Refresh();
    }

    // ★ 运行时锁死「返回主页」按钮位置：即使场景文件没刷新/被旧坐标还原，也固定在左上。
    //   放在顶部 110px 信息栏下方，既不压日期/计时，也不会挡右上角点餐板。
    void MoveBackHomeButton()
    {
        Button home = null;
        foreach (var b in Resources.FindObjectsOfTypeAll<Button>())
            if (b && b.name == "Bth_BackHome") { home = b; break; }
        if (!home) return;
        var rt = home.GetComponent<RectTransform>();
        if (!rt) return;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(20f, -120f);
        rt.sizeDelta = new Vector2(160f, 30f);
        rt.SetAsLastSibling();
        UnityEngine.Debug.Log("[开始菜单] 返回主页按钮已锁到左上 (20,-120)");
    }

    /// <summary>游戏内「返回主页」按钮：弹出选项——存档并退出 / 直接退出 / 取消</summary>
    public void BackToStart()
    {
        if (backHomePanel == null) BuildBackHomePanel();
        prevTimeScale = Time.timeScale;      // 记住当前时间缩放，取消时恢复
        Time.timeScale = 0f;                 // 弹窗期间暂停游戏，避免倒计时继续跑
        AudioListener.pause = true;
        backHomeLayer.SetActive(true);          // 整层显示（遮罩 + 面板）
        backHomeLayer.transform.SetAsLastSibling(); // 置顶，防止被后来 UI 盖住
        UnityEngine.Debug.Log("[开始菜单] 点返回主页 → 弹出选项（屏幕正中）");
    }

    // ★ 运行时构建「返回主页」选项面板。
    //   独立建一个全屏 Canvas 层（Screen Space Overlay + 高 sortingOrder），
    //   遮罩和面板都挂在它下面——彻底避开场景主 Canvas 的层级/缩放/透明干扰，
    //   面板锚点 0.5 + 位置 0 = 严格屏幕正中心。
    void BuildBackHomePanel()
    {
        if (!cjkFont) InitCjkFont();

        // ① 独立 Canvas 层：Overlay 全屏，排序压过场景一切 UI
        var layerGo = new GameObject("BackHomeLayer_Runtime", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        // ★ 不能挂在 StartMenu/StartPanel 下——那里有透明 CanvasGroup（游戏中 alpha=0），
        //   嵌套 Canvas 会继承透明而看不见。作为独立根物体，靠 DontDestroyOnLoad 之外的场景生命周期管理。
        var lc = layerGo.GetComponent<Canvas>();
        lc.renderMode = RenderMode.ScreenSpaceOverlay;
        lc.sortingOrder = 500;
        var lsc = layerGo.GetComponent<CanvasScaler>();
        lsc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        lsc.referenceResolution = new Vector2(1920f, 1080f);    // 与场景主 Canvas 一致
        lsc.matchWidthOrHeight = 0.5f;
        var lrt = (RectTransform)layerGo.transform;
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;

        // ② 全屏半透明遮罩：吞掉底层点击，挡住汉堡/菜品图标透出
        var shade = new GameObject("BackHomeShade_Runtime", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        var sr = (RectTransform)shade.transform;
        sr.SetParent(lrt, false);
        sr.anchorMin = Vector2.zero; sr.anchorMax = Vector2.one;
        sr.offsetMin = Vector2.zero; sr.offsetMax = Vector2.zero;
        shade.GetComponent<UnityEngine.UI.Image>().color = new Color(0.06f, 0.05f, 0.08f, 0.72f);

        // ③ 面板本体：严格屏幕正中
        var go = new GameObject("BackHomePanel_Runtime", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(lrt, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(600f, 420f);
        go.GetComponent<UnityEngine.UI.Image>().color = new Color(0.16f, 0.12f, 0.18f, 0.98f);

        MakeText(rt, "返 回 大 厅", 38, new Vector2(0f, 140f), new Vector2(500f, 56f));
        MakeText(rt, "要保存当前进度吗？", 24, new Vector2(0f, 74f), new Vector2(500f, 44f));

        var save = MakeButton(rt, "存档并退出", new Vector2(0f, 4f), new Vector2(360f, 62f));
        save.onClick.AddListener(BackHomeSaveAndExit);
        var direct = MakeButton(rt, "直接退出", new Vector2(0f, -78f), new Vector2(360f, 62f));
        direct.onClick.AddListener(BackHomeExitDirect);
        var cancel = MakeButton(rt, "取 消", new Vector2(0f, -160f), new Vector2(180f, 46f));
        cancel.onClick.AddListener(CancelBackHome);

        layerGo.SetActive(false);
        backHomeLayer = layerGo;
        backHomeShade = shade;
        backHomePanel = go;
    }

    /// 存档并退出：把当前关卡/金币/今日营收写入存档槽，再回大厅
    public void BackHomeSaveAndExit()
    {
        var lr = LevelRunner.I;
        if (lr != null)
        {
            // stars 传 0 = 不评级，只更新进度；关卡不前进（与失败存档同语义）
            SaveSlot.Write(lr.currentSlot, lr.Level, lr.Coin, 0, 0, lr.Earned);
            UnityEngine.Debug.Log("[开始菜单] 存档并退出：槽" + lr.currentSlot + " 第" + lr.Level + "关 $" + lr.Coin);
        }
        else UnityEngine.Debug.LogWarning("[开始菜单] 存档时找不到 LevelRunner，未落盘");
        DoBackHome();
    }

    /// 直接退出：不存档，回大厅
    public void BackHomeExitDirect()
    {
        UnityEngine.Debug.Log("[开始菜单] 直接退出（不存档）");
        DoBackHome();
    }

    /// 取消：关掉面板，恢复游戏
    public void CancelBackHome()
    {
        if (backHomeLayer) backHomeLayer.SetActive(false);
        Time.timeScale = prevTimeScale;
        AudioListener.pause = false;
        UnityEngine.Debug.Log("[开始菜单] 取消返回大厅，继续游戏");
    }

    void DoBackHome()
    {
        if (backHomeLayer) backHomeLayer.SetActive(false);
        var lr = LevelRunner.I;
        if (lr) lr.ForceStop();
        if (RestaurantScene.I) RestaurantScene.I.ResetQueue();   // 清客人，回菜单不留残影
        if (OrderBoard.I) OrderBoard.I.ClearRows();
        Open();                       // Open 内部会 boot.HideGame() 收起 GamePanel/HudPanel
        Time.timeScale = 0f;
        AudioListener.pause = true;
        UnityEngine.Debug.Log("[开始菜单] 从游戏内返回大厅");
    }

    // ===== 开始新关卡：有空槽写空槽；4 槽全满 → 让玩家选一份覆盖 =====
    void OnNewGameClicked()
    {
        UnityEngine.Debug.Log("[开始菜单] 点了新游戏");

        // ★ v4：存档满 → 弹覆盖选择面板，让玩家挑一份覆盖后从第 1 关开始
        if (SaveSlot.IsFull())
        {
            BuildOverwritePanel();
            RefreshOverwritePanel();
            if (overwritePanel) { overwritePanel.SetActive(true); overwritePanel.transform.SetAsLastSibling(); }
            UnityEngine.Debug.Log("[开始菜单] 4 槽已满 → 弹覆盖选择面板");
            return;
        }

        // 有空槽：写第一个空槽，不再清空别的存档
        int free = SaveSlot.FirstFreeSlot();
        pendingNewGame = true; pendingSlot = free;
        if (confirmText)
            confirmText.text = SaveSlot.AnySave()
                ? $"从第 1 关开始营业。\n存档将写入 {free} 号空槽，其它存档保留。\n确定吗？"
                : "从第 1 关开始营业。\n存档将写入 1 号槽。";
        if (confirmPanel) confirmPanel.SetActive(true);
    }

    void OnConfirmYes()
    {
        if (confirmPanel) confirmPanel.SetActive(false);

        // ★ v2：删除存档分支（不进游戏，清档后刷新卡片）
        if (pendingDeleteSlot > 0)
        {
            int ds = pendingDeleteSlot;
            SaveSlot.ClearSlot(ds);
            UnityEngine.Debug.Log("[开始菜单] 已删除存档 " + ds);
            pendingDeleteSlot = -1;
            Refresh();
            return;
        }

        UnityEngine.Debug.Log("[开始菜单] 点了是 → 开局");
        // ★ v4：新游戏写空槽，不再 DeleteAll 清光其它存档
        if (pendingNewGame)
        {
            int ns = pendingSlot > 0 ? pendingSlot : SaveSlot.FirstFreeSlot();
            SaveSlot.ClearSlot(ns);
            if (boot) boot.BeginRun(ns, 1);
        }
        else if (pendingSlot > 0) { SaveSlot.ClearSlot(pendingSlot); if (boot) boot.BeginRun(pendingSlot, 1); }

        pendingNewGame = false; pendingSlot = -1;
    }

    public void CloseConfirmPanel()
    {
        UnityEngine.Debug.Log("[开始菜单] 点了否");
        if (confirmPanel) confirmPanel.SetActive(false);   // 同步关，别包 Invoke/协程
        pendingDeleteSlot = -1;                            // ★ 取消删除
                                                           // 不清存档、不开关卡、不动 startPanel
    }

    // ===== ★ v4：满档覆盖选择面板（运行时构建，独立 Canvas 层） =====
    void BuildOverwritePanel()
    {
        if (overwritePanel) return;
        if (!cjkFont) InitCjkFont();

        var layerGo = new GameObject("OverwriteLayer_Runtime", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var lc = layerGo.GetComponent<Canvas>();
        lc.renderMode = RenderMode.ScreenSpaceOverlay;
        lc.sortingOrder = 520;
        var lsc = layerGo.GetComponent<CanvasScaler>();
        lsc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        lsc.referenceResolution = new Vector2(1920f, 1080f);
        lsc.matchWidthOrHeight = 0.5f;
        var lrt = (RectTransform)layerGo.transform;
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = lrt.offsetMax = Vector2.zero;

        var shade = new GameObject("OW_Shade", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        var sr = (RectTransform)shade.transform;
        sr.SetParent(lrt, false);
        sr.anchorMin = Vector2.zero; sr.anchorMax = Vector2.one;
        sr.offsetMin = sr.offsetMax = Vector2.zero;
        shade.GetComponent<UnityEngine.UI.Image>().color = new Color(0.06f, 0.05f, 0.08f, 0.78f);

        var go = new GameObject("OW_Panel", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(lrt, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(760f, 700f);
        go.GetComponent<UnityEngine.UI.Image>().color = new Color(0.16f, 0.12f, 0.18f, 0.98f);

        MakeText(rt, "存档已满 · 选择一份覆盖", 34, new Vector2(0f, 300f), new Vector2(700f, 56f));
        MakeText(rt, "4 个存档槽已用完，请选择一份覆盖并从第 1 关重新开始", 20,
                 new Vector2(0f, 248f), new Vector2(720f, 44f));

        // 4 个存档按钮：显示各槽摘要，点击 = 选它覆盖（再二次确认）
        for (int i = 0; i < SaveSlot.SLOT_COUNT; i++)
        {
            int slot = i + 1;
            float y = 170f - i * 112f;
            var b = MakeButton(rt, "覆盖存档 " + slot, new Vector2(0f, y), new Vector2(640f, 92f));
            b.name = "OW_Slot" + slot;
            var label = b.GetComponentInChildren<TMP_Text>();
            if (label) { label.fontSize = 22; label.alignment = TextAlignmentOptions.MidlineLeft; }
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => OnOverwritePicked(slot));
        }

        var cancel = MakeButton(rt, "取 消", new Vector2(0f, -292f), new Vector2(220f, 56f));
        cancel.name = "OW_Cancel";
        cancel.onClick.RemoveAllListeners();
        cancel.onClick.AddListener(CloseOverwritePanel);

        // ★ 内嵌二次确认条：盖在面板自身之上（同一 Canvas，不怕被遮）
        var box = new GameObject("OW_ConfirmBox", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        var btr = (RectTransform)box.transform;
        btr.SetParent(rt, false);
        btr.anchorMin = btr.anchorMax = new Vector2(0.5f, 0.5f);
        btr.pivot = new Vector2(0.5f, 0.5f);
        btr.anchoredPosition = Vector2.zero;
        btr.sizeDelta = new Vector2(620f, 260f);
        box.GetComponent<UnityEngine.UI.Image>().color = new Color(0.10f, 0.07f, 0.12f, 1f);
        overwriteConfirmTitle = MakeText(btr, "确定覆盖这份存档？", 26, new Vector2(0f, 78f), new Vector2(560f, 60f));
        var yes = MakeButton(btr, "确定覆盖", new Vector2(-120f, -30f), new Vector2(220f, 64f));
        yes.name = "OW_Yes";
        yes.onClick.RemoveAllListeners();
        yes.onClick.AddListener(ConfirmOverwrite);
        var no = MakeButton(btr, "返 回", new Vector2(120f, -30f), new Vector2(220f, 64f));
        no.name = "OW_No";
        no.onClick.RemoveAllListeners();
        no.onClick.AddListener(() => { if (overwriteConfirmBox) overwriteConfirmBox.SetActive(false); });
        box.SetActive(false);
        overwriteConfirmBox = box;

        layerGo.SetActive(false);
        overwritePanel = layerGo;
        UnityEngine.Debug.Log("[开始菜单] 满档覆盖面板已构建（含内嵌确认条）");
    }

    void RefreshOverwritePanel()
    {
        if (!overwritePanel) return;
        for (int s = 1; s <= SaveSlot.SLOT_COUNT; s++)
        {
            var b = overwritePanel.transform.Find("OW_Panel/OW_Slot" + s);
            if (!b) continue;
            var label = b.GetComponentInChildren<TMP_Text>();
            // 每槽两行：第 N 档 + 摘要（用 OneLine，避免长文本撑破按钮）
            if (label) label.text = $"  存档 {s}　{SaveSlot.OneLine(s)}";
        }
    }

    void OnOverwritePicked(int slot)
    {
        pendingOverwriteSlot = slot;
        if (overwriteConfirmTitle)
            overwriteConfirmTitle.text = $"确定覆盖存档 {slot} 吗？\n该进度将清空，从第 1 关重新开始。";
        if (overwriteConfirmBox)
        {
            overwriteConfirmBox.SetActive(true);
            overwriteConfirmBox.transform.SetAsLastSibling();   // 压在 4 张卡之上
        }
        UnityEngine.Debug.Log("[开始菜单] 选了覆盖存档 " + slot + " → 内嵌确认条");
    }

    /// <summary>覆盖确认的「是」：由覆盖面板内嵌按钮调用（不占用场景 confirmPanel）</summary>
    public void ConfirmOverwrite()
    {
        int s = pendingOverwriteSlot;
        pendingOverwriteSlot = -1;
        if (overwriteConfirmBox) overwriteConfirmBox.SetActive(false);
        if (overwritePanel) overwritePanel.SetActive(false);
        if (s <= 0) return;
        SaveSlot.ClearSlot(s);
        UnityEngine.Debug.Log("[开始菜单] 已覆盖存档 " + s + "，从第 1 关开始");
        if (boot) boot.BeginRun(s, 1);
    }

    public void CloseOverwritePanel()
    {
        pendingOverwriteSlot = -1;
        if (overwriteConfirmBox) overwriteConfirmBox.SetActive(false);
        if (overwritePanel) overwritePanel.SetActive(false);
        UnityEngine.Debug.Log("[开始菜单] 取消覆盖");
    }

    // ===== 读取存档：展开 4 槽 =====
    void OnContinueClicked()
    {
        if (slotPanel) slotPanel.SetActive(true);
        Refresh();
    }

    void CloseSlotPanel() { if (slotPanel) slotPanel.SetActive(false); }

    void OnSlotPicked(int slot)
    {
        if (!SaveSlot.Has(slot))
        {
            pendingNewGame = false; pendingSlot = slot;
            if (confirmText) confirmText.text = "存档 " + slot + " 是空的。\n在这里从第 1 关开始？";
            if (confirmPanel) confirmPanel.SetActive(true);
            return;
        }
        int lv = Mathf.Clamp(SaveSlot.Level(slot), 1, LevelConfig.TOTAL_LEVELS);
        CloseSlotPanel();
        if (boot) boot.BeginRun(slot, lv);
    }

    // ===== 设置面板：运行时构建（音量滑条 + 关闭），零场景手术 =====
    void OnSettings()
    {
        if (settingsPanel == null) BuildSettingsPanel();
        settingsPanel.SetActive(!settingsPanel.activeSelf);
    }

    void BuildSettingsPanel()
    {
        settingsPanel = new GameObject("SettingsPanel_Runtime", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)settingsPanel.transform;
        rt.SetParent(panel != null ? panel.transform : transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(620f, 400f);   // ★ 整体放大（原 460x300），更易看清
        settingsPanel.GetComponent<Image>().color = new Color(0.14f, 0.10f, 0.16f, 0.97f);

        MakeText(rt, "设 置", 42, new Vector2(0f, 138f), new Vector2(500f, 56f));
        MakeText(rt, "音效音量", 30, new Vector2(0f, 62f), new Vector2(480f, 44f));
        MakeText(rt, "（拖动滑条调节，下次进游戏仍然生效）", 21, new Vector2(0f, -140f), new Vector2(580f, 32f));

        // ---- 音量滑条 ----
        var sliderGo = new GameObject("VolumeSlider", typeof(RectTransform), typeof(Slider));
        var srt = (RectTransform)sliderGo.transform;
        srt.SetParent(rt, false);
        srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
        srt.anchoredPosition = new Vector2(0f, -16f);
        srt.sizeDelta = new Vector2(440f, 36f);

        var bgRt    = MakeSliderPart(srt, "BG",     new Vector2(0f, 0f), new Vector2(440f, 18f), new Color(1f, 1f, 1f, 0.15f), false);
        var fillRt  = MakeSliderPart(srt, "Fill",   new Vector2(0f, 0f), new Vector2(220f, 18f), new Color(1f, 0.75f, 0.20f), false);
        var handleRt = MakeSliderPart(srt, "Handle", new Vector2(0f, 0f), new Vector2(30f, 34f), new Color(1f, 1f, 1f, 0.95f), true);

        var slider = sliderGo.GetComponent<Slider>();
        slider.fillRect = fillRt;
        slider.handleRect = handleRt;
        slider.targetGraphic = handleRt.GetComponent<Image>();
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = Sfx.GetVolume();
        slider.onValueChanged.AddListener(v => Sfx.SetVolume(v));

        // ---- 关闭按钮 ----
        var close = MakeButton(rt, "关 闭", new Vector2(0f, -88f), new Vector2(210f, 62f));
        var closeLabel = close.GetComponentInChildren<TMP_Text>(true);
        if (closeLabel) closeLabel.fontSize = 32f;   // 按钮放大后字号同步放大
        close.onClick.AddListener(() => settingsPanel.SetActive(false));

        settingsPanel.SetActive(false);   // 默认隐藏，点「设置」再开
    }

    RectTransform MakeSliderPart(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color, bool raycast)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = raycast;      // 只有手柄要接射线，滑条拖动才灵
        return r;
    }

    TMP_Text MakeText(RectTransform parent, string content, float size, Vector2 pos, Vector2 box)
    {
        var go = new GameObject("Txt", typeof(RectTransform));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = box;
        var t = go.AddComponent<TextMeshProUGUI>();
        if (cjkFont) t.font = cjkFont;          // ★ 中文字体，否则中文变红框
        t.text = content;
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Center;
        t.color = new Color(1f, 0.95f, 0.85f);
        t.raycastTarget = false;
        return t;
    }

    Button MakeButton(RectTransform parent, string label, Vector2 pos, Vector2 size)
    {
        var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        go.GetComponent<Image>().color = new Color(1f, 0.62f, 0.30f);

        var txtGo = new GameObject("Label", typeof(RectTransform));
        var tr = (RectTransform)txtGo.transform;
        tr.SetParent(go.transform, false);
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;              // ★ 拉伸铺满整个按钮，文字才能横排居中
        tr.offsetMin = Vector2.zero;
        tr.offsetMax = Vector2.zero;
        var t = txtGo.AddComponent<TextMeshProUGUI>();
        if (cjkFont) t.font = cjkFont;          // ★ 中文字体，否则中文变红框
        t.text = label;
        t.fontSize = 24;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.raycastTarget = false;
        return go.GetComponent<Button>();
    }

    void OnQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

}
