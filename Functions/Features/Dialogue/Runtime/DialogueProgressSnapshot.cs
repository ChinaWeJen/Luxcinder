#nullable enable
using System;
using System.Collections.Generic;
using Terraria.ModLoader.IO;

namespace Luxcinder.Functions.Features.Dialogue.Runtime;

internal sealed class DialogueProgressSnapshot
{
    public string PlayerKey = string.Empty;
    public string ScriptKey = string.Empty; // normalized, ends with .luxscript2
    public int NpcType;
    public int ParagraphIndex;
    public string ParagraphName = string.Empty;
    public List<string> ReturnStack = new();
    public List<string> ExhaustedOptions = new();

    public TagCompound ToTag() => new()
    {
        ["player"] = PlayerKey ?? string.Empty,
        ["script"] = ScriptKey ?? string.Empty,
        ["npcType"] = NpcType,
        ["pIndex"] = ParagraphIndex,
        ["pName"] = ParagraphName ?? string.Empty,
        ["ret"] = ReturnStack ?? new List<string>(),
        ["exh"] = ExhaustedOptions ?? new List<string>(),
    };

    public static DialogueProgressSnapshot? FromTag(TagCompound tag)
    {
        if (tag == null)
            return null;

        try
        {
            string playerKey = tag.ContainsKey("player") ? tag.GetString("player") : string.Empty;
            string script = tag.ContainsKey("script") ? tag.GetString("script") : string.Empty;
            int npcType = tag.ContainsKey("npcType") ? tag.GetInt("npcType") : 0;
            int pIndex = tag.ContainsKey("pIndex") ? tag.GetInt("pIndex") : 0;
            string pName = tag.ContainsKey("pName") ? tag.GetString("pName") : string.Empty;
            var ret = tag.ContainsKey("ret") ? tag.GetList<string>("ret") : null;
            var exh = tag.ContainsKey("exh") ? tag.GetList<string>("exh") : null;

            if (npcType <= 0 || string.IsNullOrWhiteSpace(script))
                return null;

            return new DialogueProgressSnapshot
            {
                PlayerKey = NormalizePlayerKey(playerKey),
                ScriptKey = script,
                NpcType = npcType,
                ParagraphIndex = pIndex,
                ParagraphName = pName ?? string.Empty,
                ReturnStack = ret != null ? new List<string>(ret) : new List<string>(),
                ExhaustedOptions = exh != null ? new List<string>(exh) : new List<string>(),
            };
        }
        catch
        {
            return null;
        }
    }

    public static string NormalizeScriptKey(string scriptPathOrSourcePath)
    {
        if (string.IsNullOrWhiteSpace(scriptPathOrSourcePath))
            return string.Empty;

        string s = scriptPathOrSourcePath.Trim();
        return s.EndsWith(".luxscript2", StringComparison.OrdinalIgnoreCase) ? s : (s + ".luxscript2");
    }

    public static string NormalizePlayerKey(string playerName)
        => string.IsNullOrWhiteSpace(playerName) ? string.Empty : playerName.Trim().ToUpperInvariant();
}
