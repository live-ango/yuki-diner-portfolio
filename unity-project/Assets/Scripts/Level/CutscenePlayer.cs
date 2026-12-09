using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 运行时构建的过场播放器（不改场景）：
/// - 序章：封面立绘 + 底部对话框，点击/空格/回车逐句推进，可跳过。
/// - 结局：纯黑屏，居中逐句显示两页文本，最后二选一。
/// 全程使用 unscaledDeltaTime，菜单/结算时 timeScale=0 也能正常播放。
/// </summary>
public class CutscenePlayer : MonoBehaviour
{
    enum Kind { Intro, Ending }

    static CutscenePlayer current;

    Kind kind;
    int slot;
    Sprite cover;
    Action introDone;
    Action<int> endingDone;

    Canvas canvas;
    RectTransform root;
    TMP_FontAsset font;
    TMP_Text label;               // 序章正文 / 结局第二页正文 / 选项收尾
    TMP_Text speaker;
    TMP_Text hint;
    GameObject dialog;
    GameObject choiceRoot;
    Button bgButton;

    // ★ 结局第一页：6 句同屏，逐句「弹出」，乱码中高亮括号关键字
    GameObject page1Root;
    RectTransform[] page1Rows;    // 每句的整行（含高亮字），按行整体淡入
    TMP_Text[] page1Texts;        // 整句（行内富文本 + 高亮关键字）
    string[] page1Full;           // 每句完整富文本（打字机截断用）
    int page1CurLen;              // 当前句可见字符数
    int page1Step;                // 当前打字到第几句（0 开始）
    bool page1Animating;
    bool pageHold;                // 翻页/收尾停顿中，吞掉点击

    string[] lines;
    int page;                 // 结局：0=第一页 1=第二页
    int lineIndex;
    float typed;
    float shown;
    bool typewriting;
    float inputLock;          // 防止开启过场的那一下点击穿透进来
    bool finished;

    const float CharPerSec = 14f;     // ★ 放慢打字，避免看花了眼
    const float PageHold = 1f;    // ★ 每页停留多 1 秒再切
    const string KeyColor = "#FFD24A";   // 高亮关键字颜色（暖金）

    /// <summary>序章：第一关开始前。cover 传开始页封面立绘。</summary>
    public static void PlayIntro(int slot, Sprite cover, Action onDone)
    {
        var p = Create(Kind.Intro);
        p.slot = slot;
        p.cover = cover;
        p.introDone = onDone;
        p.lines = StoryConfig.IntroLines;
        p.Build();
    }

    /// <summary>结局：第七关通关后。onDone 参数为选项下标（0/1）。</summary>
    public static void PlayEnding(int slot, Action<int> onDone)
    {
        var p = Create(Kind.Ending);
        p.slot = slot;
        p.endingDone = onDone;
        p.lines = StoryConfig.EndingPage1;
        p.page1Step = -1;
        p.Build();
    }

    public static void SkipCurrent()
    {
        if (current) current.Finish(-1);
    }

    static CutscenePlayer Create(Kind kind)
    {
        if (current) Destroy(current.gameObject);
        var go = new GameObject("CutscenePlayer_Runtime", typeof(RectTransform),
                                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var p = go.AddComponent<CutscenePlayer>();
        p.kind = kind;
        current = p;
        return p;
    }

    void Awake()
    {
        canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;      // 盖住菜单、游戏、结算弹窗

        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        root = (RectTransform)transform;
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;

        // 中文字体：借用场景现成的 msyh SDF，避免方块
        foreach (var t in Resources.FindObjectsOfTypeAll<TMP_Text>())
        {
            if (t && t.font && t.font.name.Contains("msyh")) { font = t.font; break; }
        }

        inputLock = 0.18f;
    }

    void Build()
    {
        // 全屏底板 + 吞点击的按钮
        var bg = new GameObject("CS_BG", typeof(RectTransform), typeof(Image), typeof(Button));
        var bgr = (RectTransform)bg.transform;
        bgr.SetParent(root, false);
        bgr.anchorMin = Vector2.zero; bgr.anchorMax = Vector2.one;
        bgr.offsetMin = bgr.offsetMax = Vector2.zero;
        var bgImg = bg.GetComponent<Image>();
        bgImg.color = kind == Kind.Intro
            ? new Color(0.03f, 0.025f, 0.04f, 1f)
            : Color.black;
        bgImg.raycastTarget = true;
        bgButton = bg.GetComponent<Button>();
        bgButton.transition = Selectable.Transition.None;
        bgButton.onClick.AddListener(Advance);

        if (kind == Kind.Intro) { BuildIntro(bgr); ShowLine(); }
        else { BuildEnding(bgr); StartPage1(); }
    }

    // ============ 序章 ============
    void BuildIntro(RectTransform bg)
    {
        // 封面立绘：竖版按比例铺满高度，水平居中（1920×1080 参考分辨率下约 826 宽）
        if (cover)
        {
            var go = new GameObject("CS_Cover", typeof(RectTransform), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(bg, false);
            r.anchorMin = new Vector2(0.5f, 0f);
            r.anchorMax = new Vector2(0.5f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(830f, 0f);
            var img = go.GetComponent<Image>();
            img.sprite = cover;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        // 底部对话框
        var d = new GameObject("CS_Dialog", typeof(RectTransform), typeof(Image));
        var dr = (RectTransform)d.transform;
        dr.SetParent(bg, false);
        dr.anchorMin = new Vector2(0f, 0f);
        dr.anchorMax = new Vector2(1f, 0f);
        dr.pivot = new Vector2(0.5f, 0f);
        dr.anchoredPosition = Vector2.zero;
        dr.sizeDelta = new Vector2(0f, 250f);
        d.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.11f, 0.95f);
        dialog = d;

        speaker = MakeText(dr, "CS_Speaker", StoryConfig.IntroSpeaker, 34,
            new Vector2(0f, 86f), new Vector2(1500f, 52f),
            new Color(1f, 0.82f, 0.38f), TextAlignmentOptions.Left);
        label = MakeText(dr, "CS_Line", "", 38,
            new Vector2(0f, 6f), new Vector2(1500f, 120f),
            Color.white, TextAlignmentOptions.TopLeft);
        hint = MakeText(bg, "CS_Hint", "点击继续 ▸", 24,
            new Vector2(0f, 22f), new Vector2(600f, 40f),
            new Color(1f, 1f, 1f, 0.65f), TextAlignmentOptions.BottomRight);
        var hr = hint.rectTransform;
        hr.anchorMin = hr.anchorMax = new Vector2(0.5f, 0f);
        hr.anchoredPosition = new Vector2(660f, 22f);

        MakeSkip(bg, new Vector2(820f, 490f));
    }

    // ============ 结局 ============
    void BuildEnding(RectTransform bg)
    {
        // ---- 第一页：6 句同屏，初始全隐藏，逐句弹出 ----
        var p1 = new GameObject("CS_Page1", typeof(RectTransform));
        var pr = (RectTransform)p1.transform;
        pr.SetParent(bg, false);
        pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
        pr.anchoredPosition = Vector2.zero;
        pr.sizeDelta = new Vector2(1700f, 760f);
        page1Root = p1;

        int n = StoryConfig.EndingPage1.Length;
        page1Rows  = new RectTransform[n];
        page1Texts = new TMP_Text[n];
        page1Full  = new string[n];
        float top = (n - 1) * 54f;                 // 6 行：+270 → -270
        for (int i = 0; i < n; i++)
        {
            // 行容器（做弹出动画用）
            var row = new GameObject("Row" + i, typeof(RectTransform), typeof(CanvasGroup));
            var rr = (RectTransform)row.transform;
            rr.SetParent(pr, false);
            rr.anchorMin = rr.anchorMax = new Vector2(0.5f, 0.5f);
            rr.anchoredPosition = new Vector2(0f, top - i * 108f);
            rr.sizeDelta = new Vector2(1600f, 96f);
            page1Rows[i] = rr;

            // 整句文本：乱码/真实 + 行内高亮关键字（关键字在原位置，括号不显示）
            var t = MakeText(rr, "Txt", "", 36, Vector2.zero, new Vector2(1600f, 90f),
                new Color(0.92f, 0.93f, 0.96f), TextAlignmentOptions.Center);
            t.richText = true;
            t.enableWordWrapping = false;
            page1Texts[i] = t;

            row.SetActive(false);
        }

        // ---- 第二页：复用一个居中文本，逐句正常显示 ----
        label = MakeText(bg, "CS_EndingLine", "", 42,
            Vector2.zero, new Vector2(1500f, 320f),
            new Color(0.97f, 0.96f, 0.93f), TextAlignmentOptions.Center);
        label.enableWordWrapping = true;
        label.gameObject.SetActive(false);

        hint = MakeText(bg, "CS_Hint", "点击继续 ▸", 24,
            new Vector2(0f, -450f), new Vector2(700f, 44f),
            new Color(1f, 1f, 1f, 0.45f), TextAlignmentOptions.Center);

        MakeSkip(bg, new Vector2(820f, 490f));

        // 二选一（先隐藏）
        var c = new GameObject("CS_Choices", typeof(RectTransform));
        var cr = (RectTransform)c.transform;
        cr.SetParent(bg, false);
        cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f);
        cr.anchoredPosition = Vector2.zero;
        cr.sizeDelta = new Vector2(1200f, 500f);
        choiceRoot = c;

        for (int i = 0; i < StoryConfig.EndingChoices.Length; i++)
        {
            int idx = i;
            var b = MakeButton(cr, "CS_Choice" + i, StoryConfig.EndingChoices[idx],
                new Vector2(0f, 70f - i * 130f), new Vector2(760f, 100f));
            b.onClick.AddListener(() => Finish(idx));
        }
        c.SetActive(false);
    }

    // ============ 结局第一页：正常文本 + 关键字高亮放大 ============
    /// <summary>
    /// 生成一行的显示文本：括号里的字高亮并放大一号，括号本身不显示，其余按原文正常显示。
    /// </summary>
    static string BuildEndingRow(string src)
    {
        var sb = new StringBuilder();
        bool inKey = false;
        bool keyOpen = false;
        foreach (char ch in src)
        {
            if (ch == '（') { inKey = true; continue; }
            if (ch == '）')
            {
                inKey = false;
                if (keyOpen) { sb.Append("</size></b></color>"); keyOpen = false; }
                continue;
            }
            if (inKey)
            {
                if (!keyOpen)
                {
                    sb.Append("<color=").Append(KeyColor).Append("><b><size=+6>");
                    keyOpen = true;
                }
                sb.Append(ch);
            }
            else sb.Append(ch);
        }
        if (keyOpen) sb.Append("</size></b></color>");
        return sb.ToString();
    }

    /// <summary>统计富文本里的可见字符数（跳过 &lt;...&gt; 标签）。</summary>
    static int VisibleLength(string rich)
    {
        int n = 0;
        bool tag = false;
        foreach (char ch in rich)
        {
            if (ch == '<') { tag = true; continue; }
            if (ch == '>') { tag = false; continue; }
            if (!tag) n++;
        }
        return n;
    }

    /// <summary>
    /// 打字机用：只显示前 count 个可见字符，完整保留/闭合富文本标签，避免关键字高亮被截断成半个标签。
    /// </summary>
    static string TypedRich(string rich, int count)
    {
        var sb = new StringBuilder();
        bool tag = false;
        int shown = 0;
        int openColor = 0, openBold = 0, openSize = 0;
        for (int i = 0; i < rich.Length; i++)
        {
            char ch = rich[i];
            if (ch == '<')
            {
                tag = true;
                sb.Append(ch);
                continue;
            }
            if (tag)
            {
                sb.Append(ch);
                if (ch == '>')
                {
                    string t = sb.ToString();
                    int p = t.LastIndexOf('<');
                    string last = t.Substring(p);
                    if (last.StartsWith("<color=")) openColor++;
                    else if (last == "</color>") openColor--;
                    else if (last == "<b>") openBold++;
                    else if (last == "</b>") openBold--;
                    else if (last.StartsWith("<size=")) openSize++;
                    else if (last == "</size>") openSize--;
                    tag = false;
                }
                continue;
            }
            if (shown >= count) break;
            sb.Append(ch);
            shown++;
        }
        // 标签被截断在中间时，补上闭合标签，TMP 才不会渲染异常
        if (openSize > 0) sb.Append("</size>");
        if (openBold > 0) sb.Append("</b>");
        if (openColor > 0) sb.Append("</color>");
        return sb.ToString();
    }

    void StartPage1()
    {
        page = 0;
        page1Step = 0;
        pageHold = false;
        hint.text = "点击继续 ▸";
        page1Root.SetActive(true);
        label.gameObject.SetActive(false);
        // 第一句先弹出
        PopRowText(0);
        StartCoroutine(PopRow(page1Rows[0]));
    }

    void PopRowText(int i)
    {
        string full = BuildEndingRow(StoryConfig.EndingPage1[i]);
        page1Full[i] = full;
        page1CurLen = VisibleLength(full);
        shown = 0f;
        typewriting = true;
        page1Texts[i].text = TypedRich(full, 0);
        page1Rows[i].gameObject.SetActive(true);
    }

    System.Collections.IEnumerator PopRow(RectTransform row)
    {
        page1Animating = true;
        var cg = row.GetComponent<CanvasGroup>();
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.32f;
            float k = Mathf.Clamp01(t);
            cg.alpha = k;
            row.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, k);
            yield return null;
        }
        cg.alpha = 1f;
        row.localScale = Vector3.one;
        page1Animating = false;
    }

    /// <summary>翻页停顿：多等 PageHold 秒，避免切换太快。</summary>
    System.Collections.IEnumerator HoldThen(System.Action next)
    {
        pageHold = true;
        if (hint) hint.text = "";
        yield return new WaitForSecondsRealtime(PageHold);
        pageHold = false;
        if (next != null) next();
    }

    Button MakeButton(RectTransform parent, string name, string text, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        go.GetComponent<Image>().color = new Color(0.22f, 0.18f, 0.28f, 0.98f);
        var t = MakeText(r, "Label", text, 36, Vector2.zero, size - new Vector2(30f, 10f),
                         Color.white, TextAlignmentOptions.Center);
        t.raycastTarget = false;
        return go.GetComponent<Button>();
    }

    void MakeSkip(RectTransform parent, Vector2 pos)
    {
        var b = MakeButton(parent, "CS_Skip", "跳 过", pos, new Vector2(150f, 58f));
        b.GetComponent<Image>().color = new Color(0.12f, 0.10f, 0.15f, 0.9f);
        b.onClick.AddListener(() => Finish(-1));
    }

    TMP_Text MakeText(RectTransform parent, string name, string content, int size,
                      Vector2 pos, Vector2 box, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = box;
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font) t.font = font;
        t.text = content;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.enableWordWrapping = false;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    // ============ 推进 ============
    void ShowLine()
    {
        if (finished || lineIndex >= lines.Length) return;
        label.text = lines[lineIndex];
        typed = 0f;
        shown = 0f;
        typewriting = true;
        ApplyTyping();
    }

    void ApplyTyping()
    {
        if (!label) return;
        string full = lines[lineIndex];
        int n = Mathf.Clamp(Mathf.FloorToInt(shown), 0, full.Length);
        label.text = full.Substring(0, n);
    }

    void Advance()
    {
        if (finished || inputLock > 0f || pageHold || page1Animating) return;

        if (kind == Kind.Intro)
        {
            if (typewriting)
            {
                shown = lines[lineIndex].Length;
                typewriting = false;
                ApplyTyping();
                return;
            }
            lineIndex++;
            if (lineIndex < lines.Length) ShowLine();
            else Finish(0);
            return;
        }

        // ===== 结局第一页：六句同屏逐句打字，点击先补全当前句，再推进下一句 =====
        if (page == 0)
        {
            if (typewriting)
            {
                shown = page1CurLen;
                typewriting = false;
                page1Texts[page1Step].text = page1Full[page1Step];
                return;
            }
            int next = page1Step + 1;
            if (next < StoryConfig.EndingPage1.Length)
            {
                page1Step = next;
                PopRowText(next);
                StartCoroutine(PopRow(page1Rows[next]));
            }
            else
            {
                // 六句都显示完毕，多停 1 秒再翻到第二页
                hint.text = "";
                StartCoroutine(HoldThen(ShowPage2));
            }
            return;
        }

        // ===== 结局第二页：正常逐句显示 =====
        if (typewriting)
        {
            shown = lines[lineIndex].Length;
            typewriting = false;
            ApplyTyping();
            return;
        }
        lineIndex++;
        if (lineIndex < lines.Length) { ShowLine(); return; }

        // 第二页播完，多停 1 秒再出选项
        if (label) label.gameObject.SetActive(false);
        StartCoroutine(HoldThen(ShowChoices));
    }

    void ShowPage2()
    {
        page = 1;
        if (page1Root) page1Root.SetActive(false);
        lines = StoryConfig.EndingPage2;
        lineIndex = 0;
        label.gameObject.SetActive(true);
        hint.gameObject.SetActive(true);
        hint.text = "点击继续 ▸";
        ShowLine();
    }

    void ShowChoices()
    {
        if (label) label.gameObject.SetActive(false);
        if (hint) hint.gameObject.SetActive(false);
        if (choiceRoot) choiceRoot.SetActive(true);
    }

    void Update()
    {
        if (finished) return;
        float dt = Time.unscaledDeltaTime;
        if (inputLock > 0f) inputLock -= dt;

        // 打字机：序章、结局两页都用
        if (typewriting)
        {
            shown += dt * CharPerSec;
            if (kind == Kind.Ending && page == 0)
            {
                page1Texts[page1Step].text = TypedRich(page1Full[page1Step], Mathf.FloorToInt(shown));
                if (shown >= page1CurLen)
                {
                    typewriting = false;
                    page1Texts[page1Step].text = page1Full[page1Step];
                }
            }
            else
            {
                ApplyTyping();
                if (shown >= lines[lineIndex].Length) typewriting = false;
            }
        }

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
            Advance();
    }

    void Finish(int choice)
    {
        if (finished) return;
        finished = true;
        if (current == this) current = null;

        if (kind == Kind.Intro)
        {
            StoryConfig.MarkIntro(slot);
            var a = introDone; introDone = null;
            if (a != null) a();
            Destroy(gameObject);
            return;
        }

        StoryConfig.MarkEnding(slot);
        var cb = endingDone; endingDone = null;

        // 选了台词：黑屏上先显示所选那句作收尾，再进结算（两选项有可见差异）
        if (choice >= 0 && StoryConfig.EndingChoices.Length > 0)
        {
            if (choiceRoot) choiceRoot.SetActive(false);
            if (hint) hint.gameObject.SetActive(false);
            if (label)
            {
                label.gameObject.SetActive(true);
                label.text = "「" + StoryConfig.EndingChoices[Mathf.Clamp(choice, 0, StoryConfig.EndingChoices.Length - 1)] + "」";
                label.alignment = TextAlignmentOptions.Center;
            }
            StartCoroutine(EndingOutro(cb, choice));
        }
        else
        {
            if (cb != null) cb(choice);
            Destroy(gameObject);
        }
    }

    System.Collections.IEnumerator EndingOutro(Action<int> cb, int choice)
    {
        yield return new WaitForSecondsRealtime(1.8f);   // 不受 timeScale 影响
        if (cb != null) cb(choice);
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }
}
