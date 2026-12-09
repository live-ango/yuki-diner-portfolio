using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

// 挂在 Canvas 下的 OrderBoard：显示单 / 掉耐心 / 制作中 / 交付。
// 订单唯一入口 = 客人下单（RestaurantScene.PublishOrder → AddOrder）。
// autoFill 幽灵单兜底已整块移除：没有客人就没有单，空场下单一律不亮，刷钱口已封死。
public class OrderBoard : MonoBehaviour
{
    public static OrderBoard I;

    [Header("模板")]
    public GameObject rowPrefab;
    public RectTransform content;

    private class Row
    {
        public GameObject go;
        public TMP_Text label;
        public Slider bar;
        public List<string> names = new List<string>();
        public int orderId = -1;
        public float left, total;          // 与客人头顶耐心 1:1 同速同长
        public float prepTotal = 2.5f;      // Σ dish.prepSeconds，AddOrder 时算好
        public bool cooking;
        public float cookLeft;
        public bool waitingComplete;
        public float hiddenFor;
    }

    private readonly List<Row> rows = new List<Row>();

    void Awake()
    {
        I = this;
        if (!content) content = (RectTransform)transform;
        EnlargeBoard();
    }
    void OnDestroy() { if (I == this) I = null; }

    // ★ 点餐板整体放大：往右边的留白扩，不往左挤「现金/菜名/金额」三行。
    //   1920x1080 参考分辨率下，板原先 275x270，行宽被 Content 的 -170 宽度压到极窄，
    //   菜名一长就折成小字。现在板 410x360、行 354 宽、字号 30，文字与耐心条上下分层。
    void EnlargeBoard()
    {
        var board = (RectTransform)transform;
        board.anchorMin = board.anchorMax = new Vector2(1f, 1f);
        board.pivot = new Vector2(1f, 1f);
        board.anchoredPosition = new Vector2(-12f, -18f);
        board.sizeDelta = new Vector2(410f, 360f);

        // 浅绿底板跟着板框铺满，稍微提高不透明度让黑字更清楚；纯展示不拦点击。
        var bg = transform.Find("Image") as RectTransform;
        if (bg)
        {
            bg.anchorMin = Vector2.zero;
            bg.anchorMax = Vector2.one;
            bg.pivot = new Vector2(0.5f, 0.5f);
            bg.offsetMin = new Vector2(8f, 8f);
            bg.offsetMax = new Vector2(-8f, -8f);
            var bgImg = bg.GetComponent<Image>();
            if (bgImg)
            {
                var c = bgImg.color;
                c.a = Mathf.Max(c.a, 0.72f);
                bgImg.color = c;
                bgImg.raycastTarget = false;
            }
        }

        if (!content) return;

        var vlg = content.GetComponent<VerticalLayoutGroup>();
        if (vlg)
        {
            vlg.padding = new RectOffset(14, 14, 12, 12);
            vlg.spacing = 10f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
        }
        var fitter = content.GetComponent<ContentSizeFitter>();
        if (fitter)
        {
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = new Vector2(0f, -10f);
        content.sizeDelta = new Vector2(-28f, 96f);   // 高度交给 ContentSizeFitter 撑开
        Debug.Log("[订单板] 已放大 410x360，行宽约 354，字号 30，文字与耐心条分层");
    }

    // ★ 运行时改造订单行：行更高、文字更大，且文字与绿色耐心条上下分层，不再互相压字。
    void EnlargeRow(GameObject row)
    {
        if (!row) return;

        var rt = row.GetComponent<RectTransform>();
        if (rt)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 100f);
        }
        var le = row.GetComponent<LayoutElement>();
        if (!le) le = row.AddComponent<LayoutElement>();
        le.ignoreLayout = false;
        le.preferredWidth = 354f;
        le.preferredHeight = 100f;
        le.flexibleWidth = 0f;
        le.flexibleHeight = 0f;

        // 板子只是展示，别让行内 Image/Slider 抢走菜品按钮的点击。
        foreach (var img in row.GetComponentsInChildren<Image>(true)) img.raycastTarget = false;

        var patience = row.transform.Find("Pantience") as RectTransform;
        if (patience)
        {
            patience.anchorMin = Vector2.zero;
            patience.anchorMax = Vector2.one;
            patience.pivot = new Vector2(0.5f, 0.5f);
            patience.offsetMin = new Vector2(14f, 26f);   // 底部留给细耐心条
            patience.offsetMax = new Vector2(-14f, -8f);
        }

        var label = row.GetComponentInChildren<TMP_Text>(true);
        if (label)
        {
            var lrt = label.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.offsetMin = new Vector2(0f, 14f);         // ★ 抬高文字，彻底避开绿条
            lrt.offsetMax = new Vector2(-88f, 0f);        // 右侧给菜图标留位
            label.fontSize = 30f;
            label.enableAutoSizing = true;
            label.fontSizeMin = 20f;
            label.fontSizeMax = 30f;
            label.alignment = TextAlignmentOptions.Left;
            label.enableWordWrapping = true;              // 三道菜允许折成两行，字号不被压太小
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
        }

        var fillArea = row.transform.Find("Pantience/Fill Area") as RectTransform;
        if (fillArea)
        {
            fillArea.anchorMin = new Vector2(0f, 0f);
            fillArea.anchorMax = new Vector2(1f, 0f);
            fillArea.pivot = new Vector2(0.5f, 0f);
            fillArea.anchoredPosition = new Vector2(0f, 4f);
            fillArea.sizeDelta = new Vector2(-28f, 8f);   // ★ 细条，不遮字
        }
    }

    // ★ 客人跑单时移除自己的行（RunAwayFlow 调用）
    public void Fail(int orderId)
    {
        for (int i = rows.Count - 1; i >= 0; i--)
        {
            var r = rows[i];
            if (r == null || r.orderId != orderId) continue;
            if (r.go) Destroy(r.go);
            rows.RemoveAt(i);
        }
        Renumber();
    }

    void Update()
    {
        for (int i = rows.Count - 1; i >= 0; i--)
        {
            var r = rows[i];
            if (!r.go) { rows.RemoveAt(i); continue; }

            if (r.waitingComplete)
            {
                if (!r.go.activeSelf) r.hiddenFor += Time.deltaTime;
                if (r.hiddenFor > 1.5f)
                {
                    Destroy(r.go);
                    rows.RemoveAt(i);
                    Renumber();
                }
                continue;
            }

            if (r.cooking)
            {
                r.cookLeft -= Time.deltaTime;
                if (r.bar) r.bar.value = Mathf.Clamp01(r.cookLeft / Mathf.Max(0.1f, r.prepTotal));

                if (r.cookLeft <= 0f)
                {
                    Guest.StartEatById(r.orderId);

                    r.cooking = false;
                    r.waitingComplete = true;
                    r.hiddenFor = 0f;
                    r.go.SetActive(false);
                }
                continue;
            }

            // ★ 耐心与客人头顶那条完全同速同长（left = total = o.patienceSeconds）
            r.left -= Time.deltaTime;
            if (r.bar) r.bar.value = Mathf.Clamp01(r.left / r.total);

            if (r.left <= 0f)
            {
                // 正常流程里客人先 RunAway → Fail() 把行删掉，走不到这里；
                // 留作保险：行寿终只清理自己，绝不去动客人状态。
                Destroy(r.go);
                rows.RemoveAt(i);
                Renumber();
            }
        }
    }

    /// <summary>客人下单后由 RestaurantScene.PublishOrder 调用：亮这一单</summary>
    public void AddOrder(Order o)
    {
        if (!rowPrefab) { Debug.LogWarning("[订单板] Row Prefab 没拖 → 亮不了单"); return; }
        if (o == null || o.dishes == null || o.dishes.Count == 0) return;

        // 幽灵单防线：没有在场客人认领的单一律不上板
        bool owned = false;
        foreach (var g in Guest.All)
            if (g && !g.left && g.myOrder != null && g.myOrder.id == o.id)
            { owned = true; break; }
        if (!owned) return;

        if (rows.Exists(r => r != null && r.orderId == o.id)) return;   // 同单不重复亮

        var picked = new List<string>();
        float prep = 0f;
        foreach (var d in o.dishes)
        {
            if (!d) continue;
            prep += d.prepSeconds;                       // ★ 每道菜按菜卡真实时长累计
            if (!picked.Contains(d.dishName)) picked.Add(d.dishName);
        }
        if (picked.Count == 0) return;

        var go = Instantiate(rowPrefab, content);
        go.transform.SetAsLastSibling();
        go.SetActive(true);
        EnlargeRow(go);                          // ★ 行/字/进度条整体放大
        AttachRowIcons(go, o.dishes);            // ★ 行首贴菜图标（有才贴）

        var label = go.GetComponentInChildren<TMP_Text>(true);
        var bar = go.GetComponentInChildren<Slider>(true);
        if (bar)
        {
            bar.handleRect = null;
            bar.interactable = false;
            UnityEngine.UI.Image keep = null;
            if (bar.fillRect) keep = bar.fillRect.GetComponent<UnityEngine.UI.Image>();
            foreach (var img in go.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                if (img != keep) img.enabled = false;
        }

        float p = Mathf.Max(1f, o.patienceSeconds);     // ★ 与客人头顶耐心条 1:1 对齐
        rows.Add(new Row
        {
            go = go,
            label = label,
            bar = bar,
            names = picked,
            orderId = o.id,
            left = p,
            total = p,
            prepTotal = Mathf.Max(0.5f, prep)
        });
        if (bar) { bar.minValue = 0f; bar.maxValue = 1f; bar.value = 1f; }
        Renumber();
    }

    // ★ 订单行右上角贴菜图标小条（最多 3 枚；没图标的菜直接跳过）
    void AttachRowIcons(GameObject rowGo, List<Dish> dishes)
    {
        if (dishes == null || !rowGo) return;
        if (rowGo.transform.Find("RowIcons_Runtime")) return;

        var holderGo = new GameObject("RowIcons_Runtime", typeof(RectTransform));
        var hrt = (RectTransform)holderGo.transform;
        hrt.SetParent(rowGo.transform, false);
        hrt.anchorMin = hrt.anchorMax = new Vector2(1f, 1f);
        hrt.pivot = new Vector2(1f, 1f);
        hrt.anchoredPosition = new Vector2(-10f, -6f);
        hrt.sizeDelta = new Vector2(88f, 30f);

        int n = 0;
        foreach (var d in dishes)
        {
            if (d == null || d.icon == null || n >= 3) continue;
            var igo = new GameObject("ic", typeof(RectTransform), typeof(Image));
            var irt = (RectTransform)igo.transform;
            irt.SetParent(hrt, false);
            irt.anchorMin = irt.anchorMax = new Vector2(0f, 1f);
            irt.pivot = new Vector2(0f, 1f);
            irt.anchoredPosition = new Vector2(n * 30f, 0f);
            irt.sizeDelta = new Vector2(28f, 28f);
            var img = igo.GetComponent<Image>();
            img.sprite = d.icon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            n++;
        }
        if (n == 0) Destroy(holderGo);
    }

    // 点餐台按「下单」：匹配菜名组合 → 变橙「制作中」
    public bool TrySubmit(List<string> chosen)
    {
        if (chosen == null || chosen.Count == 0) return false;
        Debug.Log("[订单板] 收到 " + string.Join("+", chosen) + "，板上 " + rows.Count + " 单");

        foreach (var r in rows)
        {
            if (r.cooking || r.waitingComplete || !r.go || !r.go.activeSelf) continue;
            if (!Same(r.names, chosen)) continue;

            r.cooking = true;
            r.cookLeft = r.prepTotal;                    // ★ 按菜卡 prepSeconds 总和制作
            if (r.label) r.label.text = "制作中 " + string.Join(" + ", r.names);
            if (r.bar && r.bar.fillRect)
            {
                var img = r.bar.fillRect.GetComponent<UnityEngine.UI.Image>();
                if (img) img.color = new Color(1f, 0.55f, 0f, 1f);
            }
            return true;
        }
        return false;
    }

    public void Complete(int orderId)
    {
        var r = rows.Find(x => x.orderId == orderId);
        if (r == null) return;
        if (r.label) r.label.text = "搞定！";
        if (r.bar) r.bar.value = 1f;
        r.cooking = false;
        r.waitingComplete = true;
        r.hiddenFor = 0f;
        if (r.go) r.go.SetActive(false);
    }

    /// <summary>结算清场用：把板上所有单连同行物体一起清掉</summary>
    public void ClearRows()
    {
        for (int i = rows.Count - 1; i >= 0; i--)
        {
            if (rows[i] != null && rows[i].go) Destroy(rows[i].go);
            rows.RemoveAt(i);
        }
    }

    void Renumber()
    {
        int k = 0;
        foreach (var r in rows)
        {
            if (r == null || !r.go) continue;
            if (r.cooking) { if (r.label) r.label.text = "制作中"; continue; }
            if (r.waitingComplete) continue;
            if (r.label) r.label.text = ++k + ". " + string.Join(" + ", r.names);
        }
    }

    static bool Same(List<string> a, List<string> b)
    {
        if (a.Count != b.Count) return false;
        foreach (var s in a) if (!b.Contains(s)) return false;
        return true;
    }
}
