using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.WorldBuilding;
using Luxcinder.Content.World.FangCrimson;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private const int IslandClearance = 12;

    private sealed record SkyIsland(int Index, Rectangle Bounds, bool Isolated);
    private sealed record IslandMove(SkyIsland Island, Rectangle Destination, Chest[] Chests)
    {
        internal Point Offset => Destination.Location - Island.Bounds.Location;
    }

    private static List<SkyIsland> SurveySkyIslands()
    {
        var islands = new List<SkyIsland>();
        for (int i = 0; i < GenVars.numIslandHouses; i++)
        {
            var center = new Point(GenVars.floatingIslandHouseX[i], GenVars.floatingIslandHouseY[i]);
            if (!WorldGen.InWorld(center.X, center.Y, 10)) continue;
            var search = Rectangle.Intersect(new(center.X - 144, center.Y - 80, 289, 161),
                new(5, 5, Main.maxTilesX - 10, Main.maxTilesY - 10));
            Point? seed = null;
            for (int distance = 0; distance <= 24 && seed == null; distance++)
                for (int dy = -distance; dy <= distance && seed == null; dy++)
                {
                    int dx = distance - Math.Abs(dy);
                    var west = new Point(center.X - dx, center.Y + dy);
                    var east = new Point(center.X + dx, center.Y + dy);
                    if (search.Contains(west) && IsCloud(west)) seed = west;
                    else if (search.Contains(east) && IsCloud(east)) seed = east;
                }
            if (seed is not { } start)
            {
                islands.Add(new(i, search, false));
                continue;
            }

            var visited = new HashSet<Point>();
            var bounds = Trace(start, visited);
            // Vanilla creates detached pockets of cloud directly above each island and sky lake.
            var clouds = Rectangle.Intersect(new(bounds.Left - 16, bounds.Top - 50, bounds.Width + 32, 50 + bounds.Height), search);
            var inspectedClouds = new HashSet<Point>();
            foreach (Point p in SkyCells(clouds))
            {
                if (visited.Contains(p) || inspectedClouds.Contains(p) || !IsCloud(p)) continue;
                var pocket = new HashSet<Point>();
                var pocketBounds = Trace(p, pocket);
                inspectedClouds.UnionWith(pocket);
                if (!clouds.Contains(pocketBounds) || !pocket.All(q =>
                    (!Main.tile[q.X, q.Y].HasTile || IsCloud(q)) &&
                    Main.tile[q.X, q.Y].WallType is WallID.None or WallID.Cloud))
                    continue;
                bounds = Rectangle.Union(bounds, pocketBounds);
                visited.UnionWith(pocket);
            }

            var perimeter = bounds;
            perimeter.Inflate(3, 3);
            // Leave islands that touch larger structures or whose outline cannot be isolated in place.
            bool isolated = search.Contains(perimeter) && SkyCells(perimeter).All(p =>
                !OccupiedSkyTile(Main.tile[p.X, p.Y]) || visited.Contains(p));
            islands.Add(new(i, isolated ? bounds : Rectangle.Intersect(perimeter, search), isolated));

            Rectangle Trace(Point origin, HashSet<Point> cells)
            {
                var pending = new Queue<Point>();
                cells.Add(origin);
                pending.Enqueue(origin);
                int left = origin.X, right = origin.X, top = origin.Y, bottom = origin.Y;
                while (pending.TryDequeue(out Point p))
                {
                    left = Math.Min(left, p.X);
                    right = Math.Max(right, p.X);
                    top = Math.Min(top, p.Y);
                    bottom = Math.Max(bottom, p.Y);
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            var neighbor = new Point(p.X + dx, p.Y + dy);
                            if (search.Contains(neighbor) && OccupiedSkyTile(Main.tile[neighbor.X, neighbor.Y]) && cells.Add(neighbor))
                                pending.Enqueue(neighbor);
                        }
                }
                return new Rectangle(left, top, right - left + 1, bottom - top + 1);
            }
        }
        return islands;
    }

    private static bool IsCloud(Point p)
    {
        Tile tile = Main.tile[p.X, p.Y];
        return tile.HasTile && tile.TileType is TileID.Cloud or TileID.RainCloud or TileID.SnowCloud;
    }

    private static bool OccupiedSkyTile(Tile tile) => tile.HasTile || tile.WallType != WallID.None ||
        tile.LiquidAmount != 0 || tile.RedWire || tile.BlueWire || tile.GreenWire || tile.YellowWire || tile.HasActuator;

    private static bool HasSkyObjects(Rectangle area) =>
        TileEntity.ByPosition.Keys.Any(p => area.Contains(p.X, p.Y)) ||
        Main.sign.Any(s => s != null && area.Contains(s.x, s.y)) ||
        Main.npc.Any(n => n != null && n.active && n.townNPC && !n.homeless && area.Contains(n.homeTileX, n.homeTileY));

    private static IEnumerable<Point> SkyCells(Rectangle area)
    {
        for (int x = area.Left; x < area.Right; x++)
            for (int y = area.Top; y < area.Bottom; y++)
                yield return new Point(x, y);
    }

    private static bool TryPlanIslandMoves(PlacementSurvey survey, OlympusRangeRegion region, Column[] footprint,
        out List<IslandMove> moves)
    {
        moves = new();
        foreach (var island in survey.MovableIslands)
        {
            if (!footprint.Any(c => c.Area.Intersects(island.Bounds))) continue;
            if (GetWorldGenExclusions(island.Bounds).Length > 0 ||
                !GenVars.structures.CanPlace(island.Bounds, survey.ValidTiles) || HasSkyObjects(island.Bounds))
                return false;
            var chests = Main.chest.Where(c => c != null && ChestBounds(c).Intersects(island.Bounds)).ToArray();
            if (chests.Any(c => !island.Bounds.Contains(ChestBounds(c)))) return false;
            Rectangle? destination = FindIslandDestination(survey, region, island.Bounds, moves);
            if (destination == null) return false;
            moves.Add(new(island, destination.Value, chests));
        }
        return true;
    }

    private static Rectangle ChestBounds(Chest chest) => new(chest.x, chest.y, 2, 2);

    private static Rectangle? FindIslandDestination(PlacementSurvey survey, OlympusRangeRegion region, Rectangle source,
        List<IslandMove> moves)
    {
        foreach (int dy in new[] { 0, -24, -48, 24, -72, 48 })
        {
            int top = source.Top + dy;
            if (top < IslandClearance + 10 || top + source.Height + IslandClearance >= survey.Limit) continue;
            // Scan each column once at this height, then compare every window with sufficient clearance.
            int clear = 0;
            var columns = new List<int>();
            for (int x = survey.West; x <= survey.East; x++)
            {
                if (x >= region.StartX && x <= region.EndX ||
                    survey.Ground[x] < top + source.Height + IslandClearance + 20 ||
                    !survey.Clear(x, top - IslandClearance, top + source.Height + IslandClearance - 1, out _) ||
                    !IsEmptyColumn(x, top - IslandClearance, top + source.Height + IslandClearance))
                {
                    clear = 0;
                    continue;
                }
                if (++clear >= source.Width + 2 * IslandClearance)
                    columns.Add(x - source.Width - IslandClearance + 1);
            }
            foreach (int left in columns.OrderBy(x => Math.Abs(x - source.Left)))
            {
                var target = new Rectangle(left, top, source.Width, source.Height);
                var margin = target;
                margin.Inflate(IslandClearance, IslandClearance);
                if (moves.Any(m => margin.Intersects(m.Destination)) ||
                    GetWorldGenExclusions(margin).Length > 0 || !GenVars.structures.CanPlace(margin, survey.ValidTiles) ||
                    HasSkyObjects(margin) || Main.chest.Any(c => c != null && ChestBounds(c).Intersects(margin)))
                    continue;
                return target;
            }
        }
        return null;

        static bool IsEmptyColumn(int x, int top, int bottom)
        {
            for (int y = top; y < bottom; y++)
            {
                Tile tile = Main.tile[x, y];
                if (OccupiedSkyTile(tile) || tile.Get<LiquidData>().CheckingLiquid) return false;
            }
            return true;
        }
    }

    private sealed class IslandTransfer(IslandMove move)
    {
        private readonly FangArenaTileSnapshot[] source = Snapshot(move.Island.Bounds);
        private readonly FangArenaTileSnapshot[] destination = Snapshot(move.Destination);
        private readonly Point[] chestPositions = move.Chests.Select(c => new Point(c.x, c.y)).ToArray();
        private readonly Point anchor = new(GenVars.floatingIslandHouseX[move.Island.Index], GenVars.floatingIslandHouseY[move.Island.Index]);

        internal void Apply()
        {
            Restore(move.Destination, source);
            foreach (Point p in SkyCells(move.Island.Bounds))
                FangArenaTileSnapshot.ClearNativeData(Main.tile[p.X, p.Y]);
            SetPositions(move.Offset);
        }

        internal void Rollback()
        {
            Restore(move.Island.Bounds, source);
            Restore(move.Destination, destination);
            SetPositions(Point.Zero);
        }

        private void SetPositions(Point offset)
        {
            for (int i = 0; i < move.Chests.Length; i++)
            {
                move.Chests[i].x = chestPositions[i].X + offset.X;
                move.Chests[i].y = chestPositions[i].Y + offset.Y;
            }
            GenVars.floatingIslandHouseX[move.Island.Index] = anchor.X + offset.X;
            GenVars.floatingIslandHouseY[move.Island.Index] = anchor.Y + offset.Y;
        }

        private static FangArenaTileSnapshot[] Snapshot(Rectangle area) =>
            SkyCells(area).Select(p => new FangArenaTileSnapshot(Main.tile[p.X, p.Y])).ToArray();

        private static void Restore(Rectangle area, FangArenaTileSnapshot[] tiles)
        {
            int i = 0;
            foreach (Point p in SkyCells(area))
                tiles[i++].Restore(Main.tile[p.X, p.Y]);
        }
    }
}
