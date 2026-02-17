using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.Players;

/// <summary>
/// 希娅对玩家的“称呼名字”（按世界独立、按角色独立）。
/// - 不做网络同步：对话 UI 是本地显示，每个玩家看见的称呼可以不同。
/// - 世界维度：用 World UniqueId 做 key，避免 worldID 重用导致串档。
/// </summary>
public sealed class SiayPlayerNaming : ModPlayer
{
    private const int MaxNameLength = 24;

    private readonly Dictionary<string, string> _worldKeyToName = new(StringComparer.Ordinal);

    public static string GetCurrentWorldKey()
    {
        // UniqueId 是 GUID（在世界文件内稳定），比 worldID 更不容易串。
        try
        {
            var data = Main.ActiveWorldFileData;
            if (data != null)
                return data.UniqueId.ToString();
        }
        catch { }

        return $"worldId:{Main.worldID}";
    }

    public bool HasNameForCurrentWorld()
    {
        string key = GetCurrentWorldKey();
        return _worldKeyToName.TryGetValue(key, out var name) && !string.IsNullOrWhiteSpace(name);
    }

    public string GetNameForCurrentWorldOrNull()
    {
        string key = GetCurrentWorldKey();
        return _worldKeyToName.TryGetValue(key, out var name) && !string.IsNullOrWhiteSpace(name)
            ? name
            : null;
    }

    public void SetNameForCurrentWorld(string name)
    {
        string key = GetCurrentWorldKey();
        string normalized = NormalizeName(name);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            _worldKeyToName.Remove(key);
            return;
        }

        _worldKeyToName[key] = normalized;
    }

    public static string NormalizeName(string input)
    {
        if (input == null)
            return string.Empty;

        string s = input.Trim();
        if (s.Length > MaxNameLength)
            s = s[..MaxNameLength];

        // 过滤换行等控制符（IME 合成阶段不会进来，最终文本可能包含不可见字符）
        s = s.Replace("\r", "").Replace("\n", "").Replace("\t", " ");
        return s.Trim();
    }

    public override void SaveData(TagCompound tag)
    {
        if (_worldKeyToName.Count == 0)
            return;

        tag["siayWorldNames"] = _worldKeyToName;
    }

    public override void LoadData(TagCompound tag)
    {
        _worldKeyToName.Clear();

        if (!tag.ContainsKey("siayWorldNames"))
            return;

        try
        {
            var dict = tag.Get<Dictionary<string, string>>("siayWorldNames");
            if (dict == null)
                return;

            foreach (var kv in dict)
            {
                if (string.IsNullOrWhiteSpace(kv.Key))
                    continue;
                string v = NormalizeName(kv.Value);
                if (!string.IsNullOrWhiteSpace(v))
                    _worldKeyToName[kv.Key] = v;
            }
        }
        catch
        {
            // 忽略坏档
            _worldKeyToName.Clear();
        }
    }
}

