using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Luxcinder.Common.Graphics;

/// <summary>
/// 用 1×1 白像素拼圆环（Additive 批次下横截面自带羽化）。
/// 项目里曾有四份逐字相同的私有 <c>DrawRing</c>，统一收到这里。
/// </summary>
internal static class PrimitiveRings
{
    /// <param name="pixel">1×1 白像素（<c>TextureAssets.MagicPixel</c> / <c>ProceduralNoises.PixelationNoise</c> 均可）。</param>
    /// <param name="center">屏幕坐标圆心（调用方需自行减 <c>Main.screenPosition</c>）。</param>
    /// <param name="radius">半径（像素）。</param>
    /// <param name="thickness">线宽（像素）。</param>
    /// <param name="minSegments">分段下限；实际段数还会随半径增大。</param>
    public static void DrawCircle(Texture2D pixel, Vector2 center, float radius, Color color, float thickness, int minSegments = 24)
    {
        if (pixel is null || pixel.IsDisposed || radius <= 2f)
            return;

        int segments = System.Math.Max(minSegments, (int)(radius * 1.2f));
        Vector2 previous = center + new Vector2(radius, 0f);

        for (int s = 1; s <= segments; s++)
        {
            Vector2 point = center + (MathHelper.TwoPi * s / segments).ToRotationVector2() * radius;
            Vector2 diff = point - previous;
            float length = diff.Length();
            if (length > 0.01f)
            {
                Main.spriteBatch.Draw(pixel, previous, null, color, diff.ToRotation(), Vector2.Zero,
                    new Vector2(length * 1.08f, thickness), SpriteEffects.None, 0f);
            }

            previous = point;
        }
    }
}
