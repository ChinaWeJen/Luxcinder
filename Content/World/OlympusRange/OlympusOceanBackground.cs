using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusOceanBackground
{
    internal const int Waterline = 102;
    internal const int OpaqueWaterRow = 104;

    internal static Texture2D Texture => ModContent.Request<Texture2D>(
        "Terraria/Images/Background_28", AssetRequestMode.ImmediateLoad).Value;

    internal static void DrawTiles(SpriteBatch batch, Texture2D ocean, int width, int offsetX,
        int top, Rectangle? source, Color tint)
    {
        int startX = offsetX % ocean.Width;
        if (startX > 0)
            startX -= ocean.Width;

        for (int x = startX; x < width; x += ocean.Width)
            batch.Draw(ocean, new Vector2(x, top), source, tint, 0f,
                Vector2.Zero, 1.0f, SpriteEffects.None, 0f);
    }
}
