using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DishBadge : MonoBehaviour
{
    public UnityEngine.UI.Image badge;
    public TextMeshProUGUI badgeText;

    int tapCount;

    void Start()
    {
        tapCount = 0;
        Refresh();
        var btn = GetComponent<Button>();
        if (btn) btn.onClick.AddListener(OnTap);
    }

    void OnTap()
    {
        tapCount++;
        Refresh();
    }

    void Refresh()
    {
        if (!badge) return;
        bool on = tapCount > 0;
        badge.gameObject.SetActive(on);
        if (on && badgeText) badgeText.text = tapCount.ToString();
    }

    public void ResetTap()
    {
        tapCount = 0;
        Refresh();
    }
}