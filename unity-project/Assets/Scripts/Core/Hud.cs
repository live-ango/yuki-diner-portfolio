using TMPro;
using UnityEngine;

// 挂在顶部 UI 的 Canvas（或一个空物体）上，拖现金文字进去。
// 钱包 = GameManager.cash；今日指标显示已收归 LevelRunner（每帧统一写）。
public class Hud : MonoBehaviour
{
    public TMP_Text cashText;

    void OnEnable() => GameManager.OnCashChanged += Refresh;
    void OnDisable() => GameManager.OnCashChanged -= Refresh;

    void Start()
    {
        if (GameManager.I) Refresh(GameManager.I.cash);
    }

    void Refresh(int n)
    {
        if (!cashText) return;
        cashText.text = "$" + n;
        cashText.color = new Color(1f, 0.71f, 0f, 1f);   // 金色 FFB400
    }
}
