using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using Luxcinder.Common.Systems;
using Luxcinder.Content.World.FangCrimson;

int checks = 0;
void Check(bool value, string name) { if (!value) throw new Exception(name); checks++; }
bool Fits(FangArenaLayout layout, Point p)
{
    for (int dx = -1; dx <= 1; dx++)
        for (int dy = -3; dy <= 0; dy++)
            if (!FangArenaLayout.Passable(layout[p.X + dx, p.Y + dy])) return false;
    return true;
}
bool Connected(FangArenaLayout l, Point from, Point to)
{
    Queue<Point> q = new(); q.Enqueue(from);
    HashSet<Point> seen = new() { from };
    Point[] directions = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };
    while (q.Count > 0)
    {
        Point p = q.Dequeue();
        if (p == to) return true;
        foreach (Point d in directions)
        {
            Point n = p + d;
            if (Fits(l, n) && seen.Add(n)) q.Enqueue(n);
        }
    }
    return false;
}

void CheckPlatform(FangArenaLayout layout, int x, int y, int width)
{
    int first = x + layout.LateralOffset;
    int row = y + layout.DepthOffset;
    int[] gaps = Enumerable.Range(first, width).Where(i => layout[i, row] == FangArenaCell.Air).ToArray();
    Check(gaps.Length is >= 1 and <= 3 && gaps[^1] - gaps[0] + 1 == gaps.Length,
        $"Expected one small gap in platform at {x},{y}");
    Check(layout[first, row] == FangArenaCell.Platform && layout[first + width - 1, row] == FangArenaCell.Platform,
        $"Platform span shortened at {x},{y}");
}

for (int seed = 0; seed < 16; seed++)
    foreach (int depth in new[] { 0, 24, 48, 72 })
    foreach (int lateral in new[] { 0, 32, 64 })
    {
        FangArenaLayout l = new(seed, depth, lateral);
        Check(l.ChamberBounds.Width == 144 && l.ChamberBounds.Height == 224, "Chamber dimensions changed");
        Check(Connected(l, FangArenaLayout.Mouth, new Point(132 + lateral, 311 + depth)), "Player-sized entrance route is disconnected");
        Check(Connected(l, new Point(132 + lateral, 311 + depth), FangArenaLayout.Mouth), "Return route is disconnected");
        for (int x = FangArenaLayout.CombatLane.Left; x < FangArenaLayout.CombatLane.Right; x++)
            for (int y = FangArenaLayout.CombatLane.Top; y < FangArenaLayout.CombatLane.Bottom; y++)
                Check(l[x + lateral, y + depth] is FangArenaCell.Air or FangArenaCell.StairPlatform ||
                    y == 130 && l[x + lateral, y + depth] == FangArenaCell.Platform, "Combat lane contains solid terrain or water");
        Check(l.Platforms.All(p => l.ChamberBounds.Contains(p)), "Platform placed in the entrance passage");
        Check(l.ChangedBounds.Contains(l.ChamberBounds), "Structure bounds do not cover the chamber");
        int surface = FangArenaLayout.PoolSurfaceY + depth;
        int poolWidth = 0, poolBottomWidth = 0;
        for (int x = l.ChangedBounds.Left; x < l.ChangedBounds.Right; x++)
        {
            if (l[x, surface] == FangArenaCell.Water)
            {
                poolWidth++;
                Check(l[x, surface - 1] == FangArenaCell.Air, "Water surface is obstructed");
            }
            if (l[x, surface + 28] == FangArenaCell.Water) poolBottomWidth++;
            for (int y = surface; y < l.ChangedBounds.Bottom; y++)
                if (l[x, y] == FangArenaCell.Water)
                    Check(l[x - 1, y] != FangArenaCell.Keep && l[x + 1, y] != FangArenaCell.Keep &&
                        l[x, y + 1] != FangArenaCell.Keep, "Water basin opens into untouched terrain");
        }
        Check(poolWidth > 40 && poolBottomWidth is > 0 and < 15, "Water basin does not taper to a narrow bottom");
        Check(l[132 + lateral, 170 + depth] == FangArenaCell.StairPlatform, "Missing upper sloped stair");
        CheckPlatform(l, 76, FangArenaLayout.RunwayY, 112);
        CheckPlatform(l, 83, 318, 18);
        CheckPlatform(l, 163, 318, 18);
        CheckPlatform(l, 78, 120, 23);
        CheckPlatform(l, 105, 130, 23);
        CheckPlatform(l, 132, 130, 23);
        CheckPlatform(l, 159, 120, 23);
        Rectangle web = l.CanopyWebBounds;
        for (int y = web.Top; y < web.Bottom; y++)
            for (int x = web.Left; x < web.Right; x++)
                Check(l[x, y] == FangArenaCell.Air && l.WallAt(x, y) == FangArenaWall.Stone,
                    "Canopy web pocket is blocked by foreground or background decoration");
        for (int y = 126, i = 0; y < FangArenaLayout.RunwayY; y += 6, i++)
        {
            int left = 76 + i % 2 * 3;
            if (y == 132)
            {
                // At the entry deck the left spans overlap and the cave wall can trim the edge.
                int start = Enumerable.Range(70, 23).First(x => l[x + lateral, y + depth] == FangArenaCell.Platform);
                CheckPlatform(l, start, y, 93 - start);
            }
            else
                CheckPlatform(l, left, y, 14);
            CheckPlatform(l, 174 - i % 2 * 3, y - 3, 14);
        }
        CheckPlatform(l, 171, FangArenaLayout.RunwayY - 3, 14);
        for (int x = l.EntranceFloor.Left; x < l.EntranceFloor.Right; x++)
            Check(l[x, l.EntranceFloor.Y] == FangArenaCell.Rock && l[x, l.EntranceFloor.Y - 1] == FangArenaCell.Air, "Entrance rock ledge is interrupted");
        foreach (bool mirror in new[] { false, true })
        {
            var p = new FangArenaPlacement(new Point(800, 173), mirror);
            Check(p.World(FangArenaLayout.Mouth) == new Point(800, 173), "Mirror detached entrance");
            Check(p.World(l.ChamberBounds).Contains(p.World(l.BossAnchor)), "Mirror detached boss");
            Point knot = FangArenaLayout.Knot + new Point(lateral, depth);
            Vector2 expected = p.World(knot).ToVector2() * 16f + new Vector2(8f);
            Check(FangArenaSystem.KnotPosition(p.World(l.ChamberBounds), mirror, FangArenaLayout.Knot) == expected, "Knot mirror/depth/lateral mapping detached from the chamber");
        }
        Point handhold = new(92 + lateral, 143 + depth);
        Check(Connected(l, FangArenaLayout.Mouth, handhold), "Knot-adjacent tread is not reachable from the entrance");
        for (int x = 95; x <= 97; x++)
            for (int y = 141; y <= 143; y++)
                Check(l[x + lateral, y + depth] == FangArenaCell.Air, "Knot would intersect a solid tile or obstruct the side tread");
    }

void Reset()
{
    Main.tile = new(); WorldGen.crimson = true; WorldGen.genRand = new(9127); WorldGen.Frames = 0;
    Main.worldSurface = 100;
    Array.Clear(Main.tileFrameImportant); Array.Clear(Main.tileDungeon);
    Main.tileSolid[TileID.Crimstone] = true;
    Main.tileSolidTop[TileID.Platforms] = true;
    Main.tileFrameImportant[TileID.Platforms] = Main.tileFrameImportant[TileID.ShadowOrbs] = true;
    GenVars.structures = new();
    for (int x = 620; x < 860; x++)
        for (int y = 165; y < 181; y++) Main.tile[x, y].ClearEverything();
    new FangArenaSystem().ClearWorld();
}
Reset();
var generator = new FangArenaWorldGen();
Tile snapshotTile = Main.tile[500, 500];
snapshotTile.WallType = WallID.Flesh; snapshotTile.WallColor = PaintID.BrownPaint;
snapshotTile.TileColor = PaintID.DeepRedPaint; snapshotTile.TileFrameX = 77; snapshotTile.LiquidAmount = 123;
FangArenaTileSnapshot snapshot = new(snapshotTile);
FangArenaTileSnapshot.ClearNativeData(snapshotTile); snapshot.Restore(snapshotTile);
Check(snapshotTile.TileType == TileID.Crimstone && snapshotTile.HasTile && snapshotTile.WallType == WallID.Flesh &&
    snapshotTile.WallColor == PaintID.BrownPaint && snapshotTile.TileColor == PaintID.DeepRedPaint &&
    snapshotTile.TileFrameX == 77 && snapshotTile.LiquidAmount == 123, "Tile value snapshot lost data");
Check(generator.TryReserve(out var layout, out var site), "Crimson cave reservation failed: " + generator.LastFailureSummary);
Check(GenVars.structures.Protected.Count == 1, "Structure was not reserved");
Point boss = site.World(layout.BossAnchor);
Check(Main.tile[boss.X, boss.Y].TileType == TileID.LihzahrdBrick, "Temporary solid mask missing");
Check(generator.Finish(layout, site), "Finalization failed");
Check(!Main.tile[boss.X, boss.Y].HasTile && Main.tile[boss.X, boss.Y].WallType != 0, "Boss pocket was not excavated or backed by a wall");
foreach (Rectangle platform in layout.Platforms)
{
    Point p = site.World(new Point(platform.Left, platform.Y));
    Tile tread = Main.tile[p.X, p.Y];
    Check(tread.HasTile && tread.TileType == TileID.Platforms && tread.TileFrameY == 90 &&
        tread.TileColor == PaintID.DeepRedPaint, "Wrong bloodstained platform material");
}
Point pool = site.World(new Point(130 + layout.LateralOffset, FangArenaLayout.PoolSurfaceY + layout.DepthOffset));
Check(!Main.tile[pool.X, pool.Y].HasTile && Main.tile[pool.X, pool.Y].LiquidAmount == 255 &&
    Main.tile[pool.X, pool.Y].LiquidType == LiquidID.Water, "Basin tile did not receive water");
Point stair = site.World(new Point(94 + layout.LateralOffset, 162 + layout.DepthOffset));
Check(Main.tile[stair.X, stair.Y].HasTile && Main.tile[stair.X, stair.Y].TileType == TileID.Platforms &&
    Main.tile[stair.X, stair.Y].TileColor == PaintID.DeepRedPaint, "Sloped stair paint does not match the other platforms");

bool[] valid = Enumerable.Repeat(true, 1024).ToArray();
foreach (int type in new[] { (int)TileID.ShadowOrbs, TileID.DemonAltar, TileID.LihzahrdBrick, TileID.Count + 1, 21, 41 })
{
    Reset();
    var p = new FangArenaPlacement(new Point(740, 173), false);
    var l = new FangArenaLayout(1);
    Point target = p.World(l.BossAnchor);
    Main.tile[target.X, target.Y].TileType = (ushort)type;
    if (type == 21) Main.tileFrameImportant[type] = true;
    if (type == 41) Main.tileDungeon[type] = true;
    Check(!FangArenaWorldGen.CanPlace(l, p, valid, out _), "Landmark accepted: " + type);
    Check(Main.tile[target.X, target.Y].TileType == type && WorldGen.Frames == 0, "Rejected site changed");
}
Reset();
GenVars.structures.Protected.Add(new Rectangle(0, 0, 1800, 1100));
Check(!new FangArenaWorldGen().TryReserve(out _, out _) && WorldGen.Frames == 0, "Protected structure carved");
Reset(); WorldGen.crimson = false;
Check(!new FangArenaWorldGen().TryReserve(out _, out _) && WorldGen.Frames == 0, "Corruption world changed");
Reset(); Main.worldSurface = 230;
Check(new FangArenaWorldGen().TryReserve(out _, out _), "Crimson cave above global surface was missed");
foreach (bool trap in new[] { false, true })
{
    Reset(); generator = new();
    Check(generator.TryReserve(out layout, out site), "Reservation fixture failed");
    boss = site.World(layout.BossAnchor);
    Main.tile[boss.X, boss.Y].TileType = trap ? TileID.Traps : (ushort)21;
    Main.tileFrameImportant[trap ? TileID.Traps : 21] = true;
    Check(generator.Finish(layout, site) == trap, "Late object handling failed");
    if (!trap)
    {
        Check(Main.tile[boss.X, boss.Y].TileType == 21, "Late chest destroyed");
        Point restored = site.World(new Point(132, 190 + layout.DepthOffset));
        Check(Main.tile[restored.X, restored.Y].TileType == TileID.Crimstone, "Cancelled mask was not restored");
    }
}
Reset();
var system = new FangArenaSystem();
List<GenPass> passes = new(); double weight = 0;
system.ModifyWorldGenTasks(passes, ref weight);
passes[0].Apply(); Check(!FangArenaSystem.HasArena, "Published incomplete terrain anchors");
passes[1].Apply(); Check(FangArenaSystem.HasArena, "Missing completed arena metadata");
var saved = new TagCompound(); system.SaveWorldData(saved);
ResidentChecks.Run(system, saved, Check);
Rectangle arena = FangArenaSystem.ArenaBounds; Point entry = FangArenaSystem.EntryAnchor;
system.ClearWorld(); system.LoadWorldData(saved);
Check(FangArenaSystem.HasArena && FangArenaSystem.ArenaBounds == arena && FangArenaSystem.EntryAnchor == entry, "Save/load altered metadata");
int frames = WorldGen.Frames; system.OnWorldLoad(); Check(frames == WorldGen.Frames, "Loading a world excavates tiles");
using (MemoryStream stream = new())
{
    system.NetSend(new BinaryWriter(stream)); system.ClearWorld(); stream.Position = 0;
    system.NetReceive(new BinaryReader(stream));
    Check(FangArenaSystem.HasArena && FangArenaSystem.ArenaBounds == arena && FangArenaSystem.EntryAnchor == entry, "Network anchors differ");
}
saved["FangArenaEntry"] = new[] { 0, 0 }; system.LoadWorldData(saved);
Check(!FangArenaSystem.HasArena, "Invalid metadata accepted");
system.LoadWorldData(new TagCompound()); Check(!FangArenaSystem.HasArena, "Old world inherited another world's arena");

Reset();
var lavaLayout = new FangArenaLayout(1);
var lavaSite = new FangArenaPlacement(new Point(740, 173), false);
Point lava = lavaSite.World(lavaLayout.BossAnchor);
Main.tile[lava.X, lava.Y].LiquidAmount = 255; Main.tile[lava.X, lava.Y].LiquidType = LiquidID.Lava;
Check(!FangArenaWorldGen.CanPlace(lavaLayout, lavaSite, valid, out _) && Main.tile[lava.X, lava.Y].LiquidAmount == 255, "Lava site was modified");

if (args.Length > 0)
{
    var l = new FangArenaLayout(9127);
    int[][] cells = Enumerable.Range(0, FangArenaLayout.Height).Select(y => Enumerable.Range(0, FangArenaLayout.Width).Select(x => (int)l[x, y]).ToArray()).ToArray();
    int[][] walls = Enumerable.Range(0, FangArenaLayout.Height).Select(y => Enumerable.Range(0, FangArenaLayout.Width).Select(x => (int)l.WallAt(x, y)).ToArray()).ToArray();
    File.WriteAllText(args[0], JsonSerializer.Serialize(new { width = FangArenaLayout.Width, height = FangArenaLayout.Height, cells, walls }));
}
Console.WriteLine($"Fang arena checks passed: {checks}");
