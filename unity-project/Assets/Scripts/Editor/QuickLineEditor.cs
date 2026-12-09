#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 台词速改窗口：菜单 Diner/台词速改。
/// 集中编辑「通关台词 / 失败台词 / 开场台词」，一键写回 LevelConfig.cs 与 LevelRunner.cs。
/// 改的是运行时真正生效的台词（结算面板里写死的那句是占位，会被 LoseLine() 覆盖，故不放进来）。
/// </summary>
public class QuickLineEditor : EditorWindow
{
    const string CfgPath = "Assets/Scripts/Level/LevelConfig.cs";
    const string RunnerPath = "Assets/Scripts/Level/LevelRunner.cs";
    const string StoryPath = "Assets/Scripts/Level/StoryConfig.cs";

    List<string> win = new List<string>();
    List<string> lose = new List<string>();
    string opening = "";
    List<string> intro = new List<string>();
    List<string> endP1 = new List<string>();
    List<string> endP2 = new List<string>();
    List<string> endChoices = new List<string>();
    Vector2 scroll;
    string msg = "";

    [MenuItem("Diner/台词速改")]
    static void Open()
    {
        var w = GetWindow<QuickLineEditor>("台词速改");
        w.minSize = new Vector2(520f, 600f);
    }

    // 项目根目录 + 相对 Assets 的路径
    static string Full(string rel)
    {
        var root = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
    }

    static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
    static string Unescape(string s) => s.Replace("\\\"", "\"").Replace("\\\\", "\\");

    void OnEnable() => Load();

    void Load()
    {
        try
        {
            win = ReadArray(CfgPath, "WinLines");
            lose = ReadArray(CfgPath, "LoseLines");
            Fit(win, 7);
            Fit(lose, 4);
            opening = ReadOpening();
            intro = ReadArray(StoryPath, "IntroLines");
            endP1 = ReadArray(StoryPath, "EndingPage1");
            endP2 = ReadArray(StoryPath, "EndingPage2");
            endChoices = ReadArray(StoryPath, "EndingChoices");
            Fit(intro, 6); Fit(endP1, 6); Fit(endP2, 2); Fit(endChoices, 2);
            msg = "已从脚本读取台词（含过场）";
        }
        catch (Exception e)
        {
            msg = "读取失败：" + e.Message;
            Debug.LogError(e);
        }
        Repaint();
    }

    static void Fit(List<string> list, int n)
    {
        while (list.Count < n) list.Add("");
        if (list.Count > n) list.RemoveRange(n, list.Count - n);
    }

    static List<string> ReadArray(string rel, string name)
    {
        var list = new List<string>();
        var src = File.ReadAllText(Full(rel), new UTF8Encoding(false));
        var m = Regex.Match(src,
            "public\\s+static\\s+readonly\\s+string\\[\\]\\s+" + name + "\\s*=\\s*\\{([\\s\\S]*?)\\};");
        if (!m.Success) return list;
        foreach (Match q in Regex.Matches(m.Groups[1].Value, "\"((?:[^\"\\\\]|\\\\.)*)\""))
            list.Add(Unescape(q.Groups[1].Value));
        if (list.Count > 0 && string.IsNullOrEmpty(list[0])) list.RemoveAt(0); // 索引0占位空串不显示
        return list;
    }

    static string ReadOpening()
    {
        var src = File.ReadAllText(Full(RunnerPath), new UTF8Encoding(false));
        var m = Regex.Match(src,
            "string\\.IsNullOrEmpty\\(tip\\)\\)\\s*tip\\s*=\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
        return m.Success ? Unescape(m.Groups[1].Value) : "";
    }

    void Apply()
    {
        if (EditorApplication.isPlaying)
        {
            msg = "请先退出 Play 模式再应用";
            Repaint();
            return;
        }
        try
        {
            WriteArray(CfgPath, "WinLines", win);
            WriteArray(CfgPath, "LoseLines", lose);
            WriteOpening(opening);
            WriteArray(StoryPath, "IntroLines", intro, false);
            WriteArray(StoryPath, "EndingPage1", endP1, false);
            WriteArray(StoryPath, "EndingPage2", endP2, false);
            WriteArray(StoryPath, "EndingChoices", endChoices, false);
            AssetDatabase.Refresh();
            msg = "已写回脚本，等待 Unity 重新编译…";
        }
        catch (Exception e)
        {
            msg = "写入失败：" + e.Message;
            Debug.LogError(e);
        }
        Repaint();
    }

    static void WriteArray(string rel, string name, List<string> lines, bool placeholder = true)
    {
        var path = Full(rel);
        var src = File.ReadAllText(path, new UTF8Encoding(false));
        var sb = new StringBuilder();
        sb.Append("    public static readonly string[] ").Append(name).Append(" = {\n");
        if (placeholder) sb.Append("        \"\",\n"); // 索引0占位（仅台词表；过场数组从0开始，不占位）
        for (int i = 0; i < lines.Count; i++)
        {
            sb.Append("        \"").Append(Escape(lines[i] ?? "")).Append("\"");
            if (i != lines.Count - 1) sb.Append(",");
            sb.Append("\n");
        }
        sb.Append("    };");
        var pat = "public\\s+static\\s+readonly\\s+string\\[\\]\\s+" + name + "\\s*=\\s*\\{[\\s\\S]*?\\};";
        var outp = Regex.Replace(src, pat, m => sb.ToString());
        File.WriteAllText(path, outp, new UTF8Encoding(false));
    }

    static void WriteOpening(string val)
    {
        var path = Full(RunnerPath);
        var src = File.ReadAllText(path, new UTF8Encoding(false));
        var pat = "(string\\.IsNullOrEmpty\\(tip\\)\\)\\s*tip\\s*=\\s*)\"((?:[^\"\\\\]|\\\\.)*)\"";
        var outp = Regex.Replace(src, pat, m => m.Groups[1].Value + "\"" + Escape(val) + "\"");
        File.WriteAllText(path, outp, new UTF8Encoding(false));
    }

    static string Row(string label, string val)
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(label, GUILayout.Width(52));
        var v = EditorGUILayout.TextArea(val, GUILayout.Height(34));
        EditorGUILayout.EndHorizontal();
        return v;
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("结城台词 · 快速修改", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "编辑后点「应用到项目」，直接写回 LevelConfig.cs / LevelRunner.cs。改完退出并重新进入游戏即可生效。",
            MessageType.Info);

        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("通关台词（第 N 天通关时显示）", EditorStyles.boldLabel);
        for (int i = 0; i < win.Count; i++)
            win[i] = Row("第 " + (i + 1) + " 天", win[i]);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("失败台词（未达标时随机抽一句）", EditorStyles.boldLabel);
        for (int i = 0; i < lose.Count; i++)
            lose[i] = Row("失败 " + (i + 1), lose[i]);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("开场台词（第 1 天开局飘字）", EditorStyles.boldLabel);
        opening = Row("开场", opening);

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("━━ 过场剧情 ━━", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("序章在第一关开始前播放（用封面立绘）；结局在第七关通关后黑屏逐句显示。各存档槽只播一次。", MessageType.None);

        EditorGUILayout.LabelField("序章 · 结城（第一关前）", EditorStyles.boldLabel);
        for (int i = 0; i < intro.Count; i++)
            intro[i] = Row("第 " + (i + 1) + " 句", intro[i]);

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("结局 · 第一页（黑屏逐句）", EditorStyles.boldLabel);
        for (int i = 0; i < endP1.Count; i++)
            endP1[i] = Row("第 " + (i + 1) + " 句", endP1[i]);

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("结局 · 第二页", EditorStyles.boldLabel);
        for (int i = 0; i < endP2.Count; i++)
            endP2[i] = Row("第 " + (i + 1) + " 句", endP2[i]);

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("结局 · 二选一按钮", EditorStyles.boldLabel);
        for (int i = 0; i < endChoices.Count; i++)
            endChoices[i] = Row("选项 " + (i + 1), endChoices[i]);

        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(6);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("应用到项目", GUILayout.Height(30))) Apply();
        if (GUILayout.Button("重新载入", GUILayout.Height(30))) Load();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("打开 LevelConfig.cs"))
            AssetDatabase.OpenAsset(AssetDatabase.LoadAssetAtPath<MonoScript>(CfgPath));
        if (GUILayout.Button("打开 LevelRunner.cs"))
            AssetDatabase.OpenAsset(AssetDatabase.LoadAssetAtPath<MonoScript>(RunnerPath));
        EditorGUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(msg))
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.HelpBox(msg, MessageType.None);
        }
    }
}
#endif
