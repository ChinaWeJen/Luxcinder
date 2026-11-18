using System;
using Luxcinder.Assets.Register;
using Luxcinder.Core.Primitives.Trail;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;

namespace Luxcinder.Common.Graphics;

internal static class FlowTrailRenderer
{
    internal static void Draw(Projectile projectile, Asset<Texture2D> texture, Color color,
        float width = 1f, float opacity = 1f, float offset = 1f, float textureLength = 50f)
    {
        if (Main.dedServ || texture == null || projectile == null) return;
        VfxSettings settings = VfxSystem.Settings;
        if (settings.Intensity <= 0f) return;
        Texture2D image = texture.Value;
        Effect effect = LuxShader.StandardFlowShader;
        if (image == null || image.IsDisposed || effect == null || effect.IsDisposed) return;
        TrailDrawDate[] geometry = FlowTrailGeometry.Build(projectile.Center, projectile.oldPos,
            projectile.Size * 0.5f, color, 8f * width * projectile.scale, offset,
            Math.Max(96f, projectile.velocity.Length() * 4f), settings.Profile.TrailStride);
        if (geometry.Length < 3 || !StandardFlowEffect.TryConfigure(effect,
            new Vector2(image.Width, image.Height), new Vector2(textureLength, image.Height),
            Main.GlobalTimeWrappedHourly * -55.2f,
            color.ToVector4() * MathHelper.Clamp(opacity * projectile.Opacity, 0f, 1f) * settings.Intensity)) return;
        effect.CurrentTechnique.Passes[StandardFlowEffect.PassName].Apply();
        TrailRender.DrawTrail(geometry, new DrawSetting(image, true, false));
    }
}
