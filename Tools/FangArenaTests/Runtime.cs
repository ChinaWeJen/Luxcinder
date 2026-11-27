using Microsoft.Xna.Framework;

namespace Terraria
{
    public interface ITileData { }
    public struct TileTypeData : ITileData { public ushort Type; }
    public struct WallTypeData : ITileData { public ushort Type; }
    public struct TileWallWireStateData : ITileData
    { public bool HasTile; public byte TileColor, WallColor; public short TileFrameX, TileFrameY; }
    public struct LiquidData : ITileData { public byte Amount, Type; }
    public struct TileWallBrightnessInvisibilityData : ITileData { public byte Bits; }
    public sealed class Tile
    {
        private TileTypeData type;
        private WallTypeData wall;
        private TileWallWireStateData state;
        private LiquidData liquid;
        private TileWallBrightnessInvisibilityData coating;
        public bool HasTile { get => state.HasTile; set => state.HasTile = value; }
        public ushort TileType { get => type.Type; set => type.Type = value; }
        public ushort WallType { get => wall.Type; set => wall.Type = value; }
        public byte TileColor { get => state.TileColor; set => state.TileColor = value; }
        public byte WallColor { get => state.WallColor; set => state.WallColor = value; }
        public byte LiquidAmount { get => liquid.Amount; set => liquid.Amount = value; }
        public byte LiquidType { get => liquid.Type; set => liquid.Type = value; }
        public short TileFrameX { get => state.TileFrameX; set => state.TileFrameX = value; }
        public short TileFrameY { get => state.TileFrameY; set => state.TileFrameY = value; }
        public void ClearEverything() { type = default; wall = default; state = default; liquid = default; coating = default; }
        public ref T Get<T>() where T : unmanaged, ITileData
        {
            if (typeof(T) == typeof(TileTypeData)) return ref System.Runtime.CompilerServices.Unsafe.As<TileTypeData, T>(ref type);
            if (typeof(T) == typeof(WallTypeData)) return ref System.Runtime.CompilerServices.Unsafe.As<WallTypeData, T>(ref wall);
            if (typeof(T) == typeof(TileWallWireStateData)) return ref System.Runtime.CompilerServices.Unsafe.As<TileWallWireStateData, T>(ref state);
            if (typeof(T) == typeof(LiquidData)) return ref System.Runtime.CompilerServices.Unsafe.As<LiquidData, T>(ref liquid);
            if (typeof(T) == typeof(TileWallBrightnessInvisibilityData)) return ref System.Runtime.CompilerServices.Unsafe.As<TileWallBrightnessInvisibilityData, T>(ref coating);
            throw new NotSupportedException();
        }
    }
    public sealed class TileMap
    {
        private readonly Dictionary<Point, Tile> tiles = new();
        public Tile this[int x, int y]
        {
            get
            {
                Point p = new(x, y);
                if (!tiles.TryGetValue(p, out Tile tile)) tiles[p] = tile = new Tile { HasTile = y > 100, TileType = ID.TileID.Crimstone };
                return tile;
            }
        }
    }
    public static class Main
    {
        public const int maxPlayers = 4, maxNPCs = 12;
        public static int netMode;
        public static ulong GameUpdateCount;
        public static readonly Player[] player = Enumerable.Range(0, maxPlayers).Select(i => new Player { whoAmI = i }).ToArray();
        public static readonly NPC[] npc = Enumerable.Range(0, maxNPCs).Select(i => new NPC { whoAmI = i }).ToArray();
        public static int maxTilesX = 1800, maxTilesY = 1100, UnderworldLayer = 1000;
        public static double worldSurface = 100, rockLayer = 300;
        public static TileMap tile = new();
        public static bool[] tileSolid = new bool[1024], tileSolidTop = new bool[1024], tileFrameImportant = new bool[1024], tileDungeon = new bool[1024], tileCut = new bool[1024];
    }
    public static class WorldGen
    {
        public static bool crimson = true;
        public static Random genRand = new(9127);
        public static int Frames;
        public static void SquareTileFrame(int x, int y, bool resetFrame = true) => Frames++;
        public static void SquareWallFrame(int x, int y, bool resetFrame = true) { }
    }
    public sealed class Player { public Vector2 Center; public bool active, dead; public int whoAmI; }
}
namespace Terraria.ID
{
    public static class TileID
    {
        public const ushort Crimstone = 203, CrimsonGrass = 199, FleshBlock = 195, Stone = 1, Platforms = 19, Cobweb = 51,
            Torches = 4, LihzahrdBrick = 226, ShadowOrbs = 31, DemonAltar = 26, Pots = 28,
            WaterDrip = 373, LavaDrip = 374, HoneyDrip = 375, Traps = 137, PressurePlates = 135, Boulder = 138, Count = 700;
        public static class Sets { public static bool[] BreakableWhenPlacing = new bool[1024]; }
    }
    public static class WallID { public const ushort CrimstoneUnsafe = 83, Flesh = 77, Spider = 236, CrimsonUnsafe3 = 194; }
    public static class PaintID { public const byte ShadowPaint = 29, DeepRedPaint = 13, BrownPaint = 28; }
    public static class LiquidID { public const byte Water = 0, Lava = 1; }
}
namespace Terraria.WorldBuilding
{
    public abstract class GenPass { public string Name; public abstract void Apply(); }
    public sealed class FakeStructureMap
    {
        public readonly List<Rectangle> Protected = new();
        public bool CanPlace(Rectangle bounds, bool[] validTiles, int padding = 0) { bounds.Inflate(padding, padding); return !Protected.Any(p => p.Intersects(bounds)); }
        public void AddProtectedStructure(Rectangle bounds, int padding = 0) { bounds.Inflate(padding, padding); Protected.Add(bounds); }
    }
    public static class GenVars { public static FakeStructureMap structures = new(); }
}
namespace Terraria.GameContent.Generation
{
    public sealed class GenerationProgress { public string Message; }
    public sealed class PassLegacy : Terraria.WorldBuilding.GenPass
    {
        private readonly Action<GenerationProgress, object> apply;
        public PassLegacy(string name, Action<GenerationProgress, object> apply) { Name = name; this.apply = apply; }
        public override void Apply() => apply(new GenerationProgress(), null);
    }
}
namespace Terraria.Localization { public static class Language { public static string GetTextValue(string key) => key; } }
namespace Terraria.ModLoader.IO
{
    public sealed class TagCompound : Dictionary<string, object>
    {
        public int GetInt(string key) => ContainsKey(key) ? (int)this[key] : 0;
        public int[] GetIntArray(string key) => (int[])this[key];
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
        public virtual bool IsLoadingEnabled(Mod mod) => true;
        public virtual void ClearWorld() { }
        public virtual void OnWorldUnload() { }
        public virtual void OnWorldLoad() { }
        public virtual void PostUpdateNPCs() { }
        public virtual void ModifyWorldGenTasks(List<Terraria.WorldBuilding.GenPass> tasks, ref double totalWeight) { }
        public virtual void SaveWorldData(IO.TagCompound tag) { }
        public virtual void LoadWorldData(IO.TagCompound tag) { }
        public virtual void NetSend(BinaryWriter writer) { }
        public virtual void NetReceive(BinaryReader reader) { }
    }
}
namespace Luxcinder.Content.World
{
    internal static class BuildingStudioIntegrations
    {
        internal static void Apply(string name, Microsoft.Xna.Framework.Rectangle area, bool mirrored = false) { }
    }
}
