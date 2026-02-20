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

    private const int InitialWorldJoinSpawnDelayTicks = 60;
    private const int RespawnCooldownTicksSuccess = 300;
    private const int RespawnCooldownTicksFail = 30;

    public static bool ExistsInWorld;
    public static int LastTileX;
    public static int LastTileY;

    private int _spawnDelay;
    private int _respawnCooldown;

    public override void OnWorldLoad()
    {
        ExistsInWorld = false;
        LastTileX = 0;
        LastTileY = 0;
        _spawnDelay = 0;
        _respawnCooldown = 0;
    }

    public override void OnWorldUnload()
    {
        _spawnDelay = 0;
        _respawnCooldown = 0;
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

        // 兼容旧存档/旧版本：如果世界进度已经证明“希娅出现过”，但我们没有保存到 siay_persist，也照样补档并刷新出来。
        if (!ExistsInWorld)
        {
            if (global::Luxcinder.LuxcinderWorld.siaySummonDebugActivated ||
                global::Luxcinder.LuxcinderWorld.siayHelpBookEncyclopediaTurnedIn ||
                global::Luxcinder.LuxcinderWorld.siayHelpBookScienceTechTurnedIn ||
                global::Luxcinder.LuxcinderWorld.siayHelpBookSurvivalGuideTurnedIn)
            {
                ExistsInWorld = true;
                if (!IsTileCoordinateSane(LastTileX, LastTileY))
                {
                    LastTileX = Main.spawnTileX;
                    LastTileY = Main.spawnTileY;
                }
            }
            else
            {
                return;
            }
        }

        // 延迟一点再生成，避免进世界最开始的各种初始化阶段导致位置/碰撞异常
        if (_spawnDelay < InitialWorldJoinSpawnDelayTicks)
            return;

        // 允许失败后重试：避免“生成在方块里秒死/卡死 -> 永久消失”。
        if (_respawnCooldown > 0)
        {
            _respawnCooldown--;
            return;
        }

        bool spawned = TrySpawnSiay(siayType);
        _respawnCooldown = spawned ? RespawnCooldownTicksSuccess : RespawnCooldownTicksFail;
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

        Vector2 spawnPos = FindReasonableSpawnPos(tileX, tileY);

        try
        {
            int index = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), (int)spawnPos.X, (int)spawnPos.Y, siayType);
            if (index < 0 || index >= Main.maxNPCs)
                return false;

            var npc = Main.npc[index];
            if (npc != null)
            {
                ExistsInWorld = true;
                LastTileX = (int)(npc.Center.X / 16f);
                LastTileY = (int)(npc.Center.Y / 16f);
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

    private static Vector2 FindReasonableSpawnPos(int baseTileX, int baseTileY)
    {
        Vector2 fallback = new Vector2(Main.spawnTileX * 16f + 8f, Main.spawnTileY * 16f - 16f);

        int attempts = 80;
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            int tileX = Utils.Clamp(baseTileX + Main.rand.Next(-10, 11), 10, Main.maxTilesX - 11);
            int tileY = Utils.Clamp(baseTileY - Main.rand.Next(6, 14), 10, Main.maxTilesY - 11);

            int foundSolidY = -1;
            int scanEnd = Math.Min(tileY + 160, Main.maxTilesY - 11);
            for (int yy = tileY; yy <= scanEnd; yy++)
            {
                if (!WorldGen.SolidOrSlopedTile(tileX, yy))
                    continue;
                foundSolidY = yy;
                break;
            }

            if (foundSolidY == -1)
                continue;

            Vector2 pos = new Vector2(tileX * 16f + 8f, foundSolidY * 16f - 16f);
            if (Collision.SolidCollision(pos - new Vector2(20f, 70f), 40, 70))
                continue;

            return pos;
        }

        return fallback;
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
