using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusNightSeaFog
{
    internal const float Height = 176f;

    internal static float Density(int phase, bool day, double time)
    {
        // Terraria advances the moon phase at dawn. Keep the previous night's
        // weather selection until its fog has cleared.
        int nightPhase = (phase + (day ? 7 : 0)) & 7;
        if (nightPhase is not (0 or 3 or 5)) return 0f;

        float strength = nightPhase switch { 0 => 1f, 3 => .79f, _ => .68f };
        return strength * (day
            ? .64f * MathHelper.SmoothStep(1f, 0f, (float)(time / 7200d))
            : MathHelper.SmoothStep(0f, 1f, (float)(time / 8400d)) *
              MathHelper.SmoothStep(1f, .64f, (float)((time - 25200d) / (Main.nightLength - 25200d))));
    }

    internal static void Draw(SpriteBatch batch, Texture2D pixel, Effect effect, Rectangle screen,
        Vector2 camera, Matrix view, float time, float density)
    {
        if (density <= 0f || screen.IsEmpty) return;

        Vector2 waterline = Vector2.Transform(new Vector2(0f, OlympusCrossing.WaterY * 16f) - camera, view);
        float top = waterline.Y - Height * view.M22;
        int start = Math.Max(screen.Top, (int)MathF.Floor(Math.Min(top, waterline.Y)));
        int end = Math.Min(screen.Bottom, (int)MathF.Ceiling(Math.Max(top, waterline.Y)));
        if (end <= start) return;

        Rectangle strip = new(screen.X, start, screen.Width, end - start);
        effect.Parameters["uFogArea"].SetValue(new Vector4(strip.X, strip.Y, strip.Width, strip.Height));
        effect.Parameters["uFogWorld"].SetValue(new Vector4(waterline.X, waterline.Y, 1f / view.M11, 1f / view.M22));
        effect.Parameters["uFogFrame"].SetValue(new Vector3(time, density, Height));
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
        try { batch.Draw(pixel, strip, new Rectangle(0, 0, 1, 1), Color.White); }
        finally { batch.End(); }
    }
}
