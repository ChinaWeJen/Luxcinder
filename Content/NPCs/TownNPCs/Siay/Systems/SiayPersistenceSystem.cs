#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.NPCs.TownNPCs.Siay;

/// <summary>
/// Siay NPC 世界持久化：
/// - 记录是否出现过以及最后位置
/// - 重新进入世界时若 NPC 不存在则在记录位置生成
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

        // 兼容旧存档：世界进度已满足但未保存到 siay_persist 时，仍允许生成
        if (!ExistsInWorld)
        {
            if (global::Luxcinder.LuxcinderWorld.siayArrived ||
                global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated ||
                global::Luxcinder.LuxcinderWorld.siaySummonDebugActivated ||
                global::Luxcinder.LuxcinderWorld.siayHelpBookEncyclopediaTurnedIn ||
                global::Luxcinder.LuxcinderWorld.siayHelpBookScienceTechTurnedIn ||
                global::Luxcinder.LuxcinderWorld.siayHelpBookSurvivalGuideTurnedIn)
            {
                ExistsInWorld = true;
                if (!IsTileCoordinateSane(LastTileX, LastTileY))
                {
                    if (global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalHasTopLeft)
                    {
                        LastTileX = global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalTopLeftX + 24;
                        LastTileY = global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalTopLeftY + 24;
                    }
                    else
                    {
                        LastTileX = Main.spawnTileX;
                        LastTileY = Main.spawnTileY;
                    }
                }
            }
            else
            {
                return;
            }
        }

        // 延迟生成，避免刚进世界的初始化阶段碰撞异常
        if (_spawnDelay < InitialWorldJoinSpawnDelayTicks)
            return;

        // 失败后重试，避免生成在方块内导致永久消失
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
