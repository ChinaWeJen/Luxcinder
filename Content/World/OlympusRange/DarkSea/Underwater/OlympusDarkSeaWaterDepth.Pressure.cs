using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed partial class OlympusDarkSeaWaterDepth
{
    private const string PressureFilterKey = "Luxcinder:OlympusDarkSeaPressure";
    private Filter _pressureFilter;
    private float _pressureShade;

    private void LoadPressureShade()
    {
        var effect = ModContent.Request<Effect>("Luxcinder/Assets/Shaders/OlympusDarkSeaPressure");
        _pressureFilter = new Filter(new ScreenShaderData(effect, "OlympusDarkSeaPressurePass"), EffectPriority.VeryHigh);
        Filters.Scene[PressureFilterKey] = _pressureFilter;
    }

    private void UpdatePressureShade(Player player, float depth)
    {
        if (Main.gameMenu || Main.mapFullscreen || !player.active || player.dead || !OlympusDarkSea.Local)
        {
            ClearPressureShade();
            return;
        }

        float target = AbyssAmount(depth) * OlympusDarkSea.WaterBlend(player.Center.X);
        _pressureShade = MathHelper.Lerp(_pressureShade, target, .075f);
        if (target == 0f && _pressureShade < .003f)
        {
            ClearPressureShade();
            return;
        }

        if (!_pressureFilter.IsActive())
            Filters.Scene.Activate(PressureFilterKey);
        _pressureFilter.GetShader().UseOpacity(_pressureShade);
    }

    private void ClearPressureShade()
    {
        _pressureShade = 0f;
        if (_pressureFilter?.IsActive() == true)
        {
            _pressureFilter.GetShader().UseOpacity(0f);
            Filters.Scene.Deactivate(PressureFilterKey);
        }
    }
}
