// Assets/Scripts/FX/SakuraLayer.cs
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>立绘前景樱花层：挂在 Canvas 下的 UI 空物体上，运行时自动生成花瓣</summary>
public class SakuraLayer : MonoBehaviour
{
    [Header("花瓣外观")]
    public Sprite petalSprite;                                   // 留空 = 白方块自旋，像菱形花瓣
    public Color petalTint = new Color(1f, .78f, .85f, .8f);
    public int count = 16;
    public Vector2 sizeRange = new Vector2(14, 34);

    [Header("运动")]
    public Vector2 fallSpeed = new Vector2(35, 80);
    public float swayRange = 26f;
    public Vector2 swaySpeed = new Vector2(.5f, 1.3f);
    public bool spin = true;
    public Vector2 spinSpeed = new Vector2(-40, 40);

    [Header("区域")]
    public bool fitToSelf = true;

    RectTransform rt, areaRt;
    readonly List<Petal> petals = new List<Petal>();
    float spanY;

    class Petal
    {
        public RectTransform rt;
        public Image img;
        public float speed, swaySpd, phase, spinSpd, baseA, originX;
    }

    void Awake()
    {
        rt = GetComponent<RectTransform>();
        if (!rt)
        {
            Debug.LogError("[SakuraLayer] ❌ 必须挂在 UI 物体上（要 RectTransform）。"
                         + "删掉重建：选 StartPanel → 右键 UI → Panel → 删掉它的 Image");
            enabled = false; return;
        }
        var canvas = GetComponentInParent<Canvas>();
        areaRt = canvas ? canvas.GetComponent<RectTransform>() : rt;

        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Petal_" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(transform, false);

            var prt = go.GetComponent<RectTransform>();
            float sz = Random.Range(sizeRange.x, sizeRange.y);
            prt.sizeDelta = new Vector2(sz, sz);

            var img = go.GetComponent<Image>();
            img.sprite = petalSprite;
            img.color = petalTint;
            img.preserveAspect = true;
            img.raycastTarget = false;          // ⭐⭐ 关掉，否则挡住按钮点不动

            petals.Add(new Petal
            {
                rt = prt,
                img = img,
                speed = Random.Range(fallSpeed.x, fallSpeed.y),
                swaySpd = Random.Range(swaySpeed.x, swaySpeed.y),
                spinSpd = Random.Range(spinSpeed.x, spinSpeed.y),
                phase = Random.Range(0f, 6.283f),
                baseA = petalTint.a,
            });
        }
    }

    void Start()
    {
        Recalc();
        foreach (var p in petals)
        {
            p.originX = RandomX();
            p.rt.anchoredPosition = new Vector2(p.originX, Random.Range(-spanY, spanY));
        }
    }

    void Recalc()
    {
        var area = fitToSelf && rt ? rt.rect : areaRt.rect;
        spanY = area.height * .5f + 60f;
    }

    float RandomX()
    {
        var area = fitToSelf && rt ? rt.rect : areaRt.rect;
        return Random.Range(area.xMin + 20f, Mathf.Max(area.xMax - 20f, area.xMin + 40f));
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;      // ← 把 deltaTime 换成 unscaledDeltaTime ⭐⭐
        if (dt <= 0f) dt = 0.016f;
        foreach (var p in petals)
        {
            p.phase += dt * p.swaySpd;

            var pos = p.rt.anchoredPosition;
            pos.y -= p.speed * dt;                                  // 下落
            pos.x = p.originX + Mathf.Sin(p.phase) * swayRange;    // 左右摇摆

            if (pos.y < -spanY) { pos.y = spanY; p.originX = RandomX(); }   // 出底回顶

            p.rt.anchoredPosition = pos;
            if (spin) p.rt.Rotate(0, 0, p.spinSpd * dt);            // 自转翻面

            var c = p.img.color;
            c.a = p.baseA * (.65f + .35f * Mathf.Sin(p.phase * 1.7f));      // 明暗呼吸
            p.img.color = c;
        }
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        foreach (var img in GetComponentsInChildren<Image>(true))
            if (img.gameObject.name.StartsWith("Petal_")) img.raycastTarget = false;
    }
#endif
}