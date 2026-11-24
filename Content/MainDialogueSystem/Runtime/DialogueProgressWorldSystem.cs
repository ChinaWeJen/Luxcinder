#nullable enable
using System;
using System.Collections.Generic;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.MainDialogueSystem.Runtime;

internal sealed class DialogueProgressWorldSystem : ModSystem
{
    private const string SaveKey = "npcchat2_dialogue_progress_world";

    private readonly Dictionary<string, DialogueProgressSnapshot> _snapshots = new(StringComparer.Ordinal);

    public override void ClearWorld() => _snapshots.Clear();

    public override void OnWorldLoad()
    {
        ClearWorld();
    }

    public override void OnWorldUnload()
    {
        ClearWorld();
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (_snapshots.Count == 0)
            return;

        var list = new List<TagCompound>(_snapshots.Count);
        foreach (var kv in _snapshots)
            list.Add(kv.Value.ToTag());

        tag[SaveKey] = list;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        _snapshots.Clear();

        if (!tag.ContainsKey(SaveKey))
            return;

        var list = tag.GetList<TagCompound>(SaveKey);
        if (list == null)
            return;

        foreach (var entryTag in list)
        {
            var snap = DialogueProgressSnapshot.FromTag(entryTag);
            if (snap == null)
                continue;

            string key = BuildKey(snap.PlayerKey, snap.NpcType, snap.ScriptKey);
            _snapshots[key] = snap;
        }
    }

    public bool TryGet(string playerKey, int npcType, string scriptKey, out DialogueProgressSnapshot? snapshot)
    {
        snapshot = null;
        if (npcType <= 0)
            return false;

        scriptKey = DialogueProgressSnapshot.NormalizeScriptKey(scriptKey);
        if (string.IsNullOrWhiteSpace(scriptKey))
            return false;

        playerKey = DialogueProgressSnapshot.NormalizePlayerKey(playerKey);
        if (!string.IsNullOrWhiteSpace(playerKey) &&
            _snapshots.TryGetValue(BuildKey(playerKey, npcType, scriptKey), out snapshot))
        {
            return true;
        }

        // Saves created before per-player progress used an empty player key.
        return _snapshots.TryGetValue(BuildKey(string.Empty, npcType, scriptKey), out snapshot);
    }

    public void Set(string playerKey, DialogueProgressSnapshot snapshot)
    {
        if (snapshot == null || snapshot.NpcType <= 0)
            return;

        snapshot.ScriptKey = DialogueProgressSnapshot.NormalizeScriptKey(snapshot.ScriptKey);
        if (string.IsNullOrWhiteSpace(snapshot.ScriptKey))
            return;

        snapshot.PlayerKey = DialogueProgressSnapshot.NormalizePlayerKey(playerKey);
        if (string.IsNullOrWhiteSpace(snapshot.PlayerKey))
            return;

        _snapshots[BuildKey(snapshot.PlayerKey, snapshot.NpcType, snapshot.ScriptKey)] = snapshot;
    }

    public void Clear(string playerKey, int npcType, string scriptKey)
    {
        if (npcType <= 0)
            return;

        scriptKey = DialogueProgressSnapshot.NormalizeScriptKey(scriptKey);
        if (string.IsNullOrWhiteSpace(scriptKey))
            return;

        playerKey = DialogueProgressSnapshot.NormalizePlayerKey(playerKey);
        if (!string.IsNullOrWhiteSpace(playerKey))
            _snapshots.Remove(BuildKey(playerKey, npcType, scriptKey));

        _snapshots.Remove(BuildKey(string.Empty, npcType, scriptKey));
    }

    public int CountForNpc(int npcType)
    {
        if (npcType <= 0)
            return 0;

        int count = 0;
        foreach (DialogueProgressSnapshot snapshot in _snapshots.Values)
        {
            if (snapshot.NpcType == npcType)
                count++;
        }

        return count;
    }

    public int ClearAllForNpc(int npcType)
    {
        if (npcType <= 0 || _snapshots.Count == 0)
            return 0;

        var keysToRemove = new List<string>();
        foreach (var pair in _snapshots)
        {
            if (pair.Value.NpcType == npcType)
                keysToRemove.Add(pair.Key);
        }

        foreach (string key in keysToRemove)
            _snapshots.Remove(key);

        return keysToRemove.Count;
    }

    private static string BuildKey(string playerKey, int npcType, string scriptKey)
        => DialogueProgressSnapshot.NormalizePlayerKey(playerKey) + "|" + npcType + "|" + (scriptKey ?? string.Empty);
}
