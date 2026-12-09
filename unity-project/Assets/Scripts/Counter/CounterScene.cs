using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 点餐台。功能：选菜 → 快照保留下单结果（清空不清零、空菜单不响应、1 秒飘字）。
/// 关卡钩子：ApplyLevel / activeMenuCount（供 RestaurantScene 生成订单时实时读）。
/// ★ 计钱已改为交付制：这里只管出菜，金额全部由 Guest.Pay 在交付时记入 LevelRunner。
/// </summary>
public class CounterScene : MonoBehaviour
{
    // ★ 供 RestaurantScene 实时读取（不要在它自己的 Start 里缓存一次）
    public static CounterScene I { get; private set; }
    public static int ActiveMenuCount => I != null ? I.activeMenuCount : 99;
    public static int GetActiveMenuCount() => ActiveMenuCount;

    void Awake()
    {
        if (I != null && I != this)
            UnityEngine.Debug.LogWarning("[点餐台] 场景里出现第二个 CounterScene，静态实例被覆盖，请检查重复挂载");
        I = this;
        ResolveOrderBoard();
    }

    void OnDestroy()
    {
        if (I == this) I = null;
        cachedBoard = null;
    }

    [System.Serializable]
    public class ItemRow
    {
        public Dish dish;
        public Button button;
        public TMP_Text label;
        public GameObject check;
    }

    [Header("菜单")]
    public List<ItemRow> items = new();

    [Header("下单结果")]
    public TMP_Text orderText;
    public TMP_Text totalText;
    public Button placeButton;
    public Button clearButton;

    // ★ 今日指标显示已收归 LevelRunner（txtGoal 每帧统一写），这里不再持有任何指标文字。

    // ★ 当前关卡激活的菜数，RestaurantScene 生成订单时会读它（防止点到未解锁的菜）
    public int activeMenuCount { get; private set; } = 99;   // 99 = 不限制，旧行为

    private readonly Dictionary<Dish, int> cart = new();

    // 上一单的快照：清空 / 空按下单后，金额停在这里不动
    string lastOrderNames;
    string lastTotalText = "$0";

    // 单例没赋值时的兜底引用：只查找，不擅自激活别人的面板
    OrderBoard cachedBoard;
    OrderBoard Board
    {
        get
        {
            if (OrderBoard.I != null) return OrderBoard.I;
            if (cachedBoard == null) cachedBoard = FindObjectOfType<OrderBoard>(true);
            return cachedBoard;
        }
    }

    void ResolveOrderBoard()
    {
        var b = Board;
        if (b == null)
        {
            UnityEngine.Debug.LogWarning("[点餐台] 找不到 OrderBoard 组件：确认 GamePanel 已 SetActive(true)、StartPanel 已关闭");
            return;
        }
        if (OrderBoard.I == null)
            UnityEngine.Debug.LogWarning("[点餐台] OrderBoard.I 为空，已用场景查找兜底；若它挂在未激活物体上，请先在开始按钮里打开 GamePanel");
        if (!b.gameObject.activeInHierarchy)
            UnityEngine.Debug.LogWarning("[点餐台] OrderBoard 所在物体当前未激活 → TrySubmit 里的协程/UI 可能不执行，检查 StartMenu.OnConfirmYes");
    }

    // 统一的「已赚金额」读取口已移除：关卡账本只认 LevelRunner（Guest.Pay 交付记账），
    // 点餐台只负责出菜，不碰任何金额。

    void Start()
    {
        // ★ 下单/清空按钮已有场景持久绑定（Bth_Place/Bth_Clear 的 OnClick），
        //   这里不再 AddListener，避免一次点击触发两次（第二次购物车已清空会误报空单）。

        foreach (var it in items)
        {
            var dish = it.dish;
            var row = it;
            var btn = it.button;                      // ★ 显式局部引用：杜绝闭包/引用错位
            if (!dish) continue;
            if (it.label)
            {
                it.label.text = dish.dishName + "\n$" + dish.price;
                // ★ 文字只占按钮右侧 ~72%，左侧留给图标，汉字不再被图案盖住
                var lrt = it.label.rectTransform;
                lrt.anchorMin = new Vector2(0.28f, 0f);
                lrt.anchorMax = new Vector2(1f, 1f);
                lrt.offsetMin = new Vector2(0f, 0f);
                lrt.offsetMax = new Vector2(-4f, 0f);
                // ★ 菜名字号放大（原 18 → 30），并强制不拦截点击
                it.label.fontSize = 30f;
                it.label.alignment = TextAlignmentOptions.Center;
                it.label.enableWordWrapping = false;
                it.label.raycastTarget = false;
            }
            if (it.check) it.check.SetActive(false);
            if (btn)
            {
                // ★ 关键修复：把按钮子树里所有 Graphic（文字/角标/图标）的射线全部关掉，
                //   点击只会命中按钮自身的 Image → 事件稳定落到本按钮，不会串到别的菜。
                foreach (var g in btn.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                    if (g.gameObject != btn.gameObject) g.raycastTarget = false;

                // ★ 先清空再绑定：杜绝热重载/重复 Start 造成的 listener 累积（会导致一次点击触发多次）
                btn.onClick.RemoveAllListeners();
                var btnName = btn.gameObject.name;     // 捕获按钮名，用于点击诊断
                btn.onClick.AddListener(() =>
                {
                    // ★ 点击诊断：明确记录「实际被点的按钮」和「它绑定的菜」，一次运行即可定位错位
                    UnityEngine.Debug.Log("[点击诊断] 按钮=" + btnName + " 绑定菜=" + (dish ? dish.dishName : "NULL"));
                    Toggle(dish, row);
                });
                AttachButtonIcon(btn, dish);          // ★ 菜品图案（有图标贴图标，没图标贴彩色占位）
            }
        }

        // ★ 关键修复：GamePanel 下所有 TMP 文字都是纯展示（菜名在按钮内部、下单结果是输出），
        //   只要 raycast=1 且几何覆盖到菜按钮，就会拦截点击（曾导致「汉堡点不了」——
        //   元凶是 GamePanel 直属的一个空内容 Text (TMP) 浮在汉堡按钮上方）。
        //   统一关闭射线，点击直达按钮；TMP 作为按钮子物体时点击仍会冒泡到父 Button，不影响交互。
        var gamePanel = GameObject.Find("GamePanel");
        if (gamePanel != null)
            foreach (var t in gamePanel.GetComponentsInChildren<TMP_Text>(true))
                if (t != null) t.raycastTarget = false;

        EnlargeDishButtons();          // ★ 选菜按钮放大 + 均匀重排（根治点偏/串菜）
        DisableDecorRaycast();         // ★ 关闭纯装饰图射线，杜绝背景盖住菜按钮导致点错
        EnlargePlaceButton();          // ★ 下单按钮放大 + 文字居中
        RepositionToMiddleRight();     // ★ 现金/菜名/金额 三块显示移到中间偏右的空白处
        Render();
        ResolveOrderBoard();           // 别的脚本 Awake 可能晚于我们，再确认一次
        UnityEngine.Debug.Log("[点餐台] Start 完成 activeMenuCount=" + activeMenuCount
                            + " OrderBoard.I=" + (OrderBoard.I != null));

        // ★ 延迟一帧做射线诊断：等布局稳定后，检查每个菜按钮中心点最上层命中的是谁
        Invoke(nameof(DiagnoseButtonRaycast), 0.2f);
    }

    // ★ 放大并均匀重排菜品按钮：原 100x60 / 字 18 太小、间距不均，容易点偏串菜。
    //   统一改成 168x108，按 items 顺序在 y=-210 一行等距排开，任一按钮中心都能稳稳命中自己。
    //   只动 RectTransform，不改场景 YAML；关卡只激活前 N 个按钮（ApplyLevel 里），这里排全部。
    void EnlargeDishButtons()
    {
        const float btnW = 168f, btnH = 108f;   // 放大后的按钮尺寸
        const float gap  = 26f;                  // 相邻按钮间距
        const float rowY = -208f;                // 按钮行高度（比原来 -186 略低，给上方文字让位）
        int n = items != null ? items.Count : 0;
        if (n <= 0) return;

        float step = btnW + gap;
        float totalW = n * btnW + (n - 1) * gap;
        float startX = -totalW * 0.5f + btnW * 0.5f;   // 整行水平居中

        for (int i = 0; i < n; i++)
        {
            var btn = items[i].button;
            if (!btn) continue;
            var rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(btnW, btnH);
            rt.anchoredPosition = new Vector2(startX + i * step, rowY);

            // 按钮自身 Image 保持可点；子树 Graphic（文字/图标/勾选）一律不拦点击
            var img = btn.GetComponent<Image>();
            if (img) img.raycastTarget = true;
            foreach (var g in btn.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                if (g.gameObject != btn.gameObject) g.raycastTarget = false;
        }

        // 图标同步放大到 52x52，仍放左侧，不压中间菜名
        foreach (var it in items)
        {
            if (!it.button) continue;
            var slot = it.button.transform.Find("DishIcon_Runtime");
            if (slot == null) continue;
            var irt = slot as RectTransform;
            if (irt == null) continue;
            irt.sizeDelta = new Vector2(52f, 52f);
            irt.anchoredPosition = new Vector2(6f, 0f);
        }
        UnityEngine.Debug.Log("[点餐台] 菜品按钮已放大重排 n=" + n + " 尺寸=" + btnW + "x" + btnH + " 步距=" + step);
    }

    // ★ 根治「点汉堡却下三明治」：场景里 Bg/Bg2/Bg_Fade1/Bg_Stand/MenuBackdrop 等
    //   纯装饰 Image 的 raycast=1，会盖在菜按钮上方拦截/转移点击。它们没有任何交互，
    //   统一关掉射线，点击只会命中真正可交互的按钮（Button/Slider 等）。
    void DisableDecorRaycast()
    {
        var panel = GameObject.Find("GamePanel");
        if (panel == null) return;
        int off = 0;
        foreach (var img in panel.GetComponentsInChildren<Image>(true))
        {
            if (img == null) continue;
            // 自身或祖先是 Selectable（Button/Slider/Toggle…）→ 交互控件，保留射线
            if (img.GetComponentInParent<UnityEngine.UI.Selectable>() != null) continue;
            if (!img.raycastTarget) continue;
            img.raycastTarget = false;
            off++;
        }
        UnityEngine.Debug.Log("[点餐台] 已关闭 " + off + " 个装饰 Image 的射线（防串菜）");
    }

    // ★ 诊断：对每个菜按钮中心做真实 UI 射线检测，打印最上层命中对象。
    //   若某按钮命中对象不是它自己（或其子物体），说明被别的 UI 盖住了 → 就是点不了的根因。
    void DiagnoseButtonRaycast()
    {
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es == null) { UnityEngine.Debug.Log("[射线诊断] EventSystem 不存在"); return; }
        foreach (var it in items)
        {
            if (!it.button) continue;
            var rt = it.button.GetComponent<RectTransform>();
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(null, rt.position);
            var ped = new UnityEngine.EventSystems.PointerEventData(es) { position = screenPos };
            var results = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            es.RaycastAll(ped, results);
            string top = results.Count > 0 ? results[0].gameObject.name : "<无命中>";
            string btnName = it.button.gameObject.name;
            bool hitSelf = results.Count > 0 &&
                (results[0].gameObject == it.button.gameObject || results[0].gameObject.transform.IsChildOf(it.button.transform));
            UnityEngine.Debug.Log("[射线诊断] " + btnName + " 中心屏幕坐标=" + screenPos
                + " 命中数=" + results.Count + " 顶层=" + top + (hitSelf ? "  [OK命中自己]" : "  [!!被遮挡!!]"));
        }
    }

    // ★ 放大「下单」按钮：把按钮 Rect 调大，并把独立的「下单」文字挂进按钮居中。
    //   场景里那个文字是 GamePanel 下的全屏 TMP（此前 raycast 已关），运行时重新挂载即可，
    //   不用改场景层级，避免脆弱的 YAML 手术。
    void EnlargePlaceButton()
    {
        if (!placeButton) return;
        var brt = placeButton.GetComponent<RectTransform>();
        brt.sizeDelta = new Vector2(150f, 50f);          // 原 100x35 → 150x50
        brt.anchoredPosition = new Vector2(200f, -99f);  // 略左移，给右侧「清空」留间距

        // 找 GamePanel 下那块独立的「下单」文字（内容正好是"下单"），挂到按钮下居中
        TMP_Text label = null;
        foreach (var t in GetComponentsInChildren<TMP_Text>(true))
            if (t.text == "下单" && t.transform.parent == brt.parent) { label = t; break; }
        if (label == null)
            foreach (var t in FindObjectsOfType<TMP_Text>(true))
                if (t.text == "下单") { label = t; break; }

        if (label)
        {
            var lrt = label.rectTransform;
            lrt.SetParent(brt, false);
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            lrt.anchoredPosition = Vector2.zero;
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 26f;
            label.raycastTarget = false;                 // 文字不拦点击
            label.text = "下单";
        }
        // 按钮自身 Image 保持 raycast=1，确保可点
        var bimg = placeButton.GetComponent<Image>();
        if (bimg) bimg.raycastTarget = true;
    }

    // ★ 把「现金 / 下单金额 / 下单菜名」三块文字统一挪到画面中间偏右的空白处。
    //   画面元素分布（canvas 1920x1080，中心锚点，x∈[-960,960] y∈[-540,540]）：
    //     - 左上 x≈-540：窗户/招牌区域
    //     - 右上 x 619~895 / y 378~540：订单板（浅绿框），不能压
    //     - 中部 x≈-300~300 / y≈-100~200：菜品按钮、下单按钮、柜台、客人立绘
    //     - 中间偏右 x≈120~420 / y≈300~470：淡黄色空白区（订单板左下方、窗户右上方）
    //   故把三块文字放进这块空白区，横向只比正中略偏右，纵向抬到订单板下方一线。
    //   菜名 TMP 会按字号撑开（四菜名实测渲染宽≈680px），中心 x=250 时右缘≈590，
    //   仍在订单板左缘 619 之前、左缘≈-90 也不压中部物体，整行不越界。
    void RepositionToMiddleRight()
    {
        // ★ 三行左端对齐到同一条竖线（用户要求"左对齐"）。
        //   左缘 x=60 落在中间偏右空白区的左侧起点：现金/金额行短，完全不碰订单板；
        //   菜名行可能较长，单独限制最大宽 480 并开启自动换行，右缘 540 < 订单板左缘 619，
        //   即使四道菜名也不会压到订单板。
        const float leftEdge = 60f;
        PlaceLeft(orderText,  leftEdge, 320f, 480f);
        PlaceLeft(totalText,  leftEdge, 265f);

        // CashText 归 Hud 管，通过 Hud.cashText 或按名字找到后再移动
        TMP_Text cash = null;
        var hud = FindObjectOfType<Hud>(true);
        if (hud) cash = hud.cashText;
        if (!cash)
            foreach (var t in FindObjectsOfType<TMP_Text>(true))
                if (t && t.name.Contains("Cash")) { cash = t; break; }
        PlaceLeft(cash, leftEdge, 385f);

        UnityEngine.Debug.Log("[点餐台] 三块文字已移到中间偏右并左对齐 leftEdge=" + leftEdge + " (cash/order/total)");
    }

    // ★ 把文字框左边缘放到 (x, y) 并设文字左对齐；maxWidth>0 时限制宽度并自动换行。
    //   锚点仍用中心 (0.5,0.5)，但 pivot 设为左中 (0,0.5)，故 anchoredPosition.x 就是左缘屏幕坐标。
    void PlaceLeft(TMP_Text t, float x, float y, float maxWidth = 0f)
    {
        if (!t) return;
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);                 // 左中锚点：x 即左缘
        rt.anchoredPosition = new Vector2(x, y);
        if (maxWidth > 0f)
        {
            rt.sizeDelta = new Vector2(maxWidth, rt.sizeDelta.y);
            t.enableWordWrapping = true;                 // 长菜名折行，不越界压订单板
        }
        t.alignment = TextAlignmentOptions.Left;         // 文字在框内靠左
        t.raycastTarget = false;                          // 纯展示，绝不拦点击
    }

    void Toggle(Dish dish, ItemRow row)
    {
        if (!dish) return;
        int n;
        cart.TryGetValue(dish, out n);
        cart[dish] = n > 0 ? 0 : 1;          // 点一下选中，再点取消
        if (row.check) row.check.SetActive(cart[dish] > 0);
        UnityEngine.Debug.Log("[点餐台] " + dish.dishName + (cart[dish] > 0 ? " 已选中" : " 已取消"));
        Render();
    }

    // ★ 菜品按钮贴图案：放在按钮左侧，不遮挡中间的汉字。
    //   有 icon 贴 icon；没 icon 贴按菜名固定取色的彩色占位块。
    void AttachButtonIcon(Button btn, Dish dish)
    {
        if (btn == null || dish == null) return;

        // 复用已生成的图标，避免重复 Attach 时叠加多个（层级/点击错位的隐患）
        var slot = btn.transform.Find("DishIcon_Runtime");
        Image img;
        if (slot != null)
        {
            img = slot.GetComponent<Image>();
            if (img == null) img = slot.gameObject.AddComponent<Image>();
        }
        else
        {
            var go = new GameObject("DishIcon_Runtime", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(btn.transform, false);
            // ★ 左侧竖排小图标：不压住中央两行汉字（菜名 + 价格）
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(4f, 0f);
            rt.sizeDelta = new Vector2(30f, 30f);
            img = go.GetComponent<Image>();
        }
        img.raycastTarget = false;                  // ★ 图标绝不拦截点击

        if (dish.icon)
        {
            img.sprite = dish.icon;
            img.preserveAspect = true;
            img.color = Color.white;
        }
        else
        {
            img.sprite = PlaceholderSquare();      // 菜名稳定取色 → 同一道菜颜色永远一样
            img.color = PlaceholderColor(dish.dishName);
            img.preserveAspect = true;
        }
    }

    static Sprite _square;
    static Sprite PlaceholderSquare()
    {
        if (_square == null)
        {
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            var px = new Color32[64];
            for (int i = 0; i < 64; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px); tex.Apply();
            _square = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 8f);
        }
        return _square;
    }

    static Color PlaceholderColor(string name)
    {
        int h = 0;
        foreach (var c in name) h = (h * 31 + c) & 0x7FFFFFFF;
        return Color.HSVToRGB((h % 360) / 360f, 0.42f, 0.92f);
    }

    // 只在「真正在选新单」时刷新显示；cart 空了就保持上一单快照不动
    void Render()
    {
        var parts = new List<string>();
        int total = 0;
        foreach (var kv in cart)
        {
            if (kv.Value <= 0 || !kv.Key) continue;
            parts.Add(kv.Key.dishName);
            total += kv.Key.price * kv.Value;
        }

        if (parts.Count > 0)
        {
            lastOrderNames = string.Join(" + ", parts);
            lastTotalText = "$" + total;
            if (orderText) orderText.text = lastOrderNames;
            if (totalText) { totalText.text = lastTotalText; totalText.color = new Color(1f, 0.55f, 0f, 1f); }
            if (placeButton) placeButton.interactable = true;
        }
        else
        {
            // 空购物车：不写"$0"、不写"还没点菜"，两位显示都留在上一单
            if (placeButton) placeButton.interactable = false;
        }
    }

    public void ClearCart()
    {
        cart.Clear();
        foreach (var it in items)
            if (it.check) it.check.SetActive(false);

        // 只清购物车勾选，orderText / totalText 一律不动 → 停在上一单金额
        if (placeButton) placeButton.interactable = false;
        FlashKeep("已清空");            // 1 秒后自动还原成快照
    }

    public void PlaceOrder()
    {
        if (cart == null || cart.Count == 0)
        {
            UnityEngine.Debug.Log("[下单] 点了下单但购物车是空的 → 请先点菜");   // 空菜单：什么都不做
            return;
        }

        var names = new List<string>();
        int total = 0;
        foreach (var kv in cart)
        {
            if (kv.Key == null || kv.Value <= 0) continue;
            for (int i = 0; i < kv.Value; i++) names.Add(kv.Key.dishName);
            total += kv.Key.price * kv.Value;
        }

        // ★ Toggle 取消后 cart 里会残留 value=0 的键，全是 0 也当空单，别去打扰客人
        if (names.Count == 0) return;

        var board = Board;
        UnityEngine.Debug.Log("[下单] 组合=" + string.Join("+", names)
                            + " 总额=$" + total
                            + " OrderBoard.I=" + (OrderBoard.I != null)
                            + " 兜底=" + (board != null)
                            + " activeMenuCount=" + activeMenuCount);

        bool ok = board != null && board.TrySubmit(names);
        UnityEngine.Debug.Log("[下单] TrySubmit=" + ok);

        if (ok)
        {
            cart.Clear();
            foreach (var it in items)
                if (it.check) it.check.SetActive(false);

            lastOrderNames = string.Join(" + ", names);
            lastTotalText = "$" + total;

            // ★ 计钱已改为交付制：客人吃到后由 Guest.Pay 记入 LevelRunner，下单不再入账

            FlashKeep("下单成功！");
        }
        else
        {
            if (board == null)
                UnityEngine.Debug.LogWarning("[下单] 失败根因：OrderBoard 不存在 → 多半是 GamePanel 没打开 / StartPanel 还盖着");
            FlashKeep("没有客人点这个组合");
        }
    }

    // ============ 提示：写 orderText，1 秒后还原成上一单快照 ============
    void FlashKeep(string msg)
    {
        if (orderText) orderText.text = msg;
        if (totalText) totalText.color = new Color(1f, 0.85f, 0.3f, 1f);
        CancelInvoke(nameof(RestoreSnapshot));
        Invoke(nameof(RestoreSnapshot), 1.0f);
    }

    void RestoreSnapshot()
    {
        if (orderText) orderText.text = lastOrderNames;
        if (totalText) { totalText.text = lastTotalText; totalText.color = new Color(1f, 0.55f, 0f, 1f); }
    }

    // ========== ★ 关卡钩子：LevelRunner.StartLevel 调用 ==========

    /// 激活前 N 道菜 + 清掉上一关留在屏幕上的单子
    public void ApplyLevel(LevelConfig.Lv cfg)
    {
        activeMenuCount = cfg.menuCount;       // ★ 给 RestaurantScene 读

        if (items != null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var row = items[i];
                bool on = i < cfg.menuCount;   // ★ items 顺序 = 解锁顺序
                if (row.button) row.button.gameObject.SetActive(on);
                if (row.label) row.label.gameObject.SetActive(on);
                if (row.check && !on) row.check.SetActive(false);
            }
        }

        // 不调 ClearCart()，避免换关时飘「已清空」
        lastOrderNames = "";
        lastTotalText = "$0";
        cart.Clear();
        foreach (var it in items)
            if (it.check) it.check.SetActive(false);
        CancelInvoke(nameof(RestoreSnapshot));

        if (orderText) orderText.text = "";
        if (totalText) { totalText.text = "$0"; totalText.color = new Color(1f, 0.55f, 0f, 1f); }
        if (placeButton) placeButton.interactable = false;

        ResolveOrderBoard();
        UnityEngine.Debug.Log("[点餐台] 第" + cfg.day + "天：激活 " + cfg.menuCount
                            + " 道菜，指标 $" + cfg.goal
                            + " | 静态实例=" + (I == this)
                            + " | OrderBoard.I=" + (OrderBoard.I != null));
    }
}