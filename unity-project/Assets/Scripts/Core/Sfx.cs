using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 音效总入口：Sfx.Play("coin")。
/// 音频放 Assets/Resources/Sfx/ 下，文件名与参数一致（coin / order / click / error / fail）。
/// 场景建空物体 _Sfx 挂本脚本即可；缺文件只打黄字，不报错、不阻断特效。
/// </summary>
public class Sfx : MonoBehaviour
{
    public static Sfx I;

    [Range(0f, 1f)] public float volume = 0.8f;
    public int poolSize = 8;                 // 并发通道，连收多单不截断

    const string VolKey = "sfx_volume";      // ★ 音量持久化（设置面板写）

    readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
    readonly List<AudioSource> pool = new List<AudioSource>();
    int cursor;

    void Awake()
    {
        if (I && I != this) { Destroy(gameObject); return; }
        I = this;
        DontDestroyOnLoad(gameObject);
        volume = PlayerPrefs.GetFloat(VolKey, volume);   // ★ 记住上次的音量
        for (int i = 0; i < poolSize; i++)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;            // 2D，不走 3D 距离衰减
            pool.Add(s);
        }
    }

    /// <summary>当前音量（0~1），供设置面板初始化滑条</summary>
    public static float GetVolume() => I != null ? I.volume : 0.8f;

    /// <summary>设置音量并持久化（StartMenu 设置面板调用）</summary>
    public static void SetVolume(float v)
    {
        v = Mathf.Clamp01(v);
        if (I) I.volume = v;
        PlayerPrefs.SetFloat(VolKey, v);
        PlayerPrefs.Save();
    }

    public static void Play(string name, float pitch = 1f)
    {
        if (I == null) return;
        var clip = I.Load(name);
        if (!clip) { Debug.LogWarning("[Sfx] 缺音频：Assets/Resources/Sfx/" + name); return; }
        var src = I.pool[I.cursor];
        I.cursor = (I.cursor + 1) % I.pool.Count;
        src.clip = clip;
        src.pitch = pitch;
        src.volume = I.volume;
        src.Play();
    }

    // 连收多单时音高递增，越忙越"叮铃"
    public static void PlayRise(string name, int combo)
    {
        Play(name, 1f + Mathf.Min(combo, 6) * 0.06f);
    }

    AudioClip Load(string name)
    {
        AudioClip c;
        if (cache.TryGetValue(name, out c) && c) return c;
        c = Resources.Load<AudioClip>("Sfx/" + name);
        cache[name] = c;
        return c;
    }
}
