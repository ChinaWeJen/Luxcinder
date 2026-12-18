using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.FangCrimson;

/// <summary>Reserve after evil terrain/altars, excavate last, and never overwrite landmarks.</summary>
internal sealed class FangArenaWorldGen
{
    private readonly Dictionary<Point, FangArenaTileSnapshot> reservedTiles = new();
    internal string LastFailureSummary { get; private set; } = "";

    internal bool TryReserve(out FangArenaLayout layout, out FangArenaPlacement placement)
        => TryPlace(reserve: true, out layout, out placement);

    internal bool TryBuildLate(out FangArenaLayout layout, out FangArenaPlacement placement)
        => TryPlace(reserve: false, out layout, out placement);

    private bool TryPlace(bool reserve, out FangArenaLayout layout, out FangArenaPlacement placement)
    {
        layout = null;
        placement = default;
        LastFailureSummary = "";
        if (!WorldGen.crimson) return false;
        var candidates = FindEntrances();
        if (candidates.Count == 0)
        { LastFailureSummary = "No dry crimson cave with a rock roof was found."; return false; }
        int seed = WorldGen.genRand.Next();
        bool[] validTiles = new bool[Main.tileSolid.Length];
        Array.Fill(validTiles, true);
        Dictionary<string, int> rejected = new();
        foreach (int depth in new[] { 0, 24, 48, 72 })
        foreach (int lateral in new[] { 0, 32, 64 })
        {
            var plan = new FangArenaLayout(seed, depth, lateral);
            foreach (Point mouth in candidates)
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    bool outward = mouth.X < Main.maxTilesX / 2;
                    var site = new FangArenaPlacement(mouth, attempt == 0 ? outward : !outward);
                    if (!CanPlace(plan, site, validTiles, out string reason))
                    { rejected[reason] = rejected.TryGetValue(reason, out int count) ? count + 1 : 1; continue; }
                    if (reserve)
                        Reserve(plan, site);
                    else
                        Build(plan, site);
                    GenVars.structures.AddProtectedStructure(site.World(plan.ChangedBounds), 8);
                    layout = plan;
                    placement = site;
                    return true;
                }
        }
        List<string> failures = new();
        foreach (var pair in rejected) failures.Add($"{pair.Key}={pair.Value}");
        LastFailureSummary = string.Join("; ", failures);
        return false;
    }

    internal static List<Point> FindEntrances()
    {
        List<(Point p, int score)> found = new();
        HashSet<Point> buckets = new();
        int top = Math.Max(60, (int)Main.worldSurface - 180);
        int bottom = Math.Min((int)Main.rockLayer + 160, Main.UnderworldLayer - 360);
        for (int x = 180; x < Main.maxTilesX - 180; x += 6)
            for (int y = top; y < bottom; y += 4)
            {
                if (!DrySpace(x, y)) continue;
                bool roof = false;
                int thickness = 0;
                for (int dy = 4; dy <= 36; dy++)
                {
                    Tile t = Main.tile[x, y - dy];
                    thickness = t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType] ? thickness + 1 : 0;
                    if (thickness >= 4) { roof = true; break; }
                }
                if (!roof) continue;
                int floor = 0;
                // The mouth can be high on a chamber wall, above its altar-lined floor.
                for (int dy = 7; dy <= 36; dy++)
                {
                    Tile t = Main.tile[x, y + dy];
                    if (t.HasTile && (t.TileType == TileID.Crimstone || t.TileType == TileID.CrimsonGrass))
                    { floor = y + dy; break; }
                }
                if (floor == 0) continue;
                Point mouth = RefineEntrance(new Point(x, y));
                int crimson = CrimsonFloorWidth(mouth.X, FindCrimsonFloor(mouth.X, mouth.Y));
                if (crimson < 5 || !buckets.Add(new Point(mouth.X / 8, mouth.Y / 8))) continue;
                found.Add((mouth, crimson * 4 - Math.Abs(mouth.Y - ((int)Main.worldSurface + 75)) / 8));
            }
        found.Sort((a, b) => b.score.CompareTo(a.score));
        List<Point> result = new();
        for (int i = 0; i < Math.Min(320, found.Count); i++) result.Add(found[i].p);
        return result;
    }

    private static Point RefineEntrance(Point coarse)
    {
        Point best = coarse;
        int bestScore = int.MinValue;
        for (int dx = -3; dx <= 3; dx++)
            for (int dy = -2; dy <= 2; dy++)
            {
                int x = coarse.X + dx, y = coarse.Y + dy;
                if (x < 8 || x >= Main.maxTilesX - 8 || y < 12 || y >= Main.maxTilesY - 12 || !DrySpace(x, y)) continue;
                int floor = FindCrimsonFloor(x, y);
                if (floor == 0) continue;
                int score = CrimsonFloorWidth(x, floor) * 16 - Math.Abs(dx) - Math.Abs(dy);
                if (score > bestScore) { bestScore = score; best = new Point(x, y); }
            }
        return best;
    }

    private static int FindCrimsonFloor(int x, int y)
    {
        for (int dy = 7; dy <= 36; dy++)
        {
            Tile t = Main.tile[x, y + dy];
            if (t.HasTile && (t.TileType == TileID.Crimstone || t.TileType == TileID.CrimsonGrass)) return y + dy;
        }
        return 0;
    }

    private static int CrimsonFloorWidth(int x, int floor)
    {
        if (floor == 0) return 0;
        int width = 0;
        for (int dx = -6; dx <= 6; dx++)
        {
            Tile t = Main.tile[x + dx, floor];
            if (t.HasTile && (t.TileType == TileID.Crimstone || t.TileType == TileID.CrimsonGrass)) width++;
        }
        return width;
    }

    private static bool DrySpace(int x, int y)
    {
        for (int dx = -4; dx <= 4; dx++)
            for (int dy = -6; dy <= 6; dy++)
            {
                Tile t = Main.tile[x + dx, y + dy];
                if (t.LiquidAmount > 0 || t.HasTile && (Main.tileFrameImportant[t.TileType] || Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType])) return false;
            }
        return true;
    }

    internal static bool CanPlace(FangArenaLayout layout, FangArenaPlacement site, bool[] validTiles, out string reason)
    {
        Rectangle bounds = site.World(layout.ChangedBounds);
        reason = "world edge";
        if (bounds.Left < 100 || bounds.Right > Main.maxTilesX - 100 || bounds.Top < 40 || bounds.Bottom > Main.UnderworldLayer - 40) return false;
        reason = "reserved structure";
        for (int y = bounds.Top; y < bounds.Bottom; y++)
        {
            int localY = y - site.Origin.Y, x = layout.ChangedBounds.Left;
            while (x < layout.ChangedBounds.Right)
            {
                while (x < layout.ChangedBounds.Right && layout[x, localY] == FangArenaCell.Keep) x++;
                int start = x;
                while (x < layout.ChangedBounds.Right && layout[x, localY] != FangArenaCell.Keep) x++;
                if (x > start && !GenVars.structures.CanPlace(site.World(new Rectangle(start, localY, x - start, 1)), validTiles, 8)) return false;
            }
        }
        for (int x = layout.ChangedBounds.Left; x < layout.ChangedBounds.Right; x++)
            for (int y = layout.ChangedBounds.Top; y < layout.ChangedBounds.Bottom; y++)
            {
                if (layout[x, y] == FangArenaCell.Keep) continue;
                Point p = site.World(new Point(x, y));
                if (!ObjectFits(Main.tile[p.X, p.Y], out reason)) return false;
            }
        reason = "";
        return true;
    }

    private static bool ObjectFits(Tile tile, out string reason)
    {
        reason = "lava";
        if (tile.LiquidAmount > 0 && tile.LiquidType == LiquidID.Lava) return false;
        reason = "";
        if (!tile.HasTile) return true;
        int type = tile.TileType;
        reason = $"landmark {type}";
        if (Main.tileDungeon[type] || type == TileID.LihzahrdBrick || type == TileID.ShadowOrbs || type == TileID.DemonAltar) return false;
        reason = $"mod tile {type}";
        if (type >= TileID.Count) return false;
        bool scenery = Main.tileCut[type] || TileID.Sets.BreakableWhenPlacing[type] || type == TileID.Pots || type == TileID.Torches ||
            type == TileID.WaterDrip || type == TileID.LavaDrip || type == TileID.HoneyDrip;
        reason = $"object {type}";
        if (Main.tileFrameImportant[type] && !scenery) return false;
        reason = "";
        return true;
    }

    private void Reserve(FangArenaLayout layout, FangArenaPlacement site)
    {
        for (int x = layout.ChangedBounds.Left; x < layout.ChangedBounds.Right; x++)
            for (int y = layout.ChangedBounds.Top; y < layout.ChangedBounds.Bottom; y++)
            {
                if (layout[x, y] == FangArenaCell.Keep) continue;
                Point p = site.World(new Point(x, y));
                Tile tile = Main.tile[p.X, p.Y];
                reservedTiles.Add(p, new FangArenaTileSnapshot(tile));
                FangArenaTileSnapshot.ClearNativeData(tile);
                tile.HasTile = true; tile.TileType = TileID.LihzahrdBrick; tile.TileColor = PaintID.ShadowPaint;
            }
    }

    private static bool IsMask(Tile tile) => tile.HasTile && tile.TileType == TileID.LihzahrdBrick && tile.TileColor == PaintID.ShadowPaint;

    internal bool Finish(FangArenaLayout layout, FangArenaPlacement site)
    {
        foreach (var pair in reservedTiles)
        {
            Tile tile = Main.tile[pair.Key.X, pair.Key.Y];
            bool newTrap = tile.HasTile && (tile.TileType == TileID.Traps || tile.TileType == TileID.PressurePlates || tile.TileType == TileID.Boulder)
                && (!pair.Value.HasTile || pair.Value.TileType != tile.TileType);
            if (IsMask(tile) || newTrap || ObjectFits(tile, out _)) continue;
            ObjectFits(tile, out string reason);
            LastFailureSummary = $"Finalization: {reason} at {pair.Key}";
            foreach (var restore in reservedTiles)
            {
                Tile current = Main.tile[restore.Key.X, restore.Key.Y];
                if (IsMask(current)) restore.Value.Restore(current);
            }
            reservedTiles.Clear();
            return false;
        }
        Build(layout, site);
        reservedTiles.Clear();
        return true;
    }

    private static void Build(FangArenaLayout layout, FangArenaPlacement site)
    {
        WriteTiles(layout, site);
        BuildingStudioIntegrations.Apply("FangArena",
            new(site.Origin.X, site.Origin.Y, FangArenaLayout.Width, FangArenaLayout.Height), site.Mirrored);
    }

    internal static void WriteTiles(FangArenaLayout layout, FangArenaPlacement site)
    {
        for (int x = layout.ChangedBounds.Left; x < layout.ChangedBounds.Right; x++)
            for (int y = layout.ChangedBounds.Top; y < layout.ChangedBounds.Bottom; y++)
            {
                FangArenaCell cell = layout[x, y];
                if (cell == FangArenaCell.Keep) continue;
                Point p = site.World(new Point(x, y));
                Tile tile = Main.tile[p.X, p.Y];
                tile.ClearEverything();
                FangArenaWall wall = layout.WallAt(x, y);
                if (y >= FangArenaLayout.Mouth.Y + 5)
                {
                    tile.WallType = wall switch {
                        FangArenaWall.Mottled => WallID.CrimsonUnsafe3,
                        FangArenaWall.Vein or FangArenaWall.Cocoon => WallID.Flesh,
                        FangArenaWall.Silk => WallID.Spider,
                        _ => WallID.CrimstoneUnsafe
                    };
                    tile.WallColor = wall switch {
                        FangArenaWall.Silk => PaintID.BrownPaint,
                        FangArenaWall.Vein or FangArenaWall.Cocoon => PaintID.DeepRedPaint,
                        _ => 0
                    };
                }
                if (cell == FangArenaCell.Water)
                {
                    tile.LiquidType = LiquidID.Water;
                    tile.LiquidAmount = byte.MaxValue;
                    continue;
                }
                if (cell == FangArenaCell.Air) continue;
                tile.HasTile = true;
                tile.TileType = cell switch {
                    FangArenaCell.Platform or FangArenaCell.StairPlatform => TileID.Platforms,
                    FangArenaCell.Web => TileID.Cobweb,
                    _ => wall == FangArenaWall.Vein ? TileID.FleshBlock : TileID.Crimstone
                };
                if (FangArenaLayout.IsPlatform(cell))
                {
                    tile.TileFrameY = 5 * 18; // Shadewood.
                    tile.TileColor = PaintID.DeepRedPaint;
                }
                else if (cell == FangArenaCell.Rock && wall == FangArenaWall.Vein) tile.TileColor = PaintID.DeepRedPaint;
            }
        // Framing reads neighbours, so perform it only after the whole blueprint has been written.
        for (int x = layout.ChangedBounds.Left; x < layout.ChangedBounds.Right; x++)
            for (int y = layout.ChangedBounds.Top; y < layout.ChangedBounds.Bottom; y++)
            {
                if (layout[x, y] == FangArenaCell.Keep) continue;
                Point p = site.World(new Point(x, y));
                WorldGen.SquareTileFrame(p.X, p.Y, true);
                WorldGen.SquareWallFrame(p.X, p.Y, true);
            }
    }
}
