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
        public bool active, shimmerWet;
        public int type, stack, noGrabDelay;
        public Microsoft.Xna.Framework.Vector2 Center, velocity;
    }
    public sealed class TestRandom { public float NextFloat(float min, float max) => min; }
    public static class Main
    {
        public static ulong GameUpdateCount;
        public static int maxItems => item.Length;
        public static Item[] item = Array.Empty<Item>();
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
    public static class SoundID { public static Terraria.Audio.SoundStyle ShimmerWeak1 = new(); }
}
namespace Terraria.ModLoader.IO
{
    public class TagCompound : Dictionary<string, object>
    {
        public bool GetBool(string key) => (bool)this[key];
    }
}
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
