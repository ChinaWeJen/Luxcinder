using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using Luxcinder.Common.Systems;
using Luxcinder.Content.World.NightmareCorruption;

int checks = 0;
void Check(bool value, string name) { if (!value) throw new Exception(name); checks++; }
bool Fits(NightmareArenaLayout l, int x, int y)
{
    for (int dx = -1; dx <= 1; dx++)
        for (int dy = -3; dy <= 0; dy++)
            if (!NightmareArenaLayout.IsPassable(l[x + dx, y + dy]))
                return false;
    return true;
}
bool Reaches(NightmareArenaLayout l, Point start, Point target)
{
    Queue<Point> q = new();
    HashSet<Point> visited = new() { start };
    q.Enqueue(start);
    Point[] dirs = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };
    while (q.Count > 0)
    {
        Point p = q.Dequeue();
        if (p == target)
            return true;
        foreach (Point d in dirs)
        {
            Point n = new(p.X + d.X, p.Y + d.Y);
            if (n.X < 1 || n.Y < 3 || n.X >= 319 || n.Y >= NightmareArenaLayout.Height - 1 || visited.Contains(n) || !Fits(l, n.X, n.Y))
                continue;
            visited.Add(n);
            q.Enqueue(n);
        }
    }
    return false;
}
for (int seed = 0; seed < 32; seed++)
{
    var layout = new NightmareArenaLayout(seed);
    Check(Reaches(layout, NightmareArenaLayout.Mouth, new Point(190, 193)), "Player-sized route to runway seed " + seed);
    Check(Reaches(layout, new Point(190, 193), NightmareArenaLayout.Mouth), "Player-sized return route seed " + seed);
    for (int x = 129; x < 265; x++)
        for (int y = 140; y < 194; y++)
            Check(NightmareArenaLayout.IsPassable(layout[x, y]), "Solid obstacle in reserved combat rectangle");
    for (int x = 105; x < 275; x++)
        Check(layout[x, 194] == NightmareArenaCell.Platform, "Broken bottom runway");
    foreach (Point p in NightmareArenaLayout.Spores)
        Check(layout[p.X, 172] == NightmareArenaCell.Platform, "Spore falls to wrong floor");
    Check(layout[190, 174] == NightmareArenaCell.Platform, "Core needs a floor");
    Check(!NightmareArenaLayout.Activation.Contains(NightmareArenaLayout.Balcony), "Balcony triggers encounter");
    for (int x = 0; x < 320; x++)
        for (int y = 0; y < 49; y++)
            Check(layout[x, y] == NightmareArenaCell.Keep, "Original upper cave changed");
    for (int x = 0; x < 320; x++)
        for (int y = 0; y < NightmareArenaLayout.Height; y++)
            Check(layout[x,y] != NightmareArenaCell.Rope, "Rope generated in natural approach");
    for (int x = 40; x < 108; x++)
        for (int y = 50; y < 149; y++)
            Check(layout[x, y] != NightmareArenaCell.Platform, "Entrance contains a generated platform");
    Check(layout.IsRampSlope(105,157), "Natural root bridge lost continuous slope");
    foreach (bool flip in new[] { false, true })
    {
        var place = new NightmareArenaPlacement(new Point(800, 200), flip);
        Check(place.World(NightmareArenaLayout.Mouth) == new Point(800, 200), "Mirrored mouth detached");
        foreach (Point p in NightmareArenaLayout.Spores)
            Check(place.World(NightmareArenaLayout.Arena).Contains(place.World(p)), "Mirror loses spore");
    }
}
foreach (int extra in new[] { 24, 48, 72, 96 })
    for (int seed = 0; seed < 8; seed++)
    {
        var extended = new NightmareArenaLayout(seed, extra);
        Check(Reaches(extended, NightmareArenaLayout.Mouth, new Point(190, 193 + extra)), "Extended descent disconnects from chamber");
        Check(Reaches(extended, new Point(190, 193 + extra), NightmareArenaLayout.Mouth), "Extended return route disconnects");
        Check(extended.ChamberBounds.Width == 200 && extended.ChamberBounds.Height == 104, "Extended descent scales the combat room");
        foreach (Point p in extended.SporeAnchors)
            Check(extended[p.X, p.Y + 2] == NightmareArenaCell.Platform, "Extended spore loses floor");
    }
void Reset()
{
    Main.tile = new();
    Main.netMode = 0;
    WorldGen.crimson = false;
    WorldGen.Frames = 0;
    WorldGen.genRand = new(9127);
    Main.worldSurface = 100;
    GenVars.structures = new();
    Main.tileSolid[TileID.Ebonstone] = true;
    Main.tileSolid[TileID.Stone] = true;
    Main.tileSolidTop[TileID.Platforms] = true;
    Main.tileFrameImportant[TileID.ShadowOrbs] = true;
    for (int x = 620; x < 860; x++)
        for (int y = 165; y < 181; y++)
            Main.tile[x, y].ClearEverything();
    foreach (Player p in Main.player)
        p.active = false;
    foreach (NPC n in Main.npc)
        n.active = false;
    new NightmarePlaceCorruptionGen().ClearWorld();
}
foreach (bool mirror in new[] { false, true })
{
    Reset();
    var slopeLayout = new NightmareArenaLayout(9127);
    var slopeSite = new NightmareArenaPlacement(new Point(800, 200), mirror);
    typeof(NightmareArenaWorldGen).GetMethod("WriteTiles", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
        .Invoke(null, new object[] { slopeLayout, slopeSite });
    for (int x = 97; x < 114; x++)
    {
        Point p = slopeSite.World(new Point(x, 149 + x - 97));
        Check(Main.tile[p.X, p.Y].Slope == (mirror ? SlopeType.SlopeDownLeft : SlopeType.SlopeDownRight), "Root bridge slope does not match mirrored descent");
    }
    for (int x = 0; x < NightmareArenaLayout.Width; x++)
        for (int y = 0; y < NightmareArenaLayout.Height; y++)
        {
            if (slopeLayout[x,y] == NightmareArenaCell.Keep) continue;
            Point p = slopeSite.World(new Point(x,y)); Tile tile = Main.tile[p.X,p.Y];
            Check(!tile.HasTile || tile.TileType != TileID.Rope && tile.TileType != TileID.Torches, "Writer added rope or torch to natural terrain");
        }
}
Reset();
Point orb = new(650, 265);
Main.tile[orb.X, orb.Y].TileType = TileID.ShadowOrbs;
Check(NightmareArenaWorldGen.TryGenerate(out var generated, out var site), "Natural cave placement failed");
Check(NightmareArenaWorldGen.Finish(generated, site), "Reserved cavern could not be finalized");
Check(Main.tile[orb.X, orb.Y].HasTile && Main.tile[orb.X, orb.Y].TileType == TileID.ShadowOrbs, "Shadow orb overwritten");
Check(GenVars.structures.Protected.Count == 1, "Generated site was not reserved");
for (int x = 0; x < 320; x++)
    for (int y = 0; y < 240; y++)
    {
        Point p = site.World(new Point(x, y));
        if (generated[x, y] == NightmareArenaCell.Platform)
            Check(Main.tile[p.X, p.Y].TileType == TileID.Platforms && Main.tile[p.X, p.Y].TileFrameY == 54, "Wrong native platform writer");
    }
Reset();
GenVars.structures.Protected.Add(new Rectangle(0, 0, 1800, 1100));
Check(!NightmareArenaWorldGen.TryGenerate(out _, out _) && WorldGen.Frames == 0, "Protected site mutated before validation");
Reset();
var cornerLayout = new NightmareArenaLayout(1);
var cornerSite = new NightmareArenaPlacement(new Point(740, 173), false);
GenVars.structures.Protected.Add(cornerSite.World(new Rectangle(190, 75, 12, 12)));
var canPlace = typeof(NightmareArenaWorldGen).GetMethod("CanPlace", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
Check((bool)canPlace.Invoke(null, new object[] { cornerLayout, cornerSite, Enumerable.Repeat(true, 1024).ToArray() }), "Untouched protected corner incorrectly blocks irregular excavation");
// A single surviving part of a vanilla-rebuilt object on a Keep cell must not be allowed to
// expand into reserved cells during Tile Cleanup (the altar fragment that broke snow biome sites).
var fragmentLayout = new NightmareArenaLayout(1120041558);
var fragmentSite = new NightmareArenaPlacement(new Point(800, 200), true);
Check(fragmentLayout[91, 59] == NightmareArenaCell.Keep && fragmentLayout[91, 60] != NightmareArenaCell.Keep, "Cleanup fragment fixture coordinates changed");
foreach (ushort fragmentType in new[] { TileID.DemonAltar, TileID.Pots, TileID.Heart, TileID.ManaCrystal, TileID.ShadowOrbs, TileID.Chest })
{
    Reset();
    Point keepCell = fragmentSite.World(new Point(91, 59));
    Tile keepTile = Main.tile[keepCell.X, keepCell.Y];
    keepTile.HasTile = true; keepTile.TileType = fragmentType; keepTile.TileFrameX = 0; keepTile.TileFrameY = 0;
    Check(!(bool)canPlace.Invoke(null, new object[] { fragmentLayout, fragmentSite, Enumerable.Repeat(true, 1024).ToArray() }), "Partial cleanup object fragment could expand into reserved cells: " + fragmentType);
}
Reset();
Point insideKeep = fragmentSite.World(new Point(100, 30));
Tile insideKeepTile = Main.tile[insideKeep.X, insideKeep.Y];
insideKeepTile.HasTile = true; insideKeepTile.TileType = TileID.DemonAltar; insideKeepTile.TileFrameX = 0; insideKeepTile.TileFrameY = 0;
Check((bool)canPlace.Invoke(null, new object[] { fragmentLayout, fragmentSite, Enumerable.Repeat(true, 1024).ToArray() }), "Complete object wholly inside Keep cells blocked excavation");
Reset();
WorldGen.crimson = true;
Check(!NightmareArenaWorldGen.TryGenerate(out _, out _) && WorldGen.Frames == 0, "Crimson world carved");
Reset();
Main.worldSurface = 220;
Check(NightmareArenaWorldGen.TryGenerate(out _, out _), "Vanilla lateral cave above the global surface boundary was missed");
Reset();
Check(NightmareArenaWorldGen.TryGenerate(out var pending, out var pendingSite), "Reservation fixture failed");
Point pendingCore = pendingSite.World(pending.CoreAnchor);
Main.tile[pendingCore.X, pendingCore.Y].TileType = TileID.Traps;
Main.tileFrameImportant[TileID.Traps] = true;
Check(NightmareArenaWorldGen.Finish(pending, pendingSite), "New vanilla trap in temporary mask prevents finalization");
Reset();
Check(NightmareArenaWorldGen.TryGenerate(out pending, out pendingSite), "Lihzahrd cleanup fixture failed");
for (int x = 2; x <= 8; x++)
    Check(pending[x, 40] == NightmareArenaCell.Keep, "Lihzahrd cleanup fixture touched reserved cells");
Point brickPos = pendingSite.World(new Point(2, 40));
Tile brickTile = Main.tile[brickPos.X, brickPos.Y];
brickTile.ClearEverything();
brickTile.HasTile = true;
brickTile.TileType = TileID.LihzahrdBrick;
brickTile.TileColor = PaintID.ShadowPaint;
Point templePot = pendingSite.World(new Point(4, 40));
for (int dx = 0; dx < 2; dx++)
    for (int dy = 0; dy < 2; dy++)
    {
        Tile part = Main.tile[templePot.X + dx, templePot.Y + dy];
        part.ClearEverything();
        part.HasTile = true;
        part.TileType = TileID.Pots;
        part.TileFrameX = (short)(dx * 18);
        part.TileFrameY = (short)(28 * 36 + dy * 18);
    }
Point normalPot = pendingSite.World(new Point(6, 40));
for (int dx = 0; dx < 2; dx++)
    for (int dy = 0; dy < 2; dy++)
    {
        Tile part = Main.tile[normalPot.X + dx, normalPot.Y + dy];
        part.ClearEverything();
        part.HasTile = true;
        part.TileType = TileID.Pots;
        part.TileFrameX = (short)(dx * 18);
        part.TileFrameY = (short)(dy * 18);
    }
Check(NightmareArenaWorldGen.Finish(pending, pendingSite), "Lihzahrd cleanup finish failed");
Check(!Main.tile[brickPos.X, brickPos.Y].HasTile, "Lihzahrd brick remnant was not removed");
for (int dx = 0; dx < 2; dx++)
    for (int dy = 0; dy < 2; dy++)
        Check(!Main.tile[templePot.X + dx, templePot.Y + dy].HasTile, "Lihzahrd pot remnant was not removed");
Check(Main.tile[normalPot.X, normalPot.Y].HasTile && Main.tile[normalPot.X, normalPot.Y].TileType == TileID.Pots, "Normal pot was removed by Lihzahrd cleanup");
Reset();
Check(NightmareArenaWorldGen.TryGenerate(out pending, out pendingSite), "Rollback fixture failed");
pendingCore = pendingSite.World(pending.CoreAnchor);
Main.tile[pendingCore.X, pendingCore.Y].TileType = 12;
Main.tileFrameImportant[12] = true;
Check(!NightmareArenaWorldGen.Finish(pending, pendingSite), "Unknown later structure was overwritten");
Check(Main.tile[pendingCore.X, pendingCore.Y].TileType == 12, "Later important object was lost during rollback");
Point restored = pendingSite.World(new Point(170, 170));
Check(Main.tile[restored.X, restored.Y].TileType == TileID.Ebonstone, "Temporary mask was left in cancelled site");

Reset();
var system = new NightmarePlaceCorruptionGen();
List<GenPass> passes = new();
double weight = 0;
system.ModifyWorldGenTasks(passes, ref weight);
Check(passes.Count == 2, "Unexpected terrain generation passes");
foreach (var pass in passes) pass.Apply();
Check(NightmarePlaceCorruptionGen.HasNewArena, "World pass did not publish new metadata");
// 保护掩码只锁生成时的场地本体：之后玩家/怪物加进去的物块必须能挖。
Rectangle maskProbe = NightmarePlaceCorruptionGen.BuildingBounds;
Point generatedTile = default, emptyCell = default;
for (int x = maskProbe.Left + 2; x < maskProbe.Right - 2 && generatedTile == default; x++)
    for (int y = maskProbe.Top + 2; y < maskProbe.Bottom - 2; y++)
        if (Main.tile[x, y].HasTile) { generatedTile = new Point(x, y); break; }
for (int x = maskProbe.Left + 2; x < maskProbe.Right - 2 && emptyCell == default; x++)
    for (int y = maskProbe.Top + 2; y < maskProbe.Bottom - 2; y++)
        if (!Main.tile[x, y].HasTile) { emptyCell = new Point(x, y); break; }
Check(generatedTile != default && emptyCell != default, "Arena mask probe could not find both filled and empty cells");
Check(NightmarePlaceCorruptionGen.IsProtectedTile(generatedTile.X, generatedTile.Y), "Generated arena tile was not protected");
Check(!NightmarePlaceCorruptionGen.IsProtectedTile(emptyCell.X, emptyCell.Y), "Empty arena cell was locked by the mask");
Main.tile[emptyCell.X, emptyCell.Y].HasTile = true;
Main.tile[emptyCell.X, emptyCell.Y].TileType = TileID.Tombstones;
Check(!NightmarePlaceCorruptionGen.IsProtectedTile(emptyCell.X, emptyCell.Y), "Later tombstone was locked by the arena mask");
Main.tile[emptyCell.X, emptyCell.Y].HasTile = false;
var saved = new TagCompound();
system.SaveWorldData(saved);
Rectangle arena = NightmarePlaceCorruptionGen.BuildingBounds;
var spores = NightmarePlaceCorruptionGen.ScanSporePositions();
system.ClearWorld();
system.LoadWorldData(saved);
Check(NightmarePlaceCorruptionGen.BuildingBounds == arena && spores.SequenceEqual(NightmarePlaceCorruptionGen.ScanSporePositions()), "Save/load changed anchors");
Check(NightmarePlaceCorruptionGen.IsProtectedTile(generatedTile.X, generatedTile.Y) && !NightmarePlaceCorruptionGen.IsProtectedTile(emptyCell.X, emptyCell.Y), "Save/load lost the protection mask");
int frames = WorldGen.Frames;
system.OnWorldLoad();
Check(frames == WorldGen.Frames, "Loading new world re-carves tiles");
using (var stream = new MemoryStream())
{
    system.NetSend(new BinaryWriter(stream));
    system.ClearWorld();
    stream.Position = 0;
    system.NetReceive(new BinaryReader(stream));
    Check(NightmarePlaceCorruptionGen.BuildingBounds == arena && NightmarePlaceCorruptionGen.ScanSporePositions().SequenceEqual(spores), "Client metadata differs from server");
    Check(NightmarePlaceCorruptionGen.IsProtectedTile(generatedTile.X, generatedTile.Y) && !NightmarePlaceCorruptionGen.IsProtectedTile(emptyCell.X, emptyCell.Y), "Client received a stale protection mask");
}
saved["NightmareTerrainVersion"] = 2;
system.LoadWorldData(saved);
Check(NightmarePlaceCorruptionGen.HasNewArena && !NightmarePlaceCorruptionGen.HasNebulaArena && spores.SequenceEqual(NightmarePlaceCorruptionGen.ScanSporePositions()), "V2 save lost encounter anchors after V3 upgrade");
saved["NightmareTerrainVersion"] = 3;
system.LoadWorldData(saved);
Check(NightmarePlaceCorruptionGen.HasNebulaArena, "V3 atmosphere metadata missing");
// Simulate an existing V3 save: only remove old auto-generated entrance treads once.
foreach (bool mirrored in new[] { false, true })
{
    saved["NightmareEntrancePlatformsRemoved"] = false;
    system.LoadWorldData(saved);
    Rectangle chamber = NightmarePlaceCorruptionGen.BuildingBounds;
    int relative = mirrored ? 99 : 100;
    NightmarePlaceCorruptionGen.BuildingCenter = new Point(chamber.Left + relative, NightmarePlaceCorruptionGen.BuildingCenter.Y);
    Point entrance = new(mirrored ? chamber.Right + 10 : chamber.Left - 11, chamber.Top - 12);
    Point roomPad = new(chamber.Left + 30, chamber.Top + 40);
    Point otherStyle = new(entrance.X + 1, entrance.Y);
    foreach (Point p in new[] { entrance, roomPad, otherStyle })
    {
        Tile t = Main.tile[p.X,p.Y]; t.HasTile = true; t.TileType = TileID.Platforms;
        t.TileFrameY = 54; t.TileColor = PaintID.DeepPurplePaint;
    }
    Main.tile[otherStyle.X,otherStyle.Y].TileFrameY = 0;
    // Use the actual mirrored structure bounds, including the full existing entrance.
    saved["NightmareStructureBounds"] = new[] { chamber.Left - 73, chamber.Top - 62, 346, 174 };
    saved["NightmareBuildingCenter"] = new Terraria.DataStructures.Point16(chamber.Left + relative, NightmarePlaceCorruptionGen.BuildingCenter.Y);
    system.LoadWorldData(saved);
    Main.netMode = NetmodeID.MultiplayerClient; system.PostWorldLoad();
    Check(Main.tile[entrance.X,entrance.Y].HasTile, "Client removed entrance terrain without authority");
    Main.netMode = 0; system.PostWorldLoad();
    Check(!Main.tile[entrance.X,entrance.Y].HasTile, "V3 generated entrance platform was not removed");
    Check(Main.tile[roomPad.X,roomPad.Y].HasTile && Main.tile[otherStyle.X,otherStyle.Y].HasTile, "Entrance cleanup touched a room platform or unrelated style");
    Main.tile[entrance.X,entrance.Y].HasTile = true;
    system.PostWorldLoad();
    Check(Main.tile[entrance.X,entrance.Y].HasTile, "Entrance cleanup repeated and removed later player work");
    var migrated = new TagCompound(); system.SaveWorldData(migrated);
    Check(migrated.Get<bool>("NightmareEntrancePlatformsRemoved"), "Entrance cleanup marker was not saved");
}
Player player = Main.player[0];
player.active = true;
player.Center = new Vector2((arena.Left + 8) * 16, (arena.Top + 33) * 16);
var proximity = new NightmareCoreProximitySystem();
proximity.ClearWorld();
for (int i = 0; i < 61; i++) proximity.PostUpdateWorld();
Check(!NPC.AnyNPCs(1), "Core spawned on viewing balcony");
player.Center = NightmarePlaceCorruptionGen.BuildingCenter.ToVector2() * 16;
player.ghost = true;
for (int i = 0; i < 90; i++) proximity.PostUpdateWorld();
Check(!NPC.AnyNPCs(1), "Ghost player activated the core");
player.ghost = false;
for (int i = 0; i < 61; i++) proximity.PostUpdateWorld();
Check(NPC.AnyNPCs(1), "Core did not spawn inside chamber");
foreach (NPC npc in Main.npc) npc.active = false;
Main.netMode = NetmodeID.MultiplayerClient;
for (int i = 0; i < 90; i++) proximity.PostUpdateWorld();
Check(!NPC.AnyNPCs(1), "Client spawned duplicate core");
Main.netMode = NetmodeID.Server;
foreach (NPC npc in Main.npc) { npc.active = true; npc.type = 999; }
NetMessage.Sent.Clear(); proximity.ClearWorld();
for (int i = 0; i < 61; i++) proximity.PostUpdateWorld();
Check(NetMessage.Sent.Count == 0, "Full NPC pool sent an invalid core NPC index");
Main.npc[0].active = false;
for (int i = 0; i < 61; i++) proximity.PostUpdateWorld();
Check(NPC.AnyNPCs(1) && NetMessage.Sent.Any(m => m.Number == 0), "Core did not recover and sync when an NPC slot became available");
foreach (NPC npc in Main.npc) npc.active = false;
Main.netMode = 0;

frames = WorldGen.Frames;
var legacy = new TagCompound { ["NightmareBuildingBounds"] = new[] { 500, 200, 160, 90 }, ["NightmareBuildingCenter"] = new Terraria.DataStructures.Point16(545, 256) };
system.LoadWorldData(legacy);
Check(NightmarePlaceCorruptionGen.HasGate() && !NightmarePlaceCorruptionGen.HasNewArena, "Legacy world lost compatibility");
Check(WorldGen.Frames == frames, "Legacy world was automatically replaced");
system.OnWorldUnload();
Check(!NightmarePlaceCorruptionGen.HasGate() && NightmarePlaceCorruptionGen.ScanSporePositions().Count == 0, "World state leaked into next world");

if (args.Length > 0)
{
    var preview = new NightmareArenaLayout(9127);
    var rows = Enumerable.Range(0, 240).Select(y => new string(Enumerable.Range(0, 320).Select(x => (char)('0' + (byte)preview[x, y])).ToArray())).ToArray();
    var walls = Enumerable.Range(0, 240).Select(y => new string(Enumerable.Range(0, 320).Select(x => (char)('0' + (byte)preview.WallAt(x, y))).ToArray())).ToArray();
    File.WriteAllText(args[0], JsonSerializer.Serialize(new { width = 320, height = 240, rows, walls, core = new[] { 190, 171 }, spores = new[] { 160, 172, 208, 220 } }));
}
Console.WriteLine($"PASS: {checks} assertions; 32 geometry seeds, mirrored anchors, real tile writer, protected sites, shadow orbs, legacy/new saves, network round trip, encounter activation and client authority.");
