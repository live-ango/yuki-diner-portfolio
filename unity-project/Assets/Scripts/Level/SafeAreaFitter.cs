using UnityEngine;

/// <summary>
/// 【可选】横屏刘海/挖孔屏安全区适配。挂在 HudPanel/TopBar 上即可。
/// 不需要就别挂，不影响主流程。
/// </summary>
[ExecuteInEditMode]
public class SafeAreaFitter : MonoBehaviour
{
    RectTransform rt;
    Rect last;

    void Awake() { rt = GetComponent<RectTransform>(); }

    void Update()
    {
        var sa = Screen.safeArea;
        if (sa == last) return;
        last = sa;

        var parent = transform.parent as RectTransform;
        if (!parent) return;

        Vector2 min = sa.position;
        Vector2 max = sa.position + sa.size;
        min.x /= parent.rect.width;  min.y /= parent.rect.height;
        max.x /= parent.rect.width;  max.y /= parent.rect.height;

        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
