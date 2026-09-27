using Luxcinder.Assets.Register;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Luxcinder.Common.Graphics;

public static class RuinsRewardGlow
{
    private static readonly UISoftCenterGlowSettings Settings = UISoftCenterGlowSettings.CreateSubtle();

    public static void Draw(
        SpriteBatch spriteBatch,
        Vector2 worldPosition,
        float intensity,
        Color primaryColor,
        Color accentColor)
    {
        Vector2 position = worldPosition - Main.screenPosition;
        if (!Main.drawToScreen)
            position += new Vector2(Main.offScreenRange);

        Rectangle area = new((int)position.X - 19, (int)position.Y - 18, 38, 36);
        UISoftCenterGlowEffect.Draw(
            spriteBatch,
            LuxTexture.Particle_ShinyOrb.Value,
            area,
            Main.GlobalTimeWrappedHourly,
            intensity,
            primaryColor,
            accentColor,
            Settings);
    }
}
