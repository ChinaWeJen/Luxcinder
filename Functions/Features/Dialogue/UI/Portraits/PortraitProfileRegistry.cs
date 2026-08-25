#nullable enable
using System;
using System.Collections.Generic;
using Terraria;

namespace Luxcinder.Functions.Features.Dialogue.UI.Portraits;

/// <summary>
/// 对话肖像 Profile 注册表：内容侧注册，UI 侧按 NPC/脚本来源路径解析。
/// </summary>
public static class PortraitProfileRegistry
{
    private static readonly List<DialoguePortraitProfile> _profiles = new();

    public static void Register(DialoguePortraitProfile profile)
    {
        if (profile == null)
            throw new ArgumentNullException(nameof(profile));

        Unregister(profile.Id);
        _profiles.Add(profile);
        _profiles.Sort((a, b) => b.Priority.CompareTo(a.Priority));
    }

    public static void Unregister(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return;

        for (int i = _profiles.Count - 1; i >= 0; i--)
        {
            if (string.Equals(_profiles[i].Id, id, StringComparison.Ordinal))
                _profiles.RemoveAt(i);
        }
    }

    public static DialoguePortraitProfile? Resolve(NPC? npc, string? scriptSourcePath)
    {
        for (int i = 0; i < _profiles.Count; i++)
        {
            var p = _profiles[i];
            if (p != null && p.MatchesDialogue(npc, scriptSourcePath))
                return p;
        }
        return null;
    }

    public static void Clear() => _profiles.Clear();
}
