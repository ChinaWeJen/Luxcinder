using Luxcinder.Configs;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Tiles.Building.StoryRuins;
using Luxcinder.Content.World.FangCrimson;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private static bool Complete(Site site, out string failure)
    {
        var ctx = site.Terrain;
        foreach (var (id, top) in site.Ruins())
            if (!RuinsBuildingPlacement.IsCompleteSite(RuinsBuildingShared.GetInfo(id), top)) { failure = $"{id} {top}"; return false; }
        var portal = site.Portal;
        if (!HasCompleteBrokenPortal(portal)) { failure = $"valley portal {portal}"; return false; }
        for (int i = 0; i < ctx.Region.Width; i++)
        {
            int x = ctx.Region.StartX + i;
            if (ctx.NativeToe[i]) continue;
            if (site.Cave is { } cave && (Math.Abs(x - cave.Mouths.LeftMouth.X) <= 12 || Math.Abs(x - cave.Mouths.RightMouth.X) <= 12)) continue;
            int floor = ctx.GlacialRiver.TryGetValue(x, out RiverColumn river) ? river.Floor : ctx.MountainSurfaceTargets[i];
            for (int y = river.Waterline; y > 0 && y < floor; y++)
            {
                Tile water = Main.tile[x, y];
                if (!water.HasTile && water.LiquidType == LiquidID.Water && water.LiquidAmount > 0) continue;
                failure = $"glacial river ({x},{y})";
                return false;
            }
            for (int y = floor; y <= SurfaceBottom(ctx, i); y++)
            {
                Tile tile = Main.tile[x, y];
                if ((!tile.HasTile || !Main.tileSolid[tile.TileType]) && site.Cave?.Layout.Air.Contains(new(x, y)) != true &&
                    !site.Passages.Any(passage => passage.Carves(x, y)))
                { failure = $"mountain shell ({x},{y})"; return false; }
            }
        }
        foreach (int x in Enumerable.Range(ctx.TempleProfile.Bounds.Left, ctx.TempleProfile.Bounds.Right - ctx.TempleProfile.Bounds.Left + 1))
        {
            GetSanctuaryIslandColumn(ctx.TempleProfile, x, out int roof, out int bottom);
            for (int y = roof; y <= bottom; y++)
                if (!WorldGen.SolidTile(x, y)) { failure = $"sanctuary island ({x},{y})"; return false; }
        }
        if (site.Cave != null && !Connected(site.Cave)) { failure = $"root cave entrances or halls disconnected at {ctx.Region.CenterX}"; return false; }
        foreach (var passage in site.Passages)
            if (!CompleteAncientPassage(passage, out failure)) return false;
        failure = "";
        return true;
    }

    private static bool Connected(CavePlan cave)
    {
        // Each node is a two-wide, three-high player clearance. Water, ropes, furniture and platforms are traversable.
        bool Open(Point pos)
        {
            if (!cave.Layout.Air.Contains(pos)) return false;
            for (int dx = 0; dx < 2; dx++)
                for (int dy = 0; dy < 3; dy++)
                {
                    Tile tile = Main.tile[pos.X + dx, pos.Y - dy];
                    if (tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType]) return false;
                }
            return true;
        }
        var seen = new HashSet<Point>();
        var queue = new Queue<Point>();
        Point start = cave.WestHall.Floor - new Point(0, 2);
        if (!Open(start)) return false;
        queue.Enqueue(start);
        seen.Add(start);
        while (queue.TryDequeue(out Point p))
            foreach (Point delta in Neighbors)
            {
                Point next = p + delta;
                if (!seen.Contains(next) && Open(next)) { seen.Add(next); queue.Enqueue(next); }
            }
        return ReachesRoom(cave.Gate) && ReachesRoom(cave.Crossing) && ReachesRoom(cave.Basin) && ReachesRoom(cave.Cache) &&
            Reaches(cave.Mouths.LeftMouth) && Reaches(cave.Mouths.RightMouth);

        bool ReachesRoom(CaveRoom room) => seen.Any(p => Math.Abs(p.X - room.Floor.X) <= room.HalfWidth / 2 &&
            p.Y >= room.Floor.Y - room.Height / 2 && p.Y < room.Floor.Y);
        bool Reaches(Point mouth) => seen.Any(p => Math.Abs(p.X - mouth.X) <= 3 && p.Y >= mouth.Y - 5 && p.Y <= mouth.Y + 1);
    }

    private static ulong Fingerprint(Site site)
    {
        ulong hash = 14695981039346656037ul;
        foreach (var c in site.Footprint)
            for (int y = c.Top; y <= c.Bottom; y++)
            {
                Tile tile = Main.tile[c.X, y];
                ulong material = tile.HasTile ? (uint)tile.TileType + 1u : 0u;
                hash = unchecked((hash ^ (material | ((ulong)tile.WallType << 17) | ((ulong)tile.LiquidAmount << 33))) * 1099511628211ul);
            }
        return hash;
    }

    private static bool HasCompleteBrokenPortal(Point topLeft)
    {
        for (int x = 0; x < AncientDeepLightPortalShared.Width; x++)
            for (int y = 0; y < AncientDeepLightPortalShared.Height; y++)
                if (!AncientDeepLightPortalShared.TryGetTopLeft(topLeft.X + x, topLeft.Y + y,
                        AncientDeepLightPortalShared.BrokenTileType, out Point found) || found != topLeft)
                    return false;
        return true;
    }
}
