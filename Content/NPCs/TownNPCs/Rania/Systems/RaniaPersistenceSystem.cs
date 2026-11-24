#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania;

/// <summary>
/// Rania NPC 世界持久化：
/// - 记录是否出现过以及最后位置
/// - 重新进入世界时若 NPC 不存在则在记录位置生成
/// </summary>
public sealed class RaniaPersistenceSystem : ModSystem
{
    private const string SaveKey = "rania_persist";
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
    private bool _currentWorldInitialized;
    private bool _hasPersistedWorldRecord;

    public override void ClearWorld() => ResetRuntimeState();

    public override void OnWorldLoad()
    {
        ResetRuntimeState();
        _currentWorldInitialized = true;
    }

    public override void OnWorldUnload()
    {
        ResetRuntimeState();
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
        ResetRuntimeState();

        try
        {
            if (!tag.ContainsKey(SaveKey))
                return;

            var data = tag.Get<TagCompound>(SaveKey);
            ExistsInWorld = data.ContainsKey(KeyExists) && data.GetBool(KeyExists);
            LastTileX = data.ContainsKey(KeyTileX) ? data.GetInt(KeyTileX) : 0;
            LastTileY = data.ContainsKey(KeyTileY) ? data.GetInt(KeyTileY) : 0;
            _hasPersistedWorldRecord = ExistsInWorld;
        }
        catch
        {
            ClearNpcState();
            _hasPersistedWorldRecord = false;
        }
        finally
        {
            _currentWorldInitialized = true;
        }
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient)
            return;

        // 静态字段会跨角色和世界切换存活；当前世界尚未初始化，或没有本世界的到达证据时，禁止恢复冉妮娅。
        if (!_currentWorldInitialized)
            return;

        if (!HasCurrentWorldArrivalEvidence())
        {
            ClearNpcState();
            _spawnDelay = 0;
            _respawnCooldown = 0;
            return;
        }

        if (global::Luxcinder.LuxcinderWorld.IsRaniaArrivalPending)
            return;

        _spawnDelay++;

        int raniaType = ModContent.NPCType<Rania>();
        NPC? rania = FindActiveNpc(raniaType);

        if (rania != null)
        {
            ExistsInWorld = true;
            LastTileX = (int)(rania.Center.X / 16f);
            LastTileY = (int)(rania.Center.Y / 16f);
            return;
        }

        // 兼容旧存档：明确的传送门/到达标记存在，但尚未保存 rania_persist。
        if (!ExistsInWorld)
        {
            if (global::Luxcinder.LuxcinderWorld.raniaArrived ||
                global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated ||
                global::Luxcinder.LuxcinderWorld.raniaSummonDebugActivated)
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

        bool spawned = TrySpawnRania(raniaType);
        _respawnCooldown = spawned ? RespawnCooldownTicksSuccess : RespawnCooldownTicksFail;
    }

    private bool HasCurrentWorldArrivalEvidence()
    {
        return _hasPersistedWorldRecord ||
            global::Luxcinder.LuxcinderWorld.raniaArrived ||
            global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated ||
            global::Luxcinder.LuxcinderWorld.raniaSummonDebugActivated;
    }

    private void ResetRuntimeState()
    {
        ClearNpcState();
        _spawnDelay = 0;
        _respawnCooldown = 0;
        _currentWorldInitialized = false;
        _hasPersistedWorldRecord = false;
    }

    private static void ClearNpcState()
    {
        ExistsInWorld = false;
        LastTileX = 0;
        LastTileY = 0;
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

    private static bool TrySpawnRania(int raniaType)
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

        const int RaniaWidth = 40;
        const int RaniaHeight = 70;
        Vector2 spawnPos = RaniaSpawnUtil.FindReasonableSpawnPosBottomCenter(tileX, tileY, RaniaWidth, RaniaHeight);

        try
        {
            int index = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(), (int)spawnPos.X, (int)spawnPos.Y, raniaType);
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
