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
                Check(l[x + lateral, y + depth] == FangArenaCell.Air, "Combat lane contains an obstacle");
        for (int x = 76; x < 188; x++) Check(l[x + lateral, 312 + depth] == FangArenaCell.Platform, "Runway has a gap");
        for (int y = 126; y <= 312; y += 6)
        {
            Check(l.Platforms.Any(p => p.Y == y + depth && p.Left >= 76 + lateral && p.Right <= 93 + lateral), "Left ascent is missing a tread");
            Check(l.Platforms.Any(p => p.Y == y - 3 + depth && p.Left >= 171 + lateral && p.Right <= 188 + lateral), "Right ascent is missing a tread");
        }
        HashSet<int> reached = new() { 0 };
        Queue<int> route = new(); route.Enqueue(0);
        while (route.Count > 0)
        {
            Rectangle pad = l.Platforms[route.Dequeue()];
            for (int i = 0; i < l.Platforms.Count; i++)
            {
                Rectangle next = l.Platforms[i];
                // A coarse connectivity check; the native probe checks jump physics and clearance.
                if (!reached.Contains(i) && Math.Abs(next.Y - pad.Y) <= 6 &&
                    Math.Max(pad.Left, next.Left) - Math.Min(pad.Right, next.Right) <= 4)
                { reached.Add(i); route.Enqueue(i); }
            }
        }
        Check(reached.Count == l.Platforms.Count, "Disconnected treads at depth " + depth + ": approach=" + string.Join(", ", l.Platforms.Where(p => p.Y >= 112 + depth && p.Y <= 128 + depth)) + "; missing=" + reached.Count + "/" + l.Platforms.Count);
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
Point runway = site.World(new Point(132, 312 + layout.DepthOffset));
Check(Main.tile[runway.X, runway.Y].TileType == TileID.Platforms && Main.tile[runway.X, runway.Y].TileFrameY == 90, "Wrong platform style");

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
