#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Functions.Features.MemoryExchange;

public sealed class MemoryExchangeWorldSystem : ModSystem
{
    private const string SaveKey = "redeemedRaniaMemories";
    private const int MaxSyncedEntries = 128;
    private static readonly HashSet<string> RedeemedIds = new(StringComparer.Ordinal);

    public static int Revision { get; private set; }

    public override void OnWorldLoad() => Clear();

    public override void OnWorldUnload() => Clear();

    public override void SaveWorldData(TagCompound tag)
    {
        if (RedeemedIds.Count > 0)
            tag[SaveKey] = RedeemedIds.OrderBy(static id => id, StringComparer.Ordinal).ToList();
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Clear();
        if (!tag.ContainsKey(SaveKey))
            return;

        foreach (string id in tag.GetList<string>(SaveKey))
        {
            if (IsValidId(id))
                RedeemedIds.Add(id);
        }

        Revision++;
    }

    public override void NetSend(BinaryWriter writer)
    {
        string[] ids = RedeemedIds.Where(IsValidId).Take(MaxSyncedEntries).ToArray();
        writer.Write((byte)ids.Length);
        foreach (string id in ids)
            writer.Write(id);
    }

    public override void NetReceive(BinaryReader reader)
    {
        int count = reader.ReadByte();
        RedeemedIds.Clear();
        for (int i = 0; i < count; i++)
        {
            string id = reader.ReadString();
            if (i < MaxSyncedEntries && IsValidId(id))
                RedeemedIds.Add(id);
        }

        Revision++;
    }

    public static bool IsRedeemed(string id)
        => !string.IsNullOrWhiteSpace(id) && RedeemedIds.Contains(id);

    internal static bool MarkRedeemed(string id)
    {
        if (!IsValidId(id) || !RedeemedIds.Add(id))
            return false;

        Revision++;
        return true;
    }

    private static bool IsValidId(string? id)
        => !string.IsNullOrWhiteSpace(id) && id.Length <= 128;

    private static void Clear()
    {
        RedeemedIds.Clear();
        Revision++;
    }
}
