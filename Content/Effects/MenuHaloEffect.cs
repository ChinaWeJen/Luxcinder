#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics;

namespace Luxcinder.Content.Effects;

public sealed class MenuHaloEffect : ModSystem
{
    private float _intensity;
    private float _pulseSpeed;

    public override void OnWorldLoad()
    {
        _intensity = 0f;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || !Main.gameMenu || Main.menuMode != 0)
        {
            _intensity = 0f;
            return;
        }

        _intensity = Main.musicVolume * 0.8f;
        _pulseSpeed = 0.5f + _intensity * 0.3f;
    }

    private static Texture2D _noise;

    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        if (Main.dedServ || !Main.gameMenu || Main.menuMode != 0 || _intensity <= 0.1f)
            return;

        try
        {
            Texture2D noise = _noise ??= TextureCache.Get("Terraria/Images/Misc/noise");
            float pulse = 0.82f + MathF.Sin(Main.GlobalTimeWrappedHourly * _pulseSpeed) * 0.18f;
            float uiScale = Main.UIScale <= 0f ? 1f : Main.UIScale;
            var destination = new Rectangle(
                0,
                0,
                (int)MathF.Ceiling(Main.screenWidth / uiScale),
                (int)MathF.Ceiling(Main.screenHeight / uiScale));

            spriteBatch.Draw(noise, destination, Color.White * (_intensity * pulse * 0.22f));
        }
        catch
        {
        }
    }

}
