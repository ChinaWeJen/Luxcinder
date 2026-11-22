using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

// Substitute only the engine boundary. The facade and instance lifecycle are production sources.
namespace Terraria
{
    internal static class Main { internal static bool dedServ, gameMenu; }
    internal static class Program { internal static bool IsMainThread = true; }
    public class Projectile { }
}
namespace ReLogic.Content { public enum AssetRequestMode { ImmediateLoad } public class Asset<T> { public T Value { get; set; } } }
namespace Terraria.ModLoader
{
    internal static class ModContent
    {
        internal static int Requests;
        internal static ReLogic.Content.Asset<T> Request<T>(string path,ReLogic.Content.AssetRequestMode mode)
        { Requests++; throw new KeyNotFoundException("Resource loading is outside the engine-boundary harness."); }
    }
}
namespace Luxcinder.Common.Graphics.Vfx
{
    internal sealed class VfxSystem
    {
        internal static VfxSystem Instance;
        internal static VfxSettings Settings = VfxSettings.Default;
        internal VfxPool Pool { get; } = new();
    }
    public readonly record struct FlowTrailMaterial(Color Color, float Width = 1, float Opacity = 1, float Offset = 1, float TextureLength = 50);
    internal static class FlowTrailRenderer
    {
        internal static void Draw(Terraria.Projectile projectile, ReLogic.Content.Asset<Texture2D> texture,
            Color color, float width, float opacity, float offset, float length) { }
    }
}
