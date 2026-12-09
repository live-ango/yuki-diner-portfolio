using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>结算：通关字幕 + 星级 + 四按钮（下一关 / 重玩 / 选存档 / 返回大厅）
/// v3：通关改走独立「二选一」弹窗（存档并进入下一关 / 返回主页），星级成绩照常显示；
///     失败仍用本面板原四按钮。</summary>
public class ResultPanel : MonoBehaviour
{
    [Header("自身")]
    public CanvasGroup group;

    [Header("文字")]
    public TMP_Text txtTitle;     // 恭喜通关！/ 营业未达标
    public TMP_Text txtSub;       // 第 N 天 · 赚得 $x / $y
    public TMP_Text txtLine;      // 结城台词
    public TMP_Text txtRemain;    // 剩余时间 32 秒

    [Header("星级（3 个 TMP_Text，内容写 ★）")]
    public TMP_Text[] starTexts = new TMP_Text[3];

    [Header("四按钮")]
    public Button btnNext;
    public Button btnRetry;
    public Button btnSlot;
    public Button btnLobby;

    [Header("钩子")]
    public StartMenu startMenu;

    // ★ v3：通关二选一弹窗（运行时构建，独立 Canvas 层，不碰场景 YAML）
    GameObject winLayer;
    GameObject loseLayer;   // ★ 失败弹窗：运行时独立 Canvas，绕开场景 Box/BtnCol 布局偏移
    TMP_FontAsset cjkFont;
    TMP_Text winStars;
    bool isLastWin;

    void Reset() { group = GetComponent<CanvasGroup>(); }

    void Awake() { if (!group) group = GetComponent<CanvasGroup>(); }   // ★ 漏拖槽也不至于盖屏

    void Start()
    {
        // ★ 统一走 bound 标志：物体由 EnsureReady 激活时，Start 会在这里注册；
        //   若 EnsureReady 已抢先注册过则跳过，杜绝一次点击触发两次。
        if (!bound)
        {
            bound = true;
            if (btnNext)  btnNext.onClick.AddListener(OnNext);
            if (btnRetry) btnRetry.onClick.AddListener(OnRetry);
            if (btnSlot)  btnSlot.onClick.AddListener(() => BackToMenu(true));
            if (btnLobby) btnLobby.onClick.AddListener(() => BackToMenu(false));
        }
        // ★ 关键：Start 可能在 SetActive(true) 后的「下一帧」才执行（Unity 延时调用）。
        //   若此刻 ShowLose 已经要求显示（wantShow=true），绝不能再 HideInstant 把面板 alpha 打回 0。
        if (!wantShow) HideInstant();
    }
    bool wantShow;   // ShowLose 显示请求标志：阻止 Start 的延迟初始隐藏覆盖显示

    public void ShowWin(int level, float earned, float goal, float remain, int stars, bool isLast)
    {
        // ★ v3：通关走独立二选一弹窗；老结算面板保持隐藏（它只服务失败结算）
        isLastWin = isLast;
        HideInstant();
        BuildWinDialog();

        if (winLayer)
        {
            var texts = winLayer.GetComponentsInChildren<TMP_Text>(true);
            foreach (var t in texts)
            {
                switch (t.name)
                {
                    case "W_Title":
                        t.text = isLast ? "★ 全部通关！" : "恭喜通关！";
                        t.color = new Color(1f, 0.85f, 0.30f);
                        break;
                    case "W_Sub":
                        t.text = $"第 {level} 天 · 赚得 ${earned:0} / 指标 ${goal:0}";
                        break;
                    case "W_Line":
                        t.text = LevelConfig.WinLine(level);
                        break;
                    case "W_Remain":
                        t.text = isLast ? "全部关卡已完成 ❤" : "剩余时间 " + remain.ToString("0") + " 秒";
                        break;
                    case "W_Stars":
                        winStars = t;
                        int n = Mathf.Clamp(stars, 0, 3);
                        t.text = new string('★', n) + new string('☆', 3 - n);
                        break;
                }
            }
            var nextBtn = winLayer.transform.Find("W_Panel/Btn_Next");
            if (nextBtn)
            {
                nextBtn.gameObject.SetActive(!isLast);   // 最后一关没有下一关，只留「返回主页」
                var t = nextBtn.GetComponentInChildren<TMP_Text>();
                if (t) t.text = "存档并进入第 " + (level + 1) + " 天";
            }
            winLayer.SetActive(true);
            winLayer.transform.SetAsLastSibling();
        }

        UnityEngine.Debug.Log("[结算] 通关二选一弹窗：第 " + level + " 天 ★" + stars
                            + "（存档已在通关时写入）");
    }

    public void ShowLose(int level, float earned, float goal)
    {
        wantShow = true;
        HideWinDialog();                         // 失败不弹通关窗
        HideInstant();                           // 旧场景面板彻底不用，保持隐藏
        BuildLoseDialog();                       // 运行时独立弹窗，布局完全自控

        if (loseLayer)
        {
            var texts = loseLayer.GetComponentsInChildren<TMP_Text>(true);
            foreach (var t in texts)
            {
                switch (t.name)
                {
                    case "L_Sub":
                        t.text = $"第 {level} 天\n赚得 ${earned:0} / 指标 ${goal:0}\n还差 ${(goal - earned):0}，再试一次！";
                        break;
                    case "L_Line":
                        t.text = LevelConfig.LoseLine();
                        break;
                }
            }
            loseLayer.SetActive(true);
            loseLayer.transform.SetAsLastSibling();
        }
        UnityEngine.Debug.Log("[结算] 失败弹窗：第 " + level + " 天 赚得 $" + earned + " / 指标 $" + goal);
    }

    // ★ 场景里正文 txtSub 位置偏下，与按钮重叠。把标题/星级/正文/台词压缩到面板上半部，
    //   按钮留在下半部（y≤-120），两者不再打架。坐标相对各自父容器（Box 居中于面板）。
    void LayoutLoseText()
    {
        void Place(TMP_Text t, float y, float h)
        {
            if (!t) return;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(560f, h);
            rt.anchoredPosition = new Vector2(0f, y);
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
        }
        Place(txtTitle,  185f, 70f);   // 标题
        Place(txtSub,     65f, 110f);  // 第N天/赚得/还差（三行）
        Place(txtLine,    -8f, 50f);   // 结城台词
        if (txtRemain) Place(txtRemain, -8f, 40f);
        // 星级三个：横排在标题下方（各占一列，避免叠在一点）
        if (starTexts != null)
            for (int i = 0; i < starTexts.Length; i++)
            {
                if (!starTexts[i]) continue;
                Place(starTexts[i], 125f, 60f);
                var srt = starTexts[i].rectTransform;
                srt.sizeDelta = new Vector2(80f, 60f);
                srt.anchoredPosition = new Vector2((i - (starTexts.Length - 1) * 0.5f) * 90f, 125f);
            }
    }

    // ★ 场景里失败面板 4 个按钮的 anchoredPosition 全是 (0,0)，全部重叠在中央 →
    //   通关走独立弹窗看不到，失败时文字才挤成一团。这里运行时纵向均匀排开。
    void LayoutLoseButtons()
    {
        // ★ 场景里按钮嵌在 BtnCol(带 VerticalLayoutGroup, anchor 靠右) → Box 里，
        //   布局组件每帧覆盖坐标，怎么设 anchoredPosition 都被打回、全挤在右侧正文上。
        //   彻底解法：把 4 个按钮 reparent 到 ResultPanel 根下，脱离所有布局组件，
        //   直接给相对面板中心的绝对坐标（与存档卡 2×2 重排同一套成功经验）。
        var order = new System.Collections.Generic.List<Button>();
        // ★ 只排当前可见的按钮：失败时 btnNext 已隐藏，不占位
        foreach (var b in new[] { btnNext, btnRetry, btnSlot, btnLobby })
            if (b && b.gameObject.activeSelf) order.Add(b);

        // 纵向排在面板下半部（面板高约 620，底边 -310；正文在 0 以上）
        const float step = 72f;
        const float baseY = -120f;
        for (int i = 0; i < order.Count; i++)
        {
            var b = order[i];
            var rt = b.GetComponent<RectTransform>();
            rt.SetParent(transform, false);                  // 脱离 Box/BtnCol 布局链
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(440f, 70f);
            // btnNext 在通关后才用（通关走独立弹窗），隐藏时仍摆好位置不影响
            rt.anchoredPosition = new Vector2(0f, baseY - i * step);

            foreach (var t in b.GetComponentsInChildren<TMP_Text>(true))
            {
                var lrt = t.rectTransform;
                lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
                lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
                t.alignment = TextAlignmentOptions.Center;
                t.enableWordWrapping = false;
                t.fontSize = 30f;
                t.raycastTarget = false;
            }
        }
        // 隐藏空的 BtnCol 容器（避免留下空白）
        var oldCol = transform.Find("Box/BtnCol");
        if (oldCol) oldCol.gameObject.SetActive(false);
    }

    void SetStars(int n)
    {
        if (starTexts == null) return;
        for (int i = 0; i < starTexts.Length; i++)
        {
            if (!starTexts[i]) continue;
            bool on = i < n;
            starTexts[i].text  = on ? "★" : "☆";
            starTexts[i].color = on ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 1f, 1f, 0.25f);
            starTexts[i].transform.localScale = on ? Vector3.one * 1.15f : Vector3.one;
        }
    }

    // ★ 只用 CanvasGroup 控制显隐，绝不用 SetActive 关掉自身：
    //   物体一旦失活，Start() 里的按钮监听就再也不会注册（Unity 常见自锁坑）
    //   显隐带渐入渐出，结算有过渡感；用 unscaled 时间，不怕暂停。
    Coroutine fadeCo;

    // ★ 关键修复：ResultPanel 的 GameObject 在场景里是 m_IsActive:0（从未激活）。
    //   后果①：Start() 从未执行 → 4 个按钮的 onClick 监听全没注册（按钮点了没反应）；
    //   后果②：挂在它上面的协程不执行 → Show() 的渐入 Fade 跑不起来，alpha 停在 0 →
    //          「第 N 天未达标」确实触发了，但玩家看不到失败弹窗。
    //   这里在显示前补做这两件事，并让 Show() 走无条件瞬时显示，彻底绕开协程依赖。
    void EnsureReady()
    {
        if (!group) group = GetComponent<CanvasGroup>();
        if (!gameObject.activeSelf) gameObject.SetActive(true);   // 激活物体，Start() 会被调用
        transform.SetAsLastSibling();                             // 提到 Canvas 最上层，盖住游戏画面
        DarkenBackdrop();                                         // 加深失败面板底板，正文更清晰
        // 物体刚激活时 Start() 会注册监听并 HideInstant()；下面 Show() 会立刻把 alpha 拉满。
        if (!bound)
        {
            bound = true;
            if (btnNext)  btnNext.onClick.AddListener(OnNext);
            if (btnRetry) btnRetry.onClick.AddListener(OnRetry);
            if (btnSlot)  btnSlot.onClick.AddListener(() => BackToMenu(true));
            if (btnLobby) btnLobby.onClick.AddListener(() => BackToMenu(false));
        }
    }
    bool bound;   // 防重复注册（Start 里也可能注册过）

    // ★ 失败面板原底板是浅色半透明，游戏画面透出来导致正文对比度低。
    //   给 Box 底板加深成深色不透明，并加一层全屏遮罩，读起来更清楚。
    void DarkenBackdrop()
    {
        var box = transform.Find("Box");
        Image plate = null;
        if (box != null) plate = box.GetComponent<Image>();
        if (plate != null)
            plate.color = new Color(0.16f, 0.12f, 0.18f, 0.97f);
        else if (box != null)
        {
            plate = box.gameObject.AddComponent<Image>();
            plate.color = new Color(0.16f, 0.12f, 0.18f, 0.97f);
        }
        // 全屏半透明遮罩（放在最底，盖住游戏画面但不挡面板文字）
        if (transform.Find("LoseShade_Runtime") == null)
        {
            var shadeGo = new GameObject("LoseShade_Runtime", typeof(RectTransform), typeof(Image));
            var srt = (RectTransform)shadeGo.transform;
            srt.SetParent(transform, false);
            srt.SetAsFirstSibling();
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
            srt.offsetMin = srt.offsetMax = Vector2.zero;
            var simg = shadeGo.GetComponent<Image>();
            simg.color = new Color(0.05f, 0.04f, 0.08f, 0.55f);
            simg.raycastTarget = true;   // 吞掉底层游戏点击
        }
    }

    public void Show()
    {
        wantShow = true;
        if (!group) return;
        group.alpha = 1f;                 // ★ 瞬时显示，不依赖协程（未激活物体协程不跑）
        group.interactable = true;
        group.blocksRaycasts = true;
        if (fadeCo != null) { StopCoroutine(fadeCo); fadeCo = null; }
    }

    public void Hide()
    {
        wantShow = false;
        HideInstant();   // ★ 统一瞬时隐藏，不依赖协程（本物体常被停用，协程不可靠）
    }

    /// <summary>立即隐藏（不过场）：回大厅时 GamePanel 会被收起，渐隐协程来不及跑完</summary>
    public void HideInstant()
    {
        wantShow = false;
        HideLoseDialog();   // ★ 独立失败弹窗同步收起（放在 return 前，覆盖所有关闭路径）
        if (fadeCo != null) { StopCoroutine(fadeCo); fadeCo = null; }
        if (!group) return;
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
    }

    IEnumerator Fade(float from, float to, float seconds)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / seconds;
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t));
            yield return null;
        }
    }

    // ===== 四按钮行为（失败结算仍用） =====
    void OnNext()
    {
        var lr = LevelRunner.I; if (!lr) return;
        int slot = lr.currentSlot, nextLv = lr.Level + 1;
        SaveSlot.Write(slot, nextLv, lr.Coin, 0, 0, 0f);   // ★ 用 lr.Coin，不读旧存档金币（修复 v1 回退 bug）
        HideWinDialog();
        Hide();
        Time.timeScale = 1f;
        lr.StartLevel(nextLv);
    }

    void OnRetry()
    {
        var lr = LevelRunner.I; if (!lr) return;
        int lv = lr.Level;
        HideWinDialog();
        Hide();
        Time.timeScale = 1f;
        lr.StartLevel(lv);                                          // 同关重开，不清星
    }

    void BackToMenu(bool focusSlot)
    {
        HideWinDialog();
        var lr = LevelRunner.I;
        int slot = lr ? lr.currentSlot : 0;
        if (lr) lr.ForceStop();
        HideInstant();                    // ★ StartMenu.Open 会收起 GamePanel，渐隐来不及，直接收
        if (startMenu)
        {
            startMenu.Open();
            if (focusSlot) startMenu.FocusSlot(slot);
        }
        Time.timeScale = 0f;                                        // 菜单期间继续冻住
    }

    // ===== ★ v3：通关二选一弹窗（运行时构建） =====
    void BuildWinDialog()
    {
        if (winLayer) return;
        if (!cjkFont)
            foreach (var t in FindObjectsOfType<TMP_Text>(true))
                if (t && t.font && t.font.name.Contains("msyh")) { cjkFont = t.font; break; }

        var layerGo = new GameObject("WinDialogLayer_Runtime", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var lc = layerGo.GetComponent<Canvas>();
        lc.renderMode = RenderMode.ScreenSpaceOverlay;
        lc.sortingOrder = 510;
        var lsc = layerGo.GetComponent<CanvasScaler>();
        lsc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        lsc.referenceResolution = new Vector2(1920f, 1080f);
        lsc.matchWidthOrHeight = 0.5f;
        var lrt = (RectTransform)layerGo.transform;
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = lrt.offsetMax = Vector2.zero;

        // 全屏遮罩：吞掉底层点击（汉堡/菜品/返回主页按钮都点不到）
        var shade = new GameObject("W_Shade", typeof(RectTransform), typeof(Image));
        var shrt = (RectTransform)shade.transform;
        shrt.SetParent(lrt, false);
        shrt.anchorMin = Vector2.zero; shrt.anchorMax = Vector2.one;
        shrt.offsetMin = shrt.offsetMax = Vector2.zero;
        shade.GetComponent<Image>().color = new Color(0.06f, 0.05f, 0.08f, 0.72f);

        var go = new GameObject("W_Panel", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(lrt, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(760f, 620f);
        go.GetComponent<Image>().color = new Color(0.16f, 0.12f, 0.18f, 0.98f);

        WinText(rt, "W_Title",  "恭喜通关！", 46, new Vector2(0f, 245f), new Vector2(660f, 64f), new Color(1f, 0.85f, 0.30f));
        WinText(rt, "W_Sub",    "", 28, new Vector2(0f, 170f), new Vector2(660f, 50f), new Color(1f, 0.95f, 0.85f));
        WinText(rt, "W_Stars",  "★★★", 60, new Vector2(0f, 92f), new Vector2(660f, 76f), new Color(1f, 0.85f, 0.30f));
        WinText(rt, "W_Line",   "", 26, new Vector2(0f, 24f), new Vector2(660f, 50f), new Color(1f, 0.92f, 0.80f));
        WinText(rt, "W_Remain", "", 24, new Vector2(0f, -32f), new Vector2(660f, 44f), new Color(0.95f, 0.80f, 0.60f));

        var next = WinButton(rt, "Btn_Next", "存档并进入下一关", new Vector2(0f, -140f), new Vector2(520f, 84f), new Color(1f, 0.62f, 0.30f));
        next.onClick.AddListener(OnNext);
        var home = WinButton(rt, "Btn_Home", "返回主页", new Vector2(0f, -242f), new Vector2(520f, 76f), new Color(0.42f, 0.36f, 0.48f));
        home.onClick.AddListener(() => BackToMenu(false));

        layerGo.SetActive(false);
        winLayer = layerGo;
        UnityEngine.Debug.Log("[结算] 通关二选一弹窗已构建");
    }

    TMP_Text WinText(RectTransform parent, string name, string content, int size, Vector2 pos, Vector2 box, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = box;
        var t = go.AddComponent<TextMeshProUGUI>();
        if (cjkFont) t.font = cjkFont;
        t.text = content;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        t.raycastTarget = false;
        return t;
    }

    Button WinButton(RectTransform parent, string name, string label, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        go.GetComponent<Image>().color = color;

        var txtGo = new GameObject("Label", typeof(RectTransform));
        var tr = (RectTransform)txtGo.transform;
        tr.SetParent(go.transform, false);
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
        tr.offsetMin = tr.offsetMax = Vector2.zero;
        var t = txtGo.AddComponent<TextMeshProUGUI>();
        if (cjkFont) t.font = cjkFont;
        t.text = label;
        t.fontSize = 32;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.raycastTarget = false;
        return go.GetComponent<Button>();
    }

    void HideWinDialog() { if (winLayer) winLayer.SetActive(false); }
    void HideLoseDialog() { if (loseLayer) loseLayer.SetActive(false); }

    // ===== ★ v4：失败弹窗（运行时构建，与通关弹窗同一套独立 Canvas） =====
    //   旧场景面板的 Box/BtnCol 有布局组件与偏移，文字挂在 Box 局部坐标、按钮 reparent 到根，
    //   两套坐标叠加导致正文压在按钮上。这里完全不复用场景层级，自己建全屏 Canvas + 面板，
    //   坐标全部相对面板中心，失败不显示星级，三个按钮纵向均匀排开。
    void BuildLoseDialog()
    {
        if (loseLayer) return;
        if (!cjkFont)
            foreach (var t in FindObjectsOfType<TMP_Text>(true))
                if (t && t.font && t.font.name.Contains("msyh")) { cjkFont = t.font; break; }

        var layerGo = new GameObject("LoseDialogLayer_Runtime", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var lc = layerGo.GetComponent<Canvas>();
        lc.renderMode = RenderMode.ScreenSpaceOverlay;
        lc.sortingOrder = 510;
        var lsc = layerGo.GetComponent<CanvasScaler>();
        lsc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        lsc.referenceResolution = new Vector2(1920f, 1080f);
        lsc.matchWidthOrHeight = 0.5f;
        var lrt = (RectTransform)layerGo.transform;
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = lrt.offsetMax = Vector2.zero;

        // 全屏遮罩：吞掉底层点击
        var shade = new GameObject("L_Shade", typeof(RectTransform), typeof(Image));
        var shrt = (RectTransform)shade.transform;
        shrt.SetParent(lrt, false);
        shrt.anchorMin = Vector2.zero; shrt.anchorMax = Vector2.one;
        shrt.offsetMin = shrt.offsetMax = Vector2.zero;
        shade.GetComponent<Image>().color = new Color(0.06f, 0.05f, 0.08f, 0.72f);
        shade.GetComponent<Image>().raycastTarget = true;

        // 面板：760×700
        var go = new GameObject("L_Panel", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(lrt, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(760f, 700f);
        go.GetComponent<Image>().color = new Color(0.16f, 0.12f, 0.18f, 0.98f);

        // 标题
        WinText(rt, "L_Title", "营业未达标", 46, new Vector2(0f, 265f), new Vector2(680f, 70f), new Color(0.92f, 0.45f, 0.40f));
        // 正文三行：第 N 天 / 赚得 / 还差（autoSizing 让三行都塞进一个框）
        var sub = WinText(rt, "L_Sub", "", 32, new Vector2(0f, 150f), new Vector2(680f, 170f), new Color(1f, 0.94f, 0.84f));
        sub.enableAutoSizing = true; sub.fontSizeMin = 20f; sub.fontSizeMax = 32f;
        // 结城台词
        var line = WinText(rt, "L_Line", "", 26, new Vector2(0f, 20f), new Vector2(680f, 90f), new Color(1f, 0.72f, 0.62f));
        line.enableWordWrapping = true; line.enableAutoSizing = true; line.fontSizeMin = 18f; line.fontSizeMax = 26f;

        // 三个按钮：重试 / 选存档 / 返回大厅，纵向均匀排开（面板下半部）
        var retry = WinButton(rt, "L_BtnRetry", "重玩本关", new Vector2(0f, -110f), new Vector2(520f, 84f), new Color(0.92f, 0.55f, 0.28f));
        retry.onClick.AddListener(OnRetry);
        var slot = WinButton(rt, "L_BtnSlot", "选存档", new Vector2(0f, -215f), new Vector2(520f, 76f), new Color(0.38f, 0.33f, 0.45f));
        slot.onClick.AddListener(() => BackToMenu(true));
        var lobby = WinButton(rt, "L_BtnLobby", "返回大厅", new Vector2(0f, -305f), new Vector2(520f, 76f), new Color(0.30f, 0.26f, 0.36f));
        lobby.onClick.AddListener(() => BackToMenu(false));

        layerGo.SetActive(false);
        loseLayer = layerGo;
        UnityEngine.Debug.Log("[结算] 失败弹窗已构建");
    }
}







