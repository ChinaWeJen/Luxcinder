// Minimal host substitutes for testing the actual objective without launching Terraria.
namespace Microsoft.Xna.Framework
{
    public struct Vector2(float x, float y) { public float X = x; public float Y = y; }
}
namespace Terraria
{
    public sealed class Player { }
    public sealed class Item
    {
        public bool active, shimmerWet, wet, shimmered;
        public int type, stack, noGrabDelay, width, height;
        public Terraria.ModLoader.ModItem? ModItem;
        public float shimmerTime;
        public Microsoft.Xna.Framework.Vector2 Center, velocity, position;
    }
    public sealed class Tile { public int LiquidAmount, LiquidType; }
    public static class WorldGen
    {
        public static bool InWorld(int x, int y, int margin) =>
            x >= margin && y >= margin && x < Main.tile.GetLength(0) - margin && y < Main.tile.GetLength(1) - margin;
    }
    public static class Collision
    {
        public static bool InShimmer;
        public static bool InWater;
        public static bool shimmer;
        public static bool WetCollision(Microsoft.Xna.Framework.Vector2 position, int width, int height)
        {
            shimmer = InShimmer;
            return InShimmer || InWater;
        }
    }
    public static class NetMessage
    {
        public static readonly List<(int Type, int Number, float X, float Y)> Sent = new();
        public static void SendData(int type, int number = 0, float number2 = 0f, float number3 = 0f) =>
            Sent.Add((type, number, number2, number3));
    }
    public sealed class TestRandom { public float NextFloat(float min, float max) => min; }
    public static class Main
    {
        public static ulong GameUpdateCount;
        public static int netMode;
        public static int maxItems => item.Length;
        public static Item[] item = Array.Empty<Item>();
        public static Tile[,] tile = new Tile[0, 0];
        public static TestRandom rand = new();
    }
    public static class Dust
    {
        public static void NewDustPerfect(Microsoft.Xna.Framework.Vector2 pos, int id,
            Microsoft.Xna.Framework.Vector2 velocity, int alpha, object? color, float scale) { }
    }
}
namespace Terraria.Audio
{
    public readonly record struct SoundStyle(float Pitch);
    public static class SoundEngine
    {
        public static void PlaySound(SoundStyle style, Microsoft.Xna.Framework.Vector2 position) { }
    }
}
namespace Terraria.ID
{
    public static class DustID { public const int ShimmerSpark = 1; }
    public static class LiquidID { public const int Shimmer = 3; }
    public static class MessageID
    {
        public const int SyncItemsWithShimmer = 145;
        public const int ShimmerActions = 146;
    }
    public static class NetmodeID
    {
        public const int SinglePlayer = 0;
        public const int MultiplayerClient = 1;
        public const int Server = 2;
    }
    public static class SoundID { public static Terraria.Audio.SoundStyle ShimmerWeak1 = new(); }
}
namespace Terraria.ModLoader.IO
{
    public class TagCompound : Dictionary<string, object>
    {
        public bool GetBool(string key) => (bool)this[key];
        public int GetInt(string key) => (int)this[key];
    }
}
namespace Terraria.ModLoader
{
    public sealed class ModItem { }
    public static class ModContent
    {
        public static int ItemType<T>() => 42;
    }
}
namespace Luxcinder.Content.Items.Mission { public sealed class Lostancientpendant { } }
namespace Luxcinder.Functions.Features.Missions.Core
{
    public abstract class BiomeCondition
    {
        protected BiomeCondition(string biome) { }
        public virtual bool NeedUIRepresentation => true;
        public abstract bool IsAccomplished(Terraria.Player player);
        public virtual void Save(Terraria.ModLoader.IO.TagCompound tag) { }
        public virtual void Load(Terraria.ModLoader.IO.TagCompound tag) { }
    }
}
