using UnityEngine;

/// <summary>
/// 餐厅墙上的动态天气窗：每天开局随机 晴 / 雨 / 雪（同一天重开天气不变）。
/// 纯代码实现：窗框 quad + 天空底板变色 + 雨/雪 ParticleSystem + 晴天小太阳。
/// 由 DinerDecor 自动生成挂进场景；LevelRunner.StartLevel → RollWeather(天号)。
/// </summary>
public class WeatherWindow : MonoBehaviour
{
    public static WeatherWindow I { get; private set; }

    public enum Weather { Sunny, Rain, Snow }

    [Header("窗户")]
    public Vector2 size = new Vector2(3.2f, 2.3f);

    GameObject sky;                 // 天空底板（随天气变色）
    GameObject sun;                 // 晴天小太阳
    ParticleSystem rain, snow;
    Weather current = Weather.Sunny;

    static readonly Color[] SkyTint =
    {
        new Color(0.62f, 0.80f, 0.95f),   // 晴：淡蓝
        new Color(0.55f, 0.62f, 0.72f),   // 雨：灰蓝
        new Color(0.86f, 0.90f, 0.96f),   // 雪：银白
    };

    void Awake() { I = this; }
    void OnDestroy() { if (I == this) I = null; }

    /// <summary>由 DinerDecor 在生成时调用：窗框 / 天空 / 太阳 / 雨雪一次建好</summary>
    public void Build(Vector3 center)
    {
        transform.position = center;

        var frameColor = new Color(0.42f, 0.30f, 0.22f);
        DinerDecor.Quad("WindowFrame", center + Vector3.forward * 0.02f,
                        size + new Vector2(0.26f, 0.26f), frameColor, -58, transform);
        sky = DinerDecor.Quad("WindowSky", center + Vector3.forward * 0.03f,
                              size, SkyTint[0], -57, transform);
        DinerDecor.Quad("WindowBarH", center + Vector3.forward * 0.04f,
                        new Vector2(size.x + 0.26f, 0.09f), frameColor, -56, transform);
        DinerDecor.Quad("WindowBarV", center + Vector3.forward * 0.04f,
                        new Vector2(0.09f, size.y + 0.26f), frameColor, -56, transform);

        sun = DinerDecor.Quad("WindowSun",
                        center + new Vector3(size.x * 0.26f, size.y * 0.26f, 0.05f),
                        new Vector2(0.55f, 0.55f), new Color(1f, 0.9f, 0.5f), -55, transform);

        rain = MakeRain();
        snow = MakeSnow();
        RollWeather(1);
    }

    /// <summary>每天开局随机天气：用天号做种子 → 同一天重开不变，换天必换</summary>
    public void RollWeather(int day)
    {
        var old = Random.state;
        Random.InitState(day * 7919 + 13);
        current = (Weather)Random.Range(0, 3);
        Random.state = old;
        Apply();
        UnityEngine.Debug.Log("[天气窗] 第 " + day + " 天：" + current);
    }

    void Apply()
    {
        if (sky)
        {
            var mr = sky.GetComponent<MeshRenderer>();
            if (mr) mr.material.color = SkyTint[(int)current];
        }
        if (sun) sun.SetActive(current == Weather.Sunny);
        if (rain) { var em = rain.emission; em.enabled = current == Weather.Rain; }
        if (snow) { var em = snow.emission; em.enabled = current == Weather.Snow; }
    }

    ParticleSystem MakeRain()
    {
        var go = new GameObject("Rain");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, size.y * 0.5f + 0.1f, 0.06f);

        var ps = go.AddComponent<ParticleSystem>();
        var m = ps.main;
        m.loop = true;
        m.startLifetime = 0.55f;
        m.startSpeed = 0f;
        m.startSize = 0.055f;
        m.maxParticles = 96;
        m.startColor = new Color(0.68f, 0.80f, 0.96f, 0.9f);
        m.simulationSpace = ParticleSystemSimulationSpace.Local;

        var em = ps.emission;
        em.rateOverTime = 70f;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(size.x - 0.1f, 0.06f, 0.06f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        // ★ 三轴显式统一为 Constant -4.2 模式，避免模式混用触发 Unity 刷屏错误
        vel.x = new ParticleSystem.MinMaxCurve(0f);
        vel.y = new ParticleSystem.MinMaxCurve(-4.2f);      // 竖直下落的雨线
        vel.z = new ParticleSystem.MinMaxCurve(0f);

        go.GetComponent<ParticleSystemRenderer>().sortingOrder = -54;
        return ps;
    }

    ParticleSystem MakeSnow()
    {
        var go = new GameObject("Snow");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, size.y * 0.5f + 0.1f, 0.06f);

        var ps = go.AddComponent<ParticleSystem>();
        var m = ps.main;
        m.loop = true;
        m.startLifetime = 4.5f;
        m.startSpeed = 0.12f;
        m.startSize = 0.085f;
        m.maxParticles = 70;
        m.startColor = new Color(1f, 1f, 1f, 0.95f);
        m.simulationSpace = ParticleSystemSimulationSpace.Local;
        m.gravityModifier = 0.16f;                           // 慢慢飘

        var em = ps.emission;
        em.rateOverTime = 16f;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(size.x - 0.1f, 0.06f, 0.06f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        // ★ X/Y/Z 必须同为 TwoConstants 模式，否则 Unity 每帧刷
        //   "Particle Velocity curves must all be in the same mode" 错误。
        //   单值 curve 用 (a, a) 表达，摆动用 (-a, a)，三轴模式一致即不报错。
        vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);   // 左右轻摆着下落
        vel.y = new ParticleSystem.MinMaxCurve(-0.55f, -0.55f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        go.GetComponent<ParticleSystemRenderer>().sortingOrder = -54;
        return ps;
    }
}
