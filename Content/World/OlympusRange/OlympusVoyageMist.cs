using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusVoyageMist
{
    internal const double CloseSeconds = 1.16;
    internal const double RevealSeconds = 1.54;
    internal const float DefaultHorizon = .537f;

    internal static float Coverage(double closing, double? revealing) => revealing is double elapsed
        ? MathHelper.SmoothStep(1f, 0f, (float)(elapsed / RevealSeconds))
        : MathHelper.SmoothStep(0f, 1f, (float)(closing / CloseSeconds));

    internal static void Draw(SpriteBatch batch, Texture2D pixel, Effect mist, Rectangle screen,
        float time, bool westbound, float coverage, bool revealing, float horizon = DefaultHorizon,
        bool fogOnly = false)
    {
        if (screen.IsEmpty || coverage <= 0f) return;
        mist.Parameters["uVoyage"].SetValue(new Vector4(time, westbound ? -1f : 1f, coverage, revealing ? -1f : 1f));
        mist.Parameters["uScreen"].SetValue(new Vector2(screen.Width, screen.Height));
        mist.Parameters["uHorizon"].SetValue(horizon);
        mist.Parameters["uFogOnly"].SetValue(fogOnly ? 1f : 0f);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, mist);
        try { batch.Draw(pixel, screen, Color.White); }
        finally { batch.End(); }
    }
}
