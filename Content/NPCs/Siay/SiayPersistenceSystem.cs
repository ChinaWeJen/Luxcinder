#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.NPCs.Siay;

/// <summary>
/// 希娅 NPC 的“世界持久化”：
/// - 一旦本世界出现过希娅，就在世界存档里记录她的存在与位置
/// - 重新进入世界时，如果希娅不存在则自动在记录的位置复活/生成
/// </summary>
public sealed class SiayPersistenceSystem : ModSystem
{
    private const string SaveKey = "siay_persist";
    private const string KeyExists = "exists";
    private const string KeyTileX = "tileX";
    private const string KeyTileY = "tileY";

    public static bool ExistsInWorld;
    public static int LastTileX;
    public static int LastTileY;

    private bool _spawnAttempted;
    private int _spawnDelay;

    public override void OnWorldLoad()
    {
        ExistsInWorld = false;
        LastTileX = 0;
        LastTileY = 0;
        _spawnAttempted = false;
        _spawnDelay = 0;
    }

    public override void OnWorldUnload()
    {
        ExistsInWorld = false;
        LastTileX = 0;
        LastTileY = 0;
        _spawnAttempted = false;
        _spawnDelay = 0;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (!ExistsInWorld)
            return;

        tag[SaveKey] = new TagCompound
        {
            [KeyExists] = true,
            [KeyTileX] = LastTileX,
            [KeyTileY] = LastTileY,
        };
    }

    public override void LoadWorldData(TagCompound tag)
    {
        ExistsInWorld = false;
        LastTileX = 0;
        LastTileY = 0;

        if (!tag.ContainsKey(SaveKey))
            return;

        try
        {
            var data = tag.Get<TagCompound>(SaveKey);
            ExistsInWorld = data.ContainsKey(KeyExists) && data.GetBool(KeyExists);
            LastTileX = data.ContainsKey(KeyTileX) ? data.GetInt(KeyTileX) : 0;
            LastTileY = data.ContainsKey(KeyTileY) ? data.GetInt(KeyTileY) : 0;
        }
        catch
        {
            ExistsInWorld = false;
            LastTileX = 0;
            LastTileY = 0;
        }
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient)
            return;

        _spawnDelay++;

        int siayType = ModContent.NPCType<Siay>();
        NPC? siay = FindActiveNpc(siayType);

        if (siay != null)
        {
            ExistsInWorld = true;
            LastTileX = (int)(siay.Center.X / 16f);
            LastTileY = (int)(siay.Center.Y / 16f);
            return;
        }

        if (!ExistsInWorld)
            return;

        if (_spawnAttempted)
            return;

        // 延迟一点再生成，避免进世界最开始的各种初始化阶段导致位置/碰撞异常
        if (_spawnDelay < 60)
            return;

        if (!TrySpawnSiay(siayType))
            return;

        _spawnAttempted = true;
    }

    private static NPC? FindActiveNpc(int npcType)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n != null && n.active && n.type == npcType)
                return n;
        }
        return null;
    }

    private static bool TrySpawnSiay(int siayType)
    {
        int tileX = LastTileX;
        int tileY = LastTileY;

        if (!IsTileCoordinateSane(tileX, tileY))
        {
            tileX = Main.spawnTileX;
            tileY = Main.spawnTileY;
        }

        int worldX = tileX * 16;
        int worldY = tileY * 16;

        try
        {
            int index = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), worldX, worldY, siayType);
            if (index < 0 || index >= Main.maxNPCs)
                return false;

            var npc = Main.npc[index];
            if (npc != null)
            {
                npc.netUpdate = true;
                return true;
            }
        }
        catch
        {
            // ignored
        }

        return false;
    }

    private static bool IsTileCoordinateSane(int tileX, int tileY)
    {
        if (tileX <= 10 || tileX >= Main.maxTilesX - 10)
            return false;
        if (tileY <= 10 || tileY >= Main.maxTilesY - 10)
            return false;
        return true;
    }
}

