#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Functions.NPCChat.Scripting;

public sealed class DialogueStateSystem : ModSystem
{
    private const string TagFlags = "dialogueFlags";
    private const string TagVars = "dialogueVars";

    private readonly HashSet<string> _flags = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _vars = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> Flags => _flags;
    public IReadOnlyDictionary<string, string> Vars => _vars;

    public bool HasFlag(string key)
    {
        string? k = NormalizeKey(key);
        return k != null && _flags.Contains(k);
    }

    public void SetFlag(string key)
    {
        string? k = NormalizeKey(key);
        if (k == null)
            return;
        _flags.Add(k);
    }

    public void UnsetFlag(string key)
    {
        string? k = NormalizeKey(key);
        if (k == null)
            return;
        _flags.Remove(k);
    }

    public bool TryGetVar(string key, out string value)
    {
        value = string.Empty;
        string? k = NormalizeKey(key);
        return k != null && _vars.TryGetValue(k, out value!);
    }

    public void SetVar(string key, string value)
    {
        string? k = NormalizeKey(key);
        if (k == null)
            return;
        _vars[k] = value ?? string.Empty;
    }

    public void UnsetVar(string key)
    {
        string? k = NormalizeKey(key);
        if (k == null)
            return;
        _vars.Remove(k);
    }

    internal void ApplyNetFlag(string key, bool value)
    {
        if (value)
            SetFlag(key);
        else
            UnsetFlag(key);
    }

    internal void ApplyNetVar(string key, string? valueOrNull)
    {
        if (valueOrNull == null)
            UnsetVar(key);
        else
            SetVar(key, valueOrNull);
    }

    public override void ClearWorld()
    {
        _flags.Clear();
        _vars.Clear();
    }

    public override void SaveWorldData(TagCompound tag)
    {
        tag[TagFlags] = new List<string>(_flags);

        var varsTag = new TagCompound();
        foreach ((string k, string v) in _vars)
            varsTag[k] = v ?? string.Empty;
        tag[TagVars] = varsTag;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        _flags.Clear();
        _vars.Clear();

        if (tag.ContainsKey(TagFlags))
        {
            foreach (string f in tag.GetList<string>(TagFlags))
                SetFlag(f);
        }

        if (tag.ContainsKey(TagVars))
        {
            TagCompound varsTag = tag.Get<TagCompound>(TagVars);
            foreach ((string k, object v) in varsTag)
            {
                if (v is string s)
                    SetVar(k, s);
            }
        }
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write7BitEncodedInt(_flags.Count);
        foreach (string f in _flags)
            writer.Write(f);

        writer.Write7BitEncodedInt(_vars.Count);
        foreach ((string k, string v) in _vars)
        {
            writer.Write(k);
            writer.Write(v ?? string.Empty);
        }
    }

    public override void NetReceive(BinaryReader reader)
    {
        _flags.Clear();
        _vars.Clear();

        int flagCount = reader.Read7BitEncodedInt();
        for (int i = 0; i < flagCount; i++)
            SetFlag(reader.ReadString());

        int varCount = reader.Read7BitEncodedInt();
        for (int i = 0; i < varCount; i++)
        {
            string k = reader.ReadString();
            string v = reader.ReadString();
            SetVar(k, v);
        }
    }

    private static string? NormalizeKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return null;

        string k = key.Trim();
        return k.Length == 0 ? null : k;
    }
}
