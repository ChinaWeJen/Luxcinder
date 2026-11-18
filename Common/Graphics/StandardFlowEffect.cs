using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics;

// Shared material contract for world trails and UI flow. Batch ownership stays
// with the caller so this material can be used in either rendering pipeline.
internal static class StandardFlowEffect
{
    internal const string PassName = "UCAStandardFlowPass";

    internal static bool TryConfigure(Effect effect, Vector2 textureSize, Vector2 targetSize,
        float time, Vector4 color, float fadeIn = 0.1f, float fadeOut = 0.8f)
        => Vfx.VfxMaterials.TryConfigureFlow(effect,textureSize,targetSize,time,color,fadeIn,fadeOut);
}
