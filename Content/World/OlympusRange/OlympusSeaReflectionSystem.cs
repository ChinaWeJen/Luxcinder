#nullable enable

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusSeaReflectionSystem : ModSystem
{
    private const string FilterKey = "Luxcinder:OlympusSeaReflection";
    private Filter? _filter;

    public override void Load()
    {
        Asset<Effect> effect = Mod.Assets.Request<Effect>("Assets/Shaders/OlympusSeaReflection",
            AssetRequestMode.ImmediateLoad);
        _filter = new Filter(new ReflectionShader(effect), EffectPriority.High);
        Filters.Scene[FilterKey] = _filter;
    }

    public override void PostUpdateEverything()
    {
        bool visible = !Main.gameMenu && OlympusCrossing.Active && Lighting.NotRetro &&
            OlympusSeawaterSystem.NightAmount() > 0.01f;
        if (visible && _filter?.IsActive() == false)
            Filters.Scene.Activate(FilterKey);
        else if (!visible)
            Deactivate();
    }

    public override void OnWorldUnload() => Deactivate();

    public override void Unload()
    {
        Deactivate();
        _filter = null;
    }

    private void Deactivate()
    {
        if (_filter?.IsActive() == true)
            Filters.Scene.Deactivate(FilterKey);
    }

    private sealed class ReflectionShader(Asset<Effect> effect) : ScreenShaderData(effect, "ReflectionPass")
    {
        public override void Apply()
        {
            // Scene filters process an upright capture, including when the player's gravity is inverted.
            Matrix view = Main.GameViewMatrix.ZoomMatrix;
            Matrix inverse = Matrix.Invert(view);
            RenderTarget2D? water = Main.waterTarget;
            RenderTarget2D? tiles = Main.instance?.tileTarget;
            float night = OlympusCrossing.Active && !Main.drawToScreen &&
                water is { IsDisposed: false } && tiles is { IsDisposed: false }
                ? OlympusSeawaterSystem.NightAmount()
                : 0f;
            Texture2D waterMask = night > 0f && water != null ? water : TextureAssets.MagicPixel.Value;
            Texture2D tileMask = night > 0f && tiles != null ? tiles : TextureAssets.MagicPixel.Value;
            UseImage(waterMask, 0, SamplerState.PointClamp);
            UseImage(tileMask, 1, SamplerState.PointClamp);

            Vector2 seaLine = Vector2.Transform(new Vector2(0f, OlympusCrossing.WaterY * 16f) - Main.screenPosition, view);
            Shader.Parameters["uSceneSize"].SetValue(new Vector2(Main.screenWidth, Main.screenHeight));
            Shader.Parameters["uWaterUV"].SetValue(MaskTransform(inverse, waterMask, Main.sceneWaterPos));
            Shader.Parameters["uTileUV"].SetValue(MaskTransform(inverse, tileMask, Main.sceneTilePos));
            Shader.Parameters["uReflection"].SetValue(new Vector4(seaLine.Y, view.M22, night, Main.GlobalTimeWrappedHourly));
            Shader.Parameters["uWorldX"].SetValue(new Vector2(inverse.M11, inverse.M41 + Main.screenPosition.X));
            base.Apply();
        }

        private static Vector4 MaskTransform(Matrix inverse, Texture2D texture, Vector2 origin)
        {
            Vector2 offset = new Vector2(inverse.M41, inverse.M42) + Main.screenPosition - origin;
            return new Vector4(inverse.M11 / texture.Width, inverse.M22 / texture.Height,
                offset.X / texture.Width, offset.Y / texture.Height);
        }
    }
}
