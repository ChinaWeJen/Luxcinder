using Microsoft.Xna.Framework;

namespace Terraria
{
    public sealed class Tile
    {
        public bool HasTile; public ushort TileType, WallType; public byte TileColor, WallColor, LiquidAmount, LiquidType;
        public short TileFrameX, TileFrameY; public ID.SlopeType Slope;
        public void ClearEverything() { HasTile = false; TileType = WallType = 0; TileColor = WallColor = LiquidAmount = LiquidType = 0; TileFrameX = TileFrameY = 0; Slope = ID.SlopeType.Solid; }
        public void CopyFrom(Tile t) { HasTile = t.HasTile; TileType = t.TileType; WallType = t.WallType; TileColor = t.TileColor; WallColor = t.WallColor; LiquidAmount = t.LiquidAmount; LiquidType = t.LiquidType; TileFrameX = t.TileFrameX; TileFrameY = t.TileFrameY; Slope = t.Slope; }
    }
    public sealed class TileMap
    {
        private readonly Dictionary<Point, Tile> _tiles = new();
        public Tile this[int x, int y]
        {
            get
            {
                Point p = new(x, y);
                if (!_tiles.TryGetValue(p, out Tile t))
                    _tiles[p] = t = new Tile { HasTile = y > 100, TileType = ID.TileID.Ebonstone };
                return t;
            }
        }
    }
    public static class Main
    {
        public static int maxTilesX = 1800, maxTilesY = 1100, UnderworldLayer = 1000, netMode, maxPlayers = 2, maxNPCs = 100;
        public static double worldSurface = 100, rockLayer = 300;
        public static TileMap tile = new();
        public static bool[] tileSolid = new bool[1024], tileSolidTop = new bool[1024], tileFrameImportant = new bool[1024], tileDungeon = new bool[1024], tileCut = new bool[1024];
        public static Player[] player = { new(), new() };
        public static NPC[] npc = Enumerable.Range(0, 100).Select(_ => new NPC()).ToArray();
    }
    public static class WorldGen
    {
        public static bool crimson;
        public static Random genRand = new(9127);
        public static int Frames;
        public static bool InWorld(int x, int y, int padding = 0) => x >= padding && y >= padding && x < Main.maxTilesX - padding && y < Main.maxTilesY - padding;
        public static void SquareTileFrame(int x, int y, bool resetFrame = true) => Frames++;
        public static void SquareWallFrame(int x, int y, bool resetFrame = true) { }
        public static void KillTile(int x, int y, bool fail = false, bool effectOnly = false, bool noItem = false) => Main.tile[x, y].HasTile = false;
        public static bool PlaceTile(int x, int y, int type, bool mute = false, bool forced = false, int plr = -1, int style = 0)
        {
            if (Main.tile[x, y].HasTile)
                return false;
            Main.tile[x, y].HasTile = true;
            Main.tile[x, y].TileType = (ushort)type;
            return true;
        }
    }
    public sealed class Player { public bool active, dead, ghost; public Vector2 Center; }
    public sealed class NPC
    {
        public bool active; public int type;
        public static bool AnyNPCs(int type) => Main.npc.Any(n => n.active && n.type == type);
        public static int NewNPC(object source, int x, int y, int type)
        {
            int i = Array.FindIndex(Main.npc, n => !n.active);
            if (i < 0)
                return Main.maxNPCs;
            Main.npc[i].active = true;
            Main.npc[i].type = type;
            return i;
        }
    }
    public static class Entity { public static object GetSource_NaturalSpawn() => new(); }
    public static class NetMessage
    {
        public static readonly List<(int Type, int Number)> Sent = new();
        public static void SendData(int type, int number = 0) => Sent.Add((type, number));
    }
    public static class PointExtensions { public static Vector2 ToVector2(this Point p) => new(p.X, p.Y); }
}
namespace Terraria.ID
{
    public static class TileID
    {
        public const ushort Ebonstone = 25, CorruptGrass = 23, Ebonsand = 112, CorruptHardenedSand = 398, Stone = 1, Platforms = 19, Rope = 213,
            Torches = 4, LihzahrdBrick = 226, ShadowOrbs = 31, DemonAltar = 26, Pots = 28, Stalactite = 165, SmallPiles = 185, LargePiles = 186,
            Granite = 368, SmallPiles1x1Echo = 650, Crystals = 129, WaterDrip = 373, LavaDrip = 374, HoneyDrip = 375, Traps = 137, PressurePlates = 135, Boulder = 138, Tombstones = 85,
            Heart = 12, ManaCrystal = 639, Chest = 21, Containers2 = 467, Count = 700;
        public static class Sets
        {
            public static bool[] BreakableWhenPlacing = new bool[1024];
            public static bool[] BasicChest = new bool[1024];
            static Sets() { BasicChest[21] = true; BasicChest[467] = true; }
        }
    }
    public enum SlopeType : byte { Solid, SlopeDownRight, SlopeDownLeft }
    public static class WallID { public const ushort EbonstoneUnsafe = 3, Cave2Unsafe = 59, CorruptHardenedSand = 220; }
    public static class PaintID { public const byte ShadowPaint = 29, DeepPurplePaint = 21, BrownPaint = 28; }
    public static class LiquidID { public const byte Lava = 1; }
    public static class TorchID { public const int Corrupt = 18; }
    public static class NetmodeID { public const int SinglePlayer = 0, MultiplayerClient = 1, Server = 2; }
    public static class MessageID { public const int SyncNPC = 23; }
}
namespace Terraria.WorldBuilding
{
    public abstract class GenPass { public string Name; public abstract void Apply(); }
    public sealed class FakeStructureMap
    {
        public readonly List<Rectangle> Protected = new();
        public bool CanPlace(Rectangle bounds, int padding = 0) { bounds.Inflate(padding, padding); return !Protected.Any(p => p.Intersects(bounds)); }
        public bool CanPlace(Rectangle bounds, bool[] validTiles, int padding = 0) => CanPlace(bounds, padding);
        public void AddProtectedStructure(Rectangle bounds, int padding = 0) { bounds.Inflate(padding, padding); Protected.Add(bounds); }
    }
    public static class GenVars { public static FakeStructureMap structures = new(); }
}
namespace Terraria.GameContent.Generation
{
    public sealed class GenerationProgress { public string Message; }
    public sealed class PassLegacy : Terraria.WorldBuilding.GenPass
    {
        private readonly Action<GenerationProgress, object> _apply;
        public PassLegacy(string name, Action<GenerationProgress, object> apply) { Name = name; _apply = apply; }
        public override void Apply() => _apply(new GenerationProgress(), null);
    }
}
namespace Terraria.DataStructures
{
    public readonly struct Point16 { public readonly short X, Y; public Point16(int x, int y) { X = (short)x; Y = (short)y; } }
}
namespace Terraria.Localization { public static class Language { public static string GetTextValue(string key) => key; } }
namespace Terraria.ModLoader.IO
{
    public sealed class TagCompound : Dictionary<string, object>
    {
        public T Get<T>(string key) => (T)this[key]; public int GetInt(string key) => ContainsKey(key) ? Get<int>(key) : 0;
        public int[] GetIntArray(string key) => Get<int[]>(key);
        public byte[] GetByteArray(string key) => Get<byte[]>(key);
    }
}
namespace Terraria.ModLoader
{
    public sealed class LegacyNameAttribute(string name) : Attribute
    {
        public string Name { get; } = name;
    }
    public sealed class FakeLogger { public void Info(string text) => Console.WriteLine(text); public void Warn(string text) => Console.WriteLine(text); }
    public sealed class Mod { public FakeLogger Logger = new(); }
    public abstract class ModSystem
    {
        public Mod Mod = new();
        public virtual void ClearWorld() { }
        public virtual void OnWorldUnload() { }
        public virtual void PostWorldLoad() { }
        public virtual void OnWorldLoad() { }
        public virtual void ModifyWorldGenTasks(List<Terraria.WorldBuilding.GenPass> tasks, ref double totalWeight) { }
        public virtual void SaveWorldData(IO.TagCompound tag) { }
        public virtual void LoadWorldData(IO.TagCompound tag) { }
        public virtual void NetSend(BinaryWriter writer) { }
        public virtual void NetReceive(BinaryReader reader) { }
        public virtual void PostUpdateWorld() { }
    }
    public static class ModContent { public static int NPCType<T>() => typeof(T).Name.EndsWith("Summon") ? 1 : 2; }
}
namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus { public sealed class NightmaresNucleusSummon { } public sealed class NightmaresNucleus { } }
namespace Luxcinder.Content.World
{
    internal static class BuildingStudioIntegrations
    {
        internal static void Apply(string name, Microsoft.Xna.Framework.Rectangle area, bool mirrored = false) { }
    }
}

namespace SubworldLibrary
{
    public static class SubworldSystem { public static object Current; }
}
