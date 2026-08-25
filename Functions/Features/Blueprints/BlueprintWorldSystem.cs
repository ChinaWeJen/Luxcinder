#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Luxcinder.Functions.MissionSystem.UI;
using Luxcinder.Functions.Net;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Functions.BlueprintSystem;

public sealed class BlueprintWorldSystem : ModSystem
{
    private const string SaveKey = "unlockedBlueprints";
    private const int MaxSyncedBlueprints = 512;
    private static readonly HashSet<string> UnlockedIds = new(StringComparer.Ordinal);

    public static int Revision { get; private set; }
    public static bool HasAnyUnlocked => UnlockedIds.Count > 0;

    public override void OnWorldLoad() => Clear();

    public override void OnWorldUnload() => Clear();

    public override void SaveWorldData(TagCompound tag)
    {
        if (UnlockedIds.Count > 0)
            tag[SaveKey] = UnlockedIds.OrderBy(static id => id, StringComparer.Ordinal).ToList();
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Clear();
        if (!tag.ContainsKey(SaveKey))
            return;

        foreach (string id in tag.GetList<string>(SaveKey))
        {
            if (IsValidId(id))
                UnlockedIds.Add(id);
        }

        Revision++;
    }

    public override void NetSend(BinaryWriter writer)
    {
        string[] ids = UnlockedIds
            .Where(IsValidId)
            .OrderBy(static id => id, StringComparer.Ordinal)
            .Take(MaxSyncedBlueprints)
            .ToArray();

        writer.Write((ushort)ids.Length);
        foreach (string id in ids)
            writer.Write(id);
    }

    public override void NetReceive(BinaryReader reader)
    {
        int count = reader.ReadUInt16();
        UnlockedIds.Clear();

        for (int i = 0; i < count; i++)
        {
            string id = reader.ReadString();
            if (i < MaxSyncedBlueprints && IsValidId(id))
                UnlockedIds.Add(id);
        }

        Revision++;
    }

    internal static bool IsUnlocked(string id)
        => !string.IsNullOrWhiteSpace(id) && UnlockedIds.Contains(id);

    internal static bool Unlock(string id, bool announce)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return false;
        if (!BlueprintRegistry.TryGet(id, out BlueprintDefinition definition))
            return false;
        if (!UnlockedIds.Add(id))
            return false;

        Revision++;

        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendData(MessageID.WorldData);
            if (announce)
                LuxNet.BroadcastBlueprintUnlocked(ModContent.GetInstance<Luxcinder>(), id);
        }
        else if (announce)
        {
            ShowUnlockAnnouncement(definition);
        }

        return true;
    }

    internal static void DebugClearUnlocked()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Clear();
    }

    internal static void ShowUnlockAnnouncement(string id)
    {
        if (BlueprintRegistry.TryGet(id, out BlueprintDefinition definition))
            ShowUnlockAnnouncement(definition);
    }

    private static void ShowUnlockAnnouncement(BlueprintDefinition definition)
    {
        if (Main.dedServ)
            return;

        MissionPromptToastSystem.ShowBlueprint(definition.GetDisplayName());
    }

    private static bool IsValidId(string? id)
        => !string.IsNullOrWhiteSpace(id) && id.Length <= LuxNet.MaxBlueprintIdLength;

    private static void Clear()
    {
        UnlockedIds.Clear();
        Revision++;
    }
}

public static class BlueprintAPI
{
    public static bool IsUnlocked(string id) => BlueprintWorldSystem.IsUnlocked(id);

    public static bool Unlock(string id, bool announce = true)
        => BlueprintWorldSystem.Unlock(id, announce);
}
