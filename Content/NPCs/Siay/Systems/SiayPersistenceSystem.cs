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

            // 重载世界时：若幽光庇护所存在，则优先把希娅“拉回/刷回”到庇护所地面附近，避免她记在很远的位置。
            // 仅在刚进世界的短时间内执行一次，避免游戏过程中突然瞬移打断观感。
            if (_spawnDelay < InitialWorldJoinSpawnDelayTicks + 90 &&
                global::Luxcinder.LuxcinderWorld.TryGetDimLightSanctuaryAnchorTile(out int anchorX, out int anchorY))
            {
                float distTiles = Vector2.Distance(siay.Center / 16f, new Vector2(anchorX, anchorY));
                if (distTiles > 60f)
                {
                    Vector2 bottomCenter = SiaySpawnUtil.FindReasonableSpawnPosBottomCenter(anchorX, anchorY, siay.width, siay.height);
                    siay.Bottom = bottomCenter;
                    siay.velocity = Vector2.Zero;
                    siay.netUpdate = true;
                }
            }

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

        if (global::Luxcinder.LuxcinderWorld.TryGetDimLightSanctuaryAnchorTile(out int anchorX, out int anchorY))
        {
            tileX = anchorX;
            tileY = anchorY;
        }

        if (!IsTileCoordinateSane(tileX, tileY))
        {
            tileX = Main.spawnTileX;
            tileY = Main.spawnTileY;
        }

        const int SiayWidth = 40;
        const int SiayHeight = 70;
        Vector2 spawnPos = SiaySpawnUtil.FindReasonableSpawnPosBottomCenter(tileX, tileY, SiayWidth, SiayHeight);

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

    private static bool IsTileCoordinateSane(int tileX, int tileY)
    {
        if (tileX <= 10 || tileX >= Main.maxTilesX - 10)
            return false;
        if (tileY <= 10 || tileY >= Main.maxTilesY - 10)
            return false;
        return true;
    }
}
