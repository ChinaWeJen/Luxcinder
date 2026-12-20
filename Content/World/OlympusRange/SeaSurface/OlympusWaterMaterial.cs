using Luxcinder.Assets.Register;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusWaterMaterial
{
    internal static void SetSurface(Effect effect, GraphicsDevice device, Matrix view, Texture2D profile,
        Vector4 surface, Vector3 ripple, float night)
    {
        Matrix projection = Matrix.CreateOrthographicOffCenter(0, device.Viewport.Width, device.Viewport.Height, 0, 0, 1);
        effect.Parameters["uViewProjection"].SetValue(view * projection);
        effect.Parameters["uSurfaceProfile"].SetValue(profile);
        effect.Parameters["uSurface"].SetValue(surface);
        effect.Parameters["uRipple"].SetValue(ripple);
        effect.Parameters["uWaterColor"].SetValue(Color.Lerp(new Color(39, 109, 139), new Color(10, 30, 55), night).ToVector3());
        effect.Parameters["uDaylight"].SetValue(MathHelper.Lerp(1f, .28f, night));
        double seconds = Main.GameUpdateCount / 60d;
        effect.Parameters["uFlowScroll"].SetValue(new Vector4((float)(seconds * -.034d % 1d),
            (float)(seconds * .021d % 1d), (float)(seconds * .019d % 1d), (float)(seconds * -.028d % 1d)));
    }

    internal static void SetUnderwater(Effect effect, Texture2D texture, Vector2 axis, bool flipped = false)
    {
        effect.CurrentTechnique = effect.Techniques["Underwater"];
        effect.Parameters["uWaterFlow"].SetValue(ProceduralNoises.WavyBlotchNoise);
        effect.Parameters["uFilteredBuilding"].SetValue(texture);
        effect.Parameters["uCaptureSize"].SetValue(new Vector2(flipped ? -texture.Width : texture.Width, texture.Height));
        effect.Parameters["uCaptureAxis"].SetValue(axis);
    }
}
