#nullable enable
using System.IO;
using Luxcinder.Functions.Features.Blueprints;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

public enum RuinsRestorationPhase : byte
{
    Locked,
    Restoring,
    RewardAvailable,
    RewardClaimed,
}

public readonly record struct RuinsSiteState(bool HasLocation, Point TopLeft, RuinsRestorationPhase Phase, int Timer, Vector2 RepairOrigin = default);

public sealed class RuinsRestorationWorldSystem : ModSystem
{
    public const int BuildingRevealTicks = 120;
    public const int RewardReleaseTicks = RuinsRewardBeamTimeline.RewardTick;

    private const string SavePrefix = "RuinsRestoration";
    private const int MissingSiteScanInterval = 30;
    private const int MissingSiteScanMaxTicks = 1800;
    private const int MissingSiteScanRadius = 80;
    private static readonly RuinsSiteState[] Sites = new RuinsSiteState[System.Enum.GetValues<RuinsSiteId>().Length];
    private static int _rewardRecoveryTimer;
    private static int _missingSiteScanTimer;
    private static int _missingSiteScanAge;

    public override void ClearWorld() => Clear();

    public override void OnWorldLoad() => ClearWorld();

    public override void OnWorldUnload() => ClearWorld();

    public override void SaveWorldData(TagCompound tag)
    {
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            RuinsSiteState site = Sites[(int)id];
            if (!site.HasLocation)
                continue;

            string key = GetSaveKey(id);
            tag[key + "X"] = site.TopLeft.X;
            tag[key + "Y"] = site.TopLeft.Y;
            tag[key + "Phase"] = (byte)site.Phase;
            if (site.Phase == RuinsRestorationPhase.Restoring)
            {
                tag[key + "Timer"] = site.Timer;
                tag[key + "RepairOrigin"] = site.RepairOrigin;
            }
        }
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Clear();
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            string key = GetSaveKey(id);
            if (TryReadLocation(tag, key, out Point topLeft))
                Sites[(int)id] = ReadSite(tag, key, id, topLeft);
        }

        // Earlier production builds saved enum member names after obfuscation.
        // Recover the original identity from the placed tiles, so the saved phase follows its own ruin.
        foreach (var entry in tag)
        {
            string coordinateKey = entry.Key;
            if (!coordinateKey.StartsWith(SavePrefix, System.StringComparison.Ordinal) ||
                !coordinateKey.EndsWith("X", System.StringComparison.Ordinal))
                continue;

            string key = coordinateKey[..^1];
            if (!tag.ContainsKey(key + "Phase") || !TryReadLocation(tag, key, out Point topLeft))
                continue;

            Tile tile = Main.tile[topLeft.X, topLeft.Y];
            if (tile is not { HasTile: true } || !RuinsBuildingShared.TryGetSiteId(tile.TileType, out RuinsSiteId id) ||
                Sites[(int)id].HasLocation || key == GetSaveKey(id) ||
                !RuinsBuildingPlacement.IsCompleteSite(RuinsBuildingShared.GetInfo(id), topLeft))
                continue;

            Sites[(int)id] = ReadSite(tag, key, id, topLeft);
        }
    }

    private static bool TryReadLocation(TagCompound tag, string key, out Point topLeft)
    {
        topLeft = default;
        if (!tag.TryGet<int>(key + "X", out int x) || !tag.TryGet<int>(key + "Y", out int y) ||
            !WorldGen.InWorld(x, y, 1))
            return false;

        topLeft = new Point(x, y);
        return true;
    }

    private static RuinsSiteState ReadSite(TagCompound tag, string key, RuinsSiteId id, Point topLeft)
    {
        int phaseValue = ReadIntValue(tag, key + "Phase");
        RuinsRestorationPhase phase = phaseValue >= (int)RuinsRestorationPhase.Locked &&
            phaseValue <= (int)RuinsRestorationPhase.RewardClaimed
            ? (RuinsRestorationPhase)phaseValue
            : RuinsRestorationPhase.Locked;
        int timer = phase == RuinsRestorationPhase.Restoring
            ? Utils.Clamp(tag.GetInt(key + "Timer"), 0, RewardReleaseTicks - 1)
            : 0;
        Vector2 origin = tag.ContainsKey(key + "RepairOrigin") ? tag.Get<Vector2>(key + "RepairOrigin")
            : RuinsBuildingShared.GetGroundImpactPosition(topLeft, RuinsBuildingShared.GetInfo(id));
        return new RuinsSiteState(true, topLeft, phase, timer, origin);
    }

    public override void NetSend(BinaryWriter writer)
    {
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            RuinsSiteState site = Sites[(int)id];
            writer.Write(site.HasLocation);
            if (!site.HasLocation)
                continue;

            writer.Write(site.TopLeft.X);
            writer.Write(site.TopLeft.Y);
            writer.Write((byte)site.Phase);
            writer.Write((ushort)Utils.Clamp(site.Timer, 0, RewardReleaseTicks));
            writer.Write(site.RepairOrigin.X);
            writer.Write(site.RepairOrigin.Y);
        }
    }

    public override void NetReceive(BinaryReader reader)
    {
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            if (!reader.ReadBoolean())
            {
                Sites[(int)id] = default;
                continue;
            }

            Point topLeft = new(reader.ReadInt32(), reader.ReadInt32());
            RuinsRestorationPhase phase = (RuinsRestorationPhase)reader.ReadByte();
            int timer = reader.ReadUInt16();
            Vector2 origin = new(reader.ReadSingle(), reader.ReadSingle());
            Sites[(int)id] = new RuinsSiteState(true, topLeft, phase, timer, origin);
        }
    }

    public override void PostUpdateWorld()
    {
        if (Main.gameMenu)
            return;

        if (Main.netMode != NetmodeID.MultiplayerClient &&
            _missingSiteScanAge < MissingSiteScanMaxTicks &&
            ++_missingSiteScanTimer >= MissingSiteScanInterval)
        {
            _missingSiteScanTimer = 0;
            _missingSiteScanAge += MissingSiteScanInterval;
            RecoverMissingSitesNearPlayers();
        }

        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            RuinsSiteState site = Sites[(int)id];
            if (!site.HasLocation || site.Phase != RuinsRestorationPhase.Restoring)
                continue;

            int nextTimer = site.Timer + 1;
            Sites[(int)id] = site with { Timer = nextTimer };
            if (nextTimer < RewardReleaseTicks || Main.netMode == NetmodeID.MultiplayerClient)
                continue;

            if (!ReleaseReward(id, site.TopLeft))
                Sites[(int)id] = site with { Timer = RewardReleaseTicks - 1 };
        }

        if (Main.netMode != NetmodeID.MultiplayerClient && ++_rewardRecoveryTimer >= 60)
        {
            _rewardRecoveryTimer = 0;
            RecoverAvailableRewards();
        }
    }

    public static void RegisterGeneratedSite(RuinsSiteId id, Point topLeft)
    {
        if (!RuinsBuildingShared.RestorationSites.Contains(id))
            return;

        RuinsSiteState existing = Sites[(int)id];
        if (existing.HasLocation && existing.TopLeft == topLeft && IsRestored(existing.Phase))
            return;

        Sites[(int)id] = new RuinsSiteState(true, topLeft, RuinsRestorationPhase.Locked, 0);
    }

    public static bool TryGetSite(RuinsSiteId id, out RuinsSiteState site)
    {
        site = RuinsBuildingShared.RestorationSites.Contains(id) ? Sites[(int)id] : default;
        return site.HasLocation;
    }

    public static bool IsTileLocked(int tileX, int tileY, int tileType)
    {
        if (!RuinsBuildingShared.TryGetSiteId(tileType, out RuinsSiteId id) ||
            !TryGetSite(id, out RuinsSiteState site) ||
            IsRestored(site.Phase))
        {
            return false;
        }

        RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
        return tileX >= site.TopLeft.X && tileX < site.TopLeft.X + info.Width &&
            tileY >= site.TopLeft.Y && tileY < site.TopLeft.Y + info.Height;
    }

    public static float GetTileMaskAmount(int tileX, int tileY, int tileType)
    {
        if (!RuinsBuildingShared.TryGetSiteId(tileType, out RuinsSiteId id) ||
            !TryGetSite(id, out RuinsSiteState site) ||
            IsRestored(site.Phase))
        {
            return 0f;
        }

        RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
        if (tileX < site.TopLeft.X || tileX >= site.TopLeft.X + info.Width ||
            tileY < site.TopLeft.Y || tileY >= site.TopLeft.Y + info.Height)
        {
            return 0f;
        }

        if (site.Phase == RuinsRestorationPhase.Locked)
            return 1f;

        float reveal = MathHelper.Clamp(site.Timer / (float)BuildingRevealTicks, 0f, 1f);
        reveal = MathHelper.SmoothStep(0f, 1f, reveal);
        return 1f - reveal;
    }

    public static BlueprintBuildState EvaluateFor(Player player)
    {
        if (player == null || !player.active)
            return BlueprintBuildState.Locked;

        bool hasLockedSite = false;
        bool hasRestoringSite = false;
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            RuinsSiteState site = Sites[(int)id];
            if (!site.HasLocation || IsRestored(site.Phase))
                continue;

            if (site.Phase == RuinsRestorationPhase.Locked)
                hasLockedSite = true;
            else
                hasRestoringSite = true;

            RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
            if (DistanceToBounds(RuinsBuildingShared.GetWorldBounds(site.TopLeft, info), player.Center) >
                RuinsBuildingShared.InteractionRangePixels)
            {
                continue;
            }

            return site.Phase == RuinsRestorationPhase.Locked
                ? BlueprintBuildState.Ready
                : BlueprintBuildState.Restoring;
        }

        if (!hasLockedSite && !hasRestoringSite && AllSitesRegistered())
            return BlueprintBuildState.Completed;
        return BlueprintBuildState.NoNearbySite;
    }

    public static bool TryBeginNearest(Player player)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || EvaluateFor(player) != BlueprintBuildState.Ready)
            return false;

        float bestDistance = float.MaxValue;
        RuinsSiteId bestId = default;
        bool found = false;
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            RuinsSiteState site = Sites[(int)id];
            if (!site.HasLocation || site.Phase != RuinsRestorationPhase.Locked)
                continue;

            RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
            float distance = DistanceToBounds(RuinsBuildingShared.GetWorldBounds(site.TopLeft, info), player.Center);
            if (distance <= RuinsBuildingShared.InteractionRangePixels && distance < bestDistance)
            {
                bestDistance = distance;
                bestId = id;
                found = true;
            }
        }

        if (!found)
            return false;

        RuinsSiteState target = Sites[(int)bestId];
        if (bestId == RuinsSiteId.SpeechlessSeaRuins && !RuinsEncounterStateSystem.IsCompleted(bestId, target.TopLeft))
        {
            // A restoration attempt starts the encounter; only an actual boss kill removes this gate.
            RuinsEncounterSystem.TrySummon(player, target.TopLeft.X, target.TopLeft.Y);
            RuinsEncounterSystem.ShowRestorationBlocked(player);
            return false;
        }

        Sites[(int)bestId] = target with { Phase = RuinsRestorationPhase.Restoring, Timer = 0, RepairOrigin = player.Center };
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
        return true;
    }

    public static void MarkRewardClaimed(int itemType)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            RuinsSiteState site = Sites[(int)id];
            if (!site.HasLocation || site.Phase != RuinsRestorationPhase.RewardAvailable ||
                RuinsBuildingShared.GetInfo(id).RewardItemType != itemType)
            {
                continue;
            }

            Sites[(int)id] = site with { Phase = RuinsRestorationPhase.RewardClaimed, Timer = 0 };
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
            return;
        }
    }

    private static bool ReleaseReward(RuinsSiteId id, Point topLeft)
    {
        RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
        if (info.RewardItemType <= ItemID.None)
        {
            Sites[(int)id] = new RuinsSiteState(true, topLeft, RuinsRestorationPhase.RewardClaimed, 0);
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
            return true;
        }
        Vector2 position = RuinsBuildingShared.GetRewardLandingPosition(topLeft, info);
        int itemIndex = Item.NewItem(
            new EntitySource_Misc("RuinsRestoration"),
            new Rectangle((int)position.X - 8, (int)position.Y - 8, 16, 16),
            info.RewardItemType);
        if (itemIndex < 0 || itemIndex >= Main.maxItems)
            return false;

        Main.item[itemIndex].velocity = new Vector2(0f, 0.2f);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncItem, -1, -1, null, itemIndex);

        Sites[(int)id] = new RuinsSiteState(true, topLeft, RuinsRestorationPhase.RewardAvailable, 0);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
        return true;
    }

    private static void RecoverAvailableRewards()
    {
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            RuinsSiteState site = Sites[(int)id];
            if (!site.HasLocation || site.Phase != RuinsRestorationPhase.RewardAvailable)
                continue;

            RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
            if (!HasActiveWorldItem(info.RewardItemType))
                ReleaseReward(id, site.TopLeft);
        }
    }

    private static bool HasActiveWorldItem(int itemType)
    {
        for (int itemIndex = 0; itemIndex < Main.maxItems; itemIndex++)
        {
            Item item = Main.item[itemIndex];
            if (item is { active: true } && item.type == itemType)
                return true;
        }
        return false;
    }

    private static bool IsRestored(RuinsRestorationPhase phase)
        => phase is RuinsRestorationPhase.RewardAvailable or RuinsRestorationPhase.RewardClaimed;

    private static void RecoverMissingSitesNearPlayers()
    {
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            RuinsSiteState recordedSite = Sites[(int)id];
            if (recordedSite.HasLocation)
            {
                RuinsSiteInfo recordedInfo = RuinsBuildingShared.GetInfo(id);
                if (RuinsBuildingShared.TryGetTopLeft(
                        recordedSite.TopLeft.X,
                        recordedSite.TopLeft.Y,
                        recordedInfo,
                        out Point resolvedTopLeft) &&
                    resolvedTopLeft == recordedSite.TopLeft &&
                    RuinsBuildingPlacement.TryFindNearbySite(
                        id,
                        recordedSite.TopLeft,
                        0,
                        out _))
                {
                    continue;
                }

                if (RuinsBuildingShared.TryGetTopLeft(recordedSite.TopLeft.X, recordedSite.TopLeft.Y,
                        recordedInfo, out Point normalized) &&
                    RuinsBuildingPlacement.TryFindNearbySite(id, normalized, 0, out _))
                {
                    Sites[(int)id] = recordedSite with { TopLeft = normalized };
                    if (Main.netMode == NetmodeID.Server)
                        NetMessage.SendData(MessageID.WorldData);
                    continue;
                }

                Sites[(int)id] = default;
            }

            for (int playerIndex = 0; playerIndex < Main.maxPlayers; playerIndex++)
            {
                Player player = Main.player[playerIndex];
                if (player is not { active: true })
                    continue;

                Point center = player.Center.ToTileCoordinates();
                if (!RuinsBuildingPlacement.TryFindNearbySite(
                        id,
                        center,
                        MissingSiteScanRadius,
                        out Point topLeft))
                {
                    continue;
                }

                RegisterGeneratedSite(id, topLeft);
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.WorldData);
                break;
            }
        }
    }

    private static bool AllSitesRegistered()
    {
        foreach (RuinsSiteState site in Sites)
        {
            if (!site.HasLocation)
                return false;
        }
        return true;
    }

    private static float DistanceToBounds(Rectangle bounds, Vector2 point)
    {
        float x = MathHelper.Clamp(point.X, bounds.Left, bounds.Right);
        float y = MathHelper.Clamp(point.Y, bounds.Top, bounds.Bottom);
        return Vector2.Distance(point, new Vector2(x, y));
    }

    private static string GetSaveKey(RuinsSiteId id) => SavePrefix + RuinsSiteIdentity.GetStableName(id);

    private static int ReadIntValue(TagCompound tag, string key)
    {
        if (!tag.ContainsKey(key))
            return 0;

        object value = tag[key];
        return value switch
        {
            byte byteValue => byteValue,
            sbyte sbyteValue => sbyteValue,
            short shortValue => shortValue,
            ushort ushortValue => ushortValue,
            int intValue => intValue,
            uint uintValue when uintValue <= int.MaxValue => (int)uintValue,
            long longValue when longValue >= int.MinValue && longValue <= int.MaxValue => (int)longValue,
            _ => 0,
        };
    }

    private static void Clear()
    {
        System.Array.Clear(Sites, 0, Sites.Length);
        _rewardRecoveryTimer = 0;
        _missingSiteScanTimer = 0;
        _missingSiteScanAge = 0;
    }
}
