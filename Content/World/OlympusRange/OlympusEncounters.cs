using System;
using System.Collections.Generic;
using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.Enemies.GoldenGuards;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal enum OlympusHabitat { Outside, Surface, Temple, Upper, Middle, Deep, Portal }

internal sealed class OlympusEncounters : ModSystem
{
    private const int UpdatePeriod = 30;
    private const int Neighborhood = 1600;
    private const int RetryDelay = 180;

    private sealed class Encounter(int id, Vector2 origin, ulong ready)
    {
        public readonly int Id = id;
        public Vector2 Origin = origin;
        public ulong Ready = ready;
        public bool Active;
        public OlympusHabitat Habitat;
        public ulong LastNearby = ready;
    }

    private readonly record struct Spawn(int Type, Point Feet);
    private readonly List<Encounter> _encounters = new();
    private int _nextId;

    internal static bool EventActive => Main.bloodMoon || Main.eclipse || Main.pumpkinMoon || Main.snowMoon ||
        Main.invasionType != 0 && Main.invasionSize > 0 || DD2Event.Ongoing;

    public override void ClearWorld()
    {
        _encounters.Clear();
        _nextId = 0;
    }

    public override void PostUpdateNPCs()
    {
        ulong now = Main.GameUpdateCount;
        if (Main.netMode == NetmodeID.MultiplayerClient || now % UpdatePeriod != 0)
            return;

        foreach (Encounter encounter in _encounters)
        {
            if (AnyPlayerNear(encounter.Origin, Neighborhood))
                encounter.LastNearby = now;

            if (encounter.Active && !StillOccupied(encounter, now))
            {
                encounter.Active = false;
                encounter.Ready = now + (ulong)NextDelay(encounter.Habitat);
            }
        }

        _encounters.RemoveAll(e => !e.Active && now > e.Ready && now > e.LastNearby + 1800);
        if (EventActive)
            return;

        foreach (Player player in Main.ActivePlayers)
        {
            if (!CanHost(player))
                continue;

            Point tile = player.Center.ToTileCoordinates();
            OlympusHabitat habitat = Classify(tile.X, tile.Y);
            if (habitat is OlympusHabitat.Outside or OlympusHabitat.Portal ||
                !Main.dayTime && habitat is OlympusHabitat.Surface or OlympusHabitat.Temple)
                continue;

            Encounter encounter = _encounters.Find(e => e.Active && Near(e.Origin, player.Center, Neighborhood)) ??
                _encounters.Find(e => Near(e.Origin, player.Center, Neighborhood));
            if (encounter is null)
            {
                _encounters.Add(new Encounter(++_nextId, player.Center, now + (ulong)Main.rand.Next(8 * 60, 12 * 60 + 1)));
                continue;
            }

            if (encounter.Active || now < encounter.Ready)
                continue;

            if (!TrySpawnGroup(encounter, player, habitat))
                encounter.Ready = now + RetryDelay;
        }
    }

    internal static OlympusHabitat Classify(int x, int y)
    {
        if (NightmareArenaSpawnBlocker.IsInsideArena(x, y))
            return OlympusHabitat.Outside;

        if (OlympusRangeCaveEcology.TryGetDepthBand(x, y, out OlympusRootCaveDepthBand band))
            return band switch
            {
                OlympusRootCaveDepthBand.Upper => OlympusHabitat.Upper,
                OlympusRootCaveDepthBand.Middle => OlympusHabitat.Middle,
                _ => OlympusHabitat.Deep
            };

        if (!OlympusRangeWorldSystem.TryGetRegion(out int left, out int right) || x < left || x > right ||
            !OlympusRangeWorldSystem.TryGetVerticalBounds(out int peak, out int baseY) || y < peak - 24 || y > baseY + 36)
            return OlympusHabitat.Outside;

        if (LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int portalX, out int portalY) &&
            x >= portalX - 22 && x < portalX + AncientDeepLightPortalShared.Width + 22 &&
            y >= portalY - 8 && y < portalY + AncientDeepLightPortalShared.Height + 12)
            return OlympusHabitat.Portal;

        return OlympusRangeWorldSystem.TryGetTempleBounds(out left, out right, out int top, out int bottom) &&
            x >= left - 40 && x <= right + 40 && y >= top - 30 && y <= bottom + 30
            ? OlympusHabitat.Temple : OlympusHabitat.Surface;
    }

    private static int NextDelay(OlympusHabitat habitat)
    {
        (int low, int high) = habitat switch
        {
            OlympusHabitat.Surface => (24, 34),
            OlympusHabitat.Temple => (30, 42),
            OlympusHabitat.Upper => (26, 38),
            OlympusHabitat.Middle => (24, 34),
            _ => (22, 32)
        };
        return Main.rand.Next(low * 60, high * 60 + 1);
    }

    private static bool CanHost(Player player) =>
        !player.dead && !player.ghost && !player.ZoneDungeon && player.townNPCs < 2f;

    private static bool Near(Vector2 a, Vector2 b, float radius) =>
        Vector2.DistanceSquared(a, b) < radius * radius;

    private static bool AnyPlayerNear(Vector2 point, float radius)
    {
        foreach (Player player in Main.ActivePlayers)
            if (!player.dead && !player.ghost && Near(player.Center, point, radius))
                return true;
        return false;
    }

    private static bool StillOccupied(Encounter encounter, ulong now)
    {
        bool occupied = false;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.TryGetGlobalNPC(out OlympusEncounterNPC member) || member.Group != encounter.Id)
                continue;

            if (now > encounter.LastNearby + 600 && !AnyPlayerNear(npc.Center, Neighborhood))
            {
                Remove(npc);
                continue;
            }

            occupied = true;
        }

        return occupied;
    }

    internal static void Remove(NPC npc)
    {
        npc.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
    }

    private static int[] ChooseGroup(OlympusHabitat habitat)
    {
        int guard = ModContent.NPCType<Guard>();
        int fly = ModContent.NPCType<MechanicalFly>();
        int dome = ModContent.NPCType<HolyRelicDome>();
        return habitat switch
        {
            OlympusHabitat.Surface or OlympusHabitat.Temple => SurfaceGroup(guard, fly, dome,
                habitat == OlympusHabitat.Temple && Main.rand.Next(100) < 15 && !NPC.AnyNPCs(dome)),
            OlympusHabitat.Upper => [NPCID.GreenSlime, Main.rand.NextBool() ? NPCID.BlueSlime : NPCID.CaveBat],
            OlympusHabitat.Middle => [NPCID.BlackSlime, Main.rand.NextBool(5) ? NPCID.GiantWormHead : NPCID.CaveBat],
            OlympusHabitat.Deep when Main.rand.NextBool(4) => [NPCID.Skeleton, NPCID.GiantWormHead],
            OlympusHabitat.Deep when Main.rand.NextBool(4) => [NPCID.Skeleton, NPCID.BlackSlime, NPCID.UndeadMiner],
            _ => [NPCID.Skeleton, Main.rand.NextBool() ? NPCID.BlackSlime : NPCID.CaveBat]
        };
    }

    private static int[] SurfaceGroup(int guard, int fly, int dome, bool sentinel)
    {
        bool afterEye = NPC.downedBoss1;
        bool afterSkeletron = NPC.downedBoss3;
        if (afterEye && afterSkeletron)
            return sentinel ? [guard, dome, fly, guard] : [guard, fly, guard, fly];
        if (afterEye || afterSkeletron)
            return sentinel ? [guard, dome, fly] : [guard, fly, guard];
        return sentinel ? [guard, dome] : [guard, fly];
    }

    private static bool TrySpawnGroup(Encounter encounter, Player player, OlympusHabitat habitat)
    {
        int[] types = ChooseGroup(habitat);
        Span<Spawn> placements = stackalloc Spawn[types.Length];
        Point origin = player.Center.ToTileCoordinates();
        bool cave = habitat is OlympusHabitat.Upper or OlympusHabitat.Middle or OlympusHabitat.Deep;
        for (int attempt = 0; attempt < 32; attempt++)
        {
            int x = origin.X + Main.rand.Next(cave ? 22 : 60, 111) * (Main.rand.NextBool() ? -1 : 1);
            int y = origin.Y + Main.rand.Next(-50, 35);
            int count = types.Length;
            if (!TryPlaceGroup(types, placements, x, y, habitat))
            {
                count = attempt < 16 ? count : attempt < 25 ? Math.Max(2, count - 1) : 2;
                if (count == types.Length || !TryPlaceGroup(types.AsSpan(0, count), placements[..count], x, y, habitat))
                    continue;
            }
            if (!SpawnGroup(placements[..count], encounter, player))
                return false;

            encounter.Origin = player.Center;
            encounter.Habitat = habitat;
            encounter.Active = true;
            return true;
        }

        return false;
    }

    private static bool TryPlaceGroup(ReadOnlySpan<int> types, Span<Spawn> placements, int x, int y, OlympusHabitat habitat)
    {
        placements.Clear();
        for (int i = 0; i < types.Length; i++)
        {
            int column = x + (i == 0 ? 0 : (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 6);
            if (!TryPlace(types[i], column, y, habitat, out Point feet))
                return false;

            if (i > 0 && types[i] != NPCID.GiantWormHead)
            {
                Vector2 first = placements[0].Feet.ToVector2() - new Vector2(0, 14f);
                Vector2 next = feet.ToVector2() - new Vector2(0, 14f);
                if (!HasClearLine(first, next))
                    return false;
            }
            placements[i] = new Spawn(types[i], feet);
        }

        return true;
    }

    private static bool TryPlace(int type, int x, int startY, OlympusHabitat habitat, out Point feet)
    {
        feet = default;
        NPC sample = ContentSamples.NpcsByNetId[type];
        bool flies = sample.noGravity || type == NPCID.CaveBat;
        if (!WorldGen.InWorld(x, startY, 45))
            return false;

        for (int ground = startY; ground < startY + 31; ground++)
        {
            if (!Solid(x, ground) || Classify(x, ground - 1) != habitat)
                continue;

            int px = x * 16 + 8;
            int py = ground * 16 - 2;
            if (type == NPCID.GiantWormHead)
            {
                if (!HasBurrow(x, ground))
                    continue;
                py += 64;
            }
            else
            {
                if (flies)
                    py -= type == ModContent.NPCType<HolyRelicDome>() ? 40 : 20;
                if (!ClearSpace(new Vector2(px - sample.width / 2f, py - sample.height), sample.width, sample.height) ||
                    flies && !ClearSpace(new Vector2(px - sample.width / 2f - 12, py - sample.height - 24),
                        sample.width + 24, sample.height + 24))
                    continue;
            }

            Vector2 center = new(px, py - sample.height / 2f);
            if (type != NPCID.GiantWormHead && Classify(x, center.ToTileCoordinates().Y) != habitat || !HiddenFromPlayers(center, habitat))
                continue;

            feet = new Point(px, py);
            return true;
        }

        return false;
    }

    internal static bool ClearSpace(Vector2 position, int width, int height) =>
        !Collision.SolidCollision(position, width, height, acceptTopSurfaces: false) &&
        !Collision.WetCollision(position, width, height);

    internal static bool HasClearLine(Vector2 start, Vector2 end)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(start, end) / 8f));
        for (int i = 0; i <= steps; i++)
            if (Collision.SolidCollision(Vector2.Lerp(start, end, i / (float)steps) - Vector2.One, 2, 2))
                return false;

        return true;
    }

    internal static bool Solid(int x, int y)
    {
        Tile tile = Framing.GetTileSafely(x, y);
        return tile.HasUnactuatedTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType];
    }

    private static bool HasBurrow(int x, int y)
    {
        for (int dx = -2; dx <= 2; dx++)
            for (int dy = 0; dy <= 5; dy++)
                if (!Solid(x + dx, y + dy))
                    return false;

        return true;
    }

    private static bool HiddenFromPlayers(Vector2 center, OlympusHabitat habitat)
    {
        int visibleX = Main.netMode == NetmodeID.SinglePlayer ? Math.Max(1320, Main.screenWidth / 2 + 60) : 1320;
        int visibleY = Main.netMode == NetmodeID.SinglePlayer ? Math.Max(800, Main.screenHeight / 2 + 60) : 800;
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead || player.ghost)
                continue;

            Vector2 delta = player.Center - center;
            if (Math.Abs(delta.X) >= visibleX || Math.Abs(delta.Y) >= visibleY)
                continue;
            if (delta.LengthSquared() < 400 * 400 || habitat is OlympusHabitat.Surface or OlympusHabitat.Temple ||
                HasClearLine(player.Center, center))
                return false;
        }

        return true;
    }

    private static bool SpawnGroup(ReadOnlySpan<Spawn> placements, Encounter encounter, Player player)
    {
        int slotsNeeded = placements.Length;
        foreach (Spawn spawn in placements)
            if (spawn.Type == NPCID.GiantWormHead)
                slotsNeeded += OlympusEncounterNPC.WormSegments;

        int free = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
            if (!Main.npc[i].active)
                free++;

        if (free < slotsNeeded)
            return false;

        foreach (Spawn spawn in placements)
        {
            int index = NPC.NewNPC(Entity.GetSource_NaturalSpawn(), spawn.Feet.X, spawn.Feet.Y, spawn.Type, Target: player.whoAmI);
            if (index >= Main.maxNPCs)
            {
                foreach (NPC npc in Main.ActiveNPCs)
                    if (npc.TryGetGlobalNPC(out OlympusEncounterNPC member) && member.Group == encounter.Id)
                        Remove(npc);
                return false;
            }

            NPC created = Main.npc[index];
            created.GetGlobalNPC<OlympusEncounterNPC>().Join(created, encounter.Id, player.Center, player.whoAmI);
        }

        return true;
    }
}
