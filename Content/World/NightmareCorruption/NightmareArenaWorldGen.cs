using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.NightmareCorruption;

internal static class NightmareArenaWorldGen
{
    internal static string LastFailureSummary { get; private set; } = "";
    private static string _rejection;
    private static readonly Dictionary<Point, Tile> ReservedTiles = new();
    internal static bool TryGenerate(out NightmareArenaLayout layout, out NightmareArenaPlacement placement)
    {
        layout = null;
        placement = default;
        LastFailureSummary = "";
        ReservedTiles.Clear();
        if (WorldGen.crimson)
            return false;
        List<(Point mouth, int score)> natural = FindEntrances(requireRockRoof: true);
        int seed = WorldGen.genRand.Next();
        bool[] validTiles = new bool[Main.tileSolid.Length];
        Array.Fill(validTiles, true);
        Dictionary<string, int> failures = new();
        if (TryReserve(natural, seed, validTiles, failures, out layout, out placement))
            return true;

        // Keep the same cave and protection rules. A natural opening in the corruption floor
        // can lead into it when all enclosed lateral caves overlap vanilla landmarks.
        List<(Point mouth, int score)> openings = FindEntrances(requireRockRoof: false);
        if (TryReserve(openings, seed, validTiles, failures, out layout, out placement))
            return true;

        List<string> summary = new();
        foreach (var reason in failures)
            summary.Add($"{reason.Key}={reason.Value}");
        LastFailureSummary = summary.Count > 0 ? string.Join("; ", summary) : "No open corruption approach was found.";
        return false;
    }

    private static bool TryReserve(List<(Point mouth, int score)> candidates, int seed, bool[] validTiles,
        Dictionary<string, int> failures, out NightmareArenaLayout layout, out NightmareArenaPlacement placement)
    {
        if (candidates.Count != 0)
        {
            foreach (int depth in new[] { 0, 24, 48, 72, 96 })
            {
                var candidateLayout = new NightmareArenaLayout(seed, depth);
                foreach (var candidate in candidates)
                {
                    bool preferred = candidate.mouth.X < Main.maxTilesX / 2;
                    for (int attempt = 0; attempt < 2; attempt++)
                    {
                        var site = new NightmareArenaPlacement(candidate.mouth, attempt == 0 ? preferred : !preferred);
                        if (!CanPlace(candidateLayout, site, validTiles))
                        {
                            string reason = $"depth {depth}: {_rejection}";
                            failures[reason] = failures.TryGetValue(reason, out int count) ? count + 1 : 1;
                            continue;
                        }
                        ReserveTiles(candidateLayout, site);
                        GenVars.structures.AddProtectedStructure(site.World(candidateLayout.ChangedBounds), 8);
                        layout = candidateLayout;
                        placement = site;
                        return true;
                    }
                }
            }
        }
        layout = null;
        placement = default;
        return false;
    }

    private static List<(Point mouth, int score)> FindEntrances(bool requireRockRoof)
    {
        List<(Point mouth, int score)> result = new();
        HashSet<Point> buckets = new();
        // worldSurface is a global layer boundary; vanilla corruption's lateral caves can be above it.
        int top = Math.Max(60, (int)Main.worldSurface - 240);
        int bottom = Math.Min((int)Main.rockLayer + 140, Main.UnderworldLayer - 210);
        for (int x = 180; x < Main.maxTilesX - 180; x += 6)
            for (int y = top; y < bottom; y += 4)
            {
                int floor = 0;
                for (int dy = 3; dy <= 11; dy++)
                    if (IsCorruption(Main.tile[x, y + dy]))
                    {
                        floor = y + dy;
                        break;
                    }
                if (floor == 0 || !ClearBox(x - 3, y - 3, 7, 6) || HasRockRoof(x, y) != requireRockRoof)
                    continue;
                int corrupt = 0;
                for (int dx = -6; dx <= 6; dx++)
                    if (IsCorruption(Main.tile[x + dx, floor]))
                        corrupt++;
                if (corrupt < 4)
                    continue;
                int left = AirSpan(x, y, -1), right = AirSpan(x, y, 1);
                if (Math.Min(left, right) < 5 || left + right < 24)
                    continue;
                Point bucket = new(x / 8, y / 8);
                if (!buckets.Add(bucket))
                    continue;
                int score = left + right + corrupt * 3 - Math.Abs(y - ((int)Main.worldSurface + 70)) / 8;
                result.Add((new Point(x, y), score));
            }
        result.Sort((a, b) => b.score.CompareTo(a.score));
        if (result.Count > 160)
            result.RemoveRange(160, result.Count - 160);
        return result;
    }

    private static bool ClearBox(int x, int y, int w, int h)
    {
        for (int i = x; i < x + w; i++)
            for (int j = y; j < y + h; j++)
            {
                Tile tile = Main.tile[i, j];
                if (tile.LiquidAmount > 0 || tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType])
                    return false;
            }
        return true;
    }

    private static int AirSpan(int x, int y, int direction)
    {
        int length = 0;
        for (int d = 1; d <= 32; d++)
        {
            if (!ClearBox(x + direction * d, y - 2, 1, 4))
                break;
            length++;
        }
        return length;
    }

    private static bool HasRockRoof(int x, int y)
    {
        int thickness = 0;
        for (int dy = 4; dy <= 48 && y - dy >= 10; dy++)
        {
            Tile roof = Main.tile[x, y - dy];
            thickness = roof.HasTile && Main.tileSolid[roof.TileType] && !Main.tileSolidTop[roof.TileType] ? thickness + 1 : 0;
            if (thickness >= 4)
                return true;
        }
        return false;
    }

    private static bool IsCorruption(Tile tile) => tile.HasTile &&
        (tile.TileType == TileID.Ebonstone || tile.TileType == TileID.CorruptGrass || tile.TileType == TileID.Ebonsand || tile.TileType == TileID.CorruptHardenedSand);

    private static bool CanPlace(NightmareArenaLayout layout, NightmareArenaPlacement site, bool[] validTiles)
    {
        Rectangle bounds = site.World(layout.ChangedBounds);
        if (bounds.Left < 100 || bounds.Right > Main.maxTilesX - 100 || bounds.Top < 40 || bounds.Bottom > Main.UnderworldLayer - 40)
            return Reject("world edge");
        for (int y = layout.ChangedBounds.Top; y < layout.ChangedBounds.Bottom; y++)
        {
            int x = layout.ChangedBounds.Left;
            while (x < layout.ChangedBounds.Right)
            {
                while (x < layout.ChangedBounds.Right && layout[x, y] == NightmareArenaCell.Keep)
                    x++;
                int start = x;
                while (x < layout.ChangedBounds.Right && layout[x, y] != NightmareArenaCell.Keep)
                    x++;
                if (x > start && !GenVars.structures.CanPlace(site.World(new Rectangle(start, y, x - start, 1)), validTiles, 8))
                    return Reject("reserved structure");
            }
        }
        for (int x = 0; x < NightmareArenaLayout.Width; x++)
            for (int y = 0; y < NightmareArenaLayout.Height; y++)
            {
                if (layout[x, y] == NightmareArenaCell.Keep)
                    continue;
                Point p = site.World(new Point(x, y));
                if (!ObjectFits(Main.tile[p.X, p.Y], layout[x, y], false))
                    return false;
            }
        if (HasCleanupOverlap(layout, site))
            return Reject("partial cleanup object");
        return true;
    }

    // Vanilla Tile Cleanup rebuilds multi-tile objects (altars, pots, orbs, crystals, chests)
    // around any single surviving part. A fragment kept on a Keep cell can therefore expand
    // into reserved mask cells later and make Finish reject the whole site.
    private static bool HasCleanupOverlap(NightmareArenaLayout layout, NightmareArenaPlacement site)
    {
        Rectangle changed = layout.ChangedBounds;
        int left = Math.Max(0, changed.Left - 2), right = Math.Min(NightmareArenaLayout.Width, changed.Right + 2);
        int top = Math.Max(0, changed.Top - 2), bottom = Math.Min(NightmareArenaLayout.Height, changed.Bottom + 2);
        for (int y = top; y < bottom; y++)
            for (int x = left; x < right; x++)
            {
                if (layout[x, y] != NightmareArenaCell.Keep)
                    continue;
                Point p = site.World(new Point(x, y));
                if (!WorldGen.InWorld(p.X, p.Y, 1) || !TryGetCleanupFootprint(Main.tile[p.X, p.Y], p, out Rectangle footprint))
                    continue;
                for (int fy = footprint.Top; fy < footprint.Bottom; fy++)
                    for (int fx = footprint.Left; fx < footprint.Right; fx++)
                    {
                        Point local = site.Local(new Point(fx, fy));
                        if (layout[local.X, local.Y] != NightmareArenaCell.Keep)
                            return true;
                    }
            }
        return false;
    }

    private static bool TryGetCleanupFootprint(Tile tile, Point p, out Rectangle footprint)
    {
        footprint = default;
        if (!tile.HasTile)
            return false;
        int type = tile.TileType;
        int col = tile.TileFrameX / 18;
        int row = tile.TileFrameY / 18;
        int width, height;
        if (type == TileID.DemonAltar)
        {
            col %= 3;
            width = 3;
            height = 2;
        }
        else if (type == TileID.Pots || type == TileID.Heart || type == TileID.ManaCrystal || type == TileID.ShadowOrbs)
        {
            col %= 2;
            row %= 2;
            width = 2;
            height = 2;
        }
        else if (type < TileID.Sets.BasicChest.Length && TileID.Sets.BasicChest[type])
        {
            col %= 2;
            width = 2;
            height = 2;
        }
        else
        {
            return false;
        }
        footprint = new Rectangle(p.X - col, p.Y - row, width, height);
        return true;
    }

    internal static bool Finish(NightmareArenaLayout layout, NightmareArenaPlacement site)
    {
        for (int x = 0; x < NightmareArenaLayout.Width; x++)
            for (int y = 0; y < NightmareArenaLayout.Height; y++)
            {
                if (layout[x, y] == NightmareArenaCell.Keep)
                    continue;
                Point p = site.World(new Point(x, y));
                // Vanilla trap placement ignores reservations and can use the temporary solid mask.
                // These traps did not exist when the site was accepted; remove them with the mask.
                if (IsNewTrap(p))
                    continue;
                if (!ObjectFits(Main.tile[p.X, p.Y], layout[x, y], true))
                {
                    LastFailureSummary = $"Finalization: {_rejection} at {p}, paint={Main.tile[p.X, p.Y].TileColor}";
                    RestoreReservation();
                    return false;
                }
            }
        WriteTiles(layout, site);
        BuildingStudioIntegrations.Apply("NightmareArena", new(site.Origin.X, site.Origin.Y, NightmareArenaLayout.Width, NightmareArenaLayout.Height), site.Mirrored);
        Rectangle cleanup = site.World(new Rectangle(0, 0, NightmareArenaLayout.Width, NightmareArenaLayout.Height));
        cleanup.Inflate(8, 8);
        NightmareArenaMaintenance.RemoveLihzahrdRemnants(cleanup);
        ReservedTiles.Clear();
        return true;
    }

    private static bool ObjectFits(Tile tile, NightmareArenaCell cell, bool placed)
    {
        if (tile.LiquidAmount > 0 && tile.LiquidType == LiquidID.Lava)
            return Reject("lava");
        if (!tile.HasTile)
            return true;
        int type = tile.TileType;
        if (placed && type == TileID.LihzahrdBrick && tile.TileColor == PaintID.ShadowPaint)
            return true;
        if (placed && (cell == NightmareArenaCell.Platform && type == TileID.Platforms || cell == NightmareArenaCell.Rope && type == TileID.Rope))
            return true;
        if (Main.tileDungeon[type] || type == TileID.LihzahrdBrick || type == TileID.ShadowOrbs || type == TileID.DemonAltar)
            return Reject($"landmark {type}");
        // Reject furniture, containers, traps, and unknown mod objects, not just chest centres.
        if (type >= TileID.Count)
            return Reject($"mod tile {type}");
        bool scenery = Main.tileCut[type] || TileID.Sets.BreakableWhenPlacing[type] || type == TileID.Pots ||
            type == TileID.Torches || type == TileID.WaterDrip || type == TileID.LavaDrip || type == TileID.HoneyDrip;
        if (Main.tileFrameImportant[type] && !scenery)
            return Reject($"object {type}");
        return true;
    }

    private static bool Reject(string reason) { _rejection = reason; return false; }

    private static bool IsNewTrap(Point p)
    {
        Tile tile = Main.tile[p.X, p.Y];
        if (!tile.HasTile || !ReservedTiles.TryGetValue(p, out Tile before))
            return false;
        int type = tile.TileType;
        return (type == TileID.Traps || type == TileID.PressurePlates || type == TileID.Boulder) && (!before.HasTile || before.TileType != type);
    }

    private static void ReserveTiles(NightmareArenaLayout layout, NightmareArenaPlacement site)
    {
        // A solid temporary mask prevents later vanilla passes from putting furniture in the future cave.
        for (int x = 0; x < NightmareArenaLayout.Width; x++)
            for (int y = 0; y < NightmareArenaLayout.Height; y++)
            {
                if (layout[x, y] == NightmareArenaCell.Keep)
                    continue;
                Point p = site.World(new Point(x, y));
                Tile tile = Main.tile[p.X, p.Y];
                Tile saved = new Tile();
                saved.CopyFrom(tile);
                ReservedTiles.Add(p, saved);
                tile.ClearEverything();
                tile.HasTile = true;
                tile.TileType = TileID.LihzahrdBrick;
                tile.TileColor = PaintID.ShadowPaint;
            }
    }

    private static void RestoreReservation()
    {
        foreach (var pair in ReservedTiles)
        {
            Tile tile = Main.tile[pair.Key.X, pair.Key.Y];
            if (tile.HasTile && tile.TileType == TileID.LihzahrdBrick && tile.TileColor == PaintID.ShadowPaint)
                tile.CopyFrom(pair.Value);
        }
        ReservedTiles.Clear();
    }

    private static void WriteTiles(NightmareArenaLayout layout, NightmareArenaPlacement site)
    {
        for (int x = 0; x < NightmareArenaLayout.Width; x++)
            for (int y = 0; y < NightmareArenaLayout.Height; y++)
            {
                NightmareArenaCell cell = layout[x, y];
                if (cell == NightmareArenaCell.Keep)
                    continue;
                Point p = site.World(new Point(x, y));
                Tile tile = Main.tile[p.X, p.Y];
                tile.ClearEverything();
                if (y >= 62)
                {
                    NightmareArenaWall wall = layout.WallAt(x, y);
                    tile.WallType = wall == NightmareArenaWall.Membrane ? WallID.CorruptHardenedSand : wall == NightmareArenaWall.Mottled ? WallID.Cave2Unsafe : WallID.EbonstoneUnsafe;
                    tile.WallColor = wall == NightmareArenaWall.Root ? PaintID.ShadowPaint : PaintID.DeepPurplePaint;
                }
                if (cell == NightmareArenaCell.Rock)
                {
                    tile.HasTile = true;
                    tile.TileType = TileID.Ebonstone;
                    // Coherent outer patches avoid salt-and-pepper noise in the rock border.
                    if (layout.DepthAt(x, y) > 5 && layout.Noise(x / 7f, y / 7f) > .4f)
                        tile.TileType = TileID.Stone;
                    tile.TileColor = layout.DepthAt(x, y) <= 3 ? PaintID.DeepPurplePaint : (byte)0;
                    if (layout.IsRampSlope(x, y))
                        tile.Slope = site.Mirrored ? SlopeType.SlopeDownLeft : SlopeType.SlopeDownRight;
                }
                else if (cell == NightmareArenaCell.Platform)
                {
                    tile.HasTile = true;
                    tile.TileType = TileID.Platforms;
                    tile.TileFrameY = 3 * 18; // Vanilla Ebonwood platform style.
                    tile.TileColor = PaintID.DeepPurplePaint;
                }
                else if (cell == NightmareArenaCell.Rope)
                {
                    tile.HasTile = true;
                    tile.TileType = TileID.Rope;
                    tile.TileColor = PaintID.BrownPaint;
                }
            }
        for (int x = 0; x < NightmareArenaLayout.Width; x++)
            for (int y = 0; y < NightmareArenaLayout.Height; y++)
            {
                if (layout[x, y] == NightmareArenaCell.Keep)
                    continue;
                Point p = site.World(new Point(x, y));
                WorldGen.SquareTileFrame(p.X, p.Y, true);
                WorldGen.SquareWallFrame(p.X, p.Y, true);
            }
    }
}