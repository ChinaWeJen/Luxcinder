// Capture the real PreDraw commands without a graphics device. Asset dimensions come from the source PNG headers.
// The game's tall MagicPixel is deliberately retained so a null source reproduces the oversized warning regression.
using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace Microsoft.Xna.Framework.Graphics
{
    public sealed class Texture2D
    {
        internal readonly string Path;
        public readonly int Width, Height;
        internal Texture2D(string path, int width, int height) => (Path, Width, Height) = (path, width, height);
    }

    public sealed class SpriteBatch
    {
        internal readonly List<DrawCommand> Commands = new();
        internal int Begins, Ends;
        public void Begin(params object[] args) => Begins++;
        public void End() => Ends++;
        public void Draw(Texture2D texture, Vector2 position, Rectangle? source, Color color, float rotation,
            Vector2 origin, float scale, SpriteEffects effects, float depth)
            => Draw(texture, position, source, color, rotation, origin, new Vector2(scale), effects, depth);
        public void Draw(Texture2D texture, Vector2 position, Rectangle? source, Color color, float rotation,
            Vector2 origin, Vector2 scale, SpriteEffects effects, float depth)
            => Commands.Add(new(texture, source, scale, position, origin, rotation, color, effects));
    }
    internal record DrawCommand(Texture2D Texture, Rectangle? Source, Vector2 Scale,
        Vector2 Position, Vector2 Origin, float Rotation, Color Color, SpriteEffects Effects)
    {
        internal Vector2 Size => new Vector2(Source?.Width ?? Texture.Width, Source?.Height ?? Texture.Height) * Scale;
    }
}

namespace ReLogic.Content
{
    public sealed class Asset<T> { public T Value { get; } internal Asset(T value) => Value = value; }
}

namespace Terraria.GameContent
{
    internal static class TextureAssets
    {
        internal static readonly ReLogic.Content.Asset<Microsoft.Xna.Framework.Graphics.Texture2D> MagicPixel
            = new(new("MagicPixel", 1, 1000));
    }
}

namespace Terraria
{
    internal static class Lighting
    {
        internal static Color Ambient = Color.White;
        internal static Color GetColor(int x, int y) => Ambient;
        internal static void AddLight(Vector2 position, float r, float g, float b) { }
    }
}

namespace Terraria.ModLoader
{
    internal static class ModContent
    {
        internal static ReLogic.Content.Asset<T> Request<T>(string path, [CallerFilePath] string caller = "")
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(caller)!, "../../../.."));
            // The caller is FleshSacrificedFang.Render.cs under Content/NPCs/Bosses/FleshSacrificedFang.
            string relative = path["Luxcinder/".Length..];
            byte[] data = File.ReadAllBytes(System.IO.Path.Combine(root, relative + ".png"));
            var texture = new Microsoft.Xna.Framework.Graphics.Texture2D(path,
                BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20, 4)));
            return new((T)(object)texture);
        }
    }
}
