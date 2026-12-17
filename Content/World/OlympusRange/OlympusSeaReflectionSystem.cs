#nullable enable

using System.Reflection;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.RuntimeDetour;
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
    private const float TransmissionReach = 672f;
    private const float MaxSubmergedVortexReach = 730f;
    private Filter? _filter;
    private Hook? _sharedReflectionHook;

    public override void Load()
    {
        Asset<Effect> effect = Mod.Assets.Request<Effect>("Assets/Shaders/OlympusSeaReflection",
            AssetRequestMode.ImmediateLoad);
        _filter = new Filter(new ReflectionShader(effect), EffectPriority.High);
        Filters.Scene[FilterKey] = _filter;
    }

    public override void PostSetupContent() => HookSharedReflection();

    public override void PostUpdateEverything()
    {
        bool visible = !Main.gameMenu && !Main.mapFullscreen && OlympusCrossing.Active && Lighting.NotRetro &&
            SurfaceInRange();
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
        _sharedReflectionHook?.Dispose();
        _sharedReflectionHook = null;
    }

    private void HookSharedReflection()
    {
        if (!ModLoader.TryGetMod("LuxSR", out Mod sr))
            return;

        // LuxSR's flat liquid mask cannot follow the crossing's raised surface.
        MethodInfo? prepare = sr.Code.GetType("LuxSR.Common.Graphics.Post.LiquidReflectionEffect")?.GetMethod(
            "Prepare", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
            null, [typeof(GraphicsDevice)], null);
        if (prepare?.ReturnType != typeof(bool))
        {
            Mod.Logger.Warn("Could not locate the LuxSR liquid reflection pass for the Olympus crossing.");
            return;
        }

        try
        {
            _sharedReflectionHook = new Hook(prepare, SkipSharedReflectionInCrossing);
        }
        catch (Exception error)
        {
            Mod.Logger.Warn("Could not hook the LuxSR liquid reflection pass for the Olympus crossing.", error);
        }
    }

    private static bool SkipSharedReflectionInCrossing(Func<GraphicsDevice, bool> orig, GraphicsDevice device) =>
        !OlympusCrossing.Active && orig(device);

    private void Deactivate()
    {
        if (_filter?.IsActive() == true)
            Filters.Scene.Deactivate(FilterKey);
    }

    private static float SurfaceOnScreen(Matrix view) => Vector2.Transform(
        new Vector2(0f, OlympusCrossingWaterDepth.SurfaceWorldY) - Main.screenPosition, view).Y;

    private static bool SurfaceInRange()
    {
        Matrix view = Main.GameViewMatrix.ZoomMatrix;
        float surface = SurfaceOnScreen(view);
        float reach = OlympusCrossingIncidents.Current.IsLargeSpout ? MaxSubmergedVortexReach : TransmissionReach;
        return surface < Main.screenHeight + OlympusStormSea.MaxLift * view.M22 &&
            surface > -reach * view.M22;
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
            bool valid = OlympusCrossing.Active && !Main.gameMenu && !Main.mapFullscreen && !Main.drawToScreen &&
                water is { IsDisposed: false } && tiles is { IsDisposed: false };
            Texture2D waterMask = valid ? water! : TextureAssets.MagicPixel.Value;
            Texture2D tileMask = valid ? tiles! : TextureAssets.MagicPixel.Value;
            UseImage(waterMask, 0, SamplerState.PointClamp);
            UseImage(tileMask, 1, SamplerState.PointClamp);
            UseImage(valid ? ProceduralNoises.WavyBlotchNoise : TextureAssets.MagicPixel.Value, 2, SamplerState.LinearWrap);

            Player player = Main.LocalPlayer;
            var incident = OlympusCrossingIncidents.Current;
            float night = OlympusCrossing.NightAmount();
            float wind = valid ? OlympusCrossing.WindAt(player.Center.X / 16f) : 0f;
            float flash = valid ? player.GetModPlayer<OlympusCrossingWeather>().GetRainEvent().Flash *
                VfxSystem.Settings.FlashGain : 0f;
            Shader.Parameters["uSceneSize"].SetValue(new Vector2(Main.screenWidth, Main.screenHeight));
            Shader.Parameters["uWaterUV"].SetValue(MaskTransform(inverse, waterMask, Main.sceneWaterPos));
            Shader.Parameters["uTileUV"].SetValue(MaskTransform(inverse, tileMask, Main.sceneTilePos));
            Shader.Parameters["uReflection"].SetValue(new Vector4(SurfaceOnScreen(view), view.M22, night, Main.GlobalTimeWrappedHourly));
            Shader.Parameters["uConditions"].SetValue(new Vector3(wind, flash, valid ? 1f : 0f));
            Shader.Parameters["uTransmissionReach"].SetValue(TransmissionReach);
            Shader.Parameters["uLiquidFadeDepth"].SetValue((float)OlympusCrossingWaterDepth.LiquidFadeDepth);
            Shader.Parameters["uWorldX"].SetValue(new Vector2(inverse.M11, inverse.M41 + Main.screenPosition.X));
            Shader.Parameters["uStormRange"].SetValue(OlympusCrossing.StormWorldRange);
            Shader.Parameters["uTyphoonCoverage"].SetValue(incident.TyphoonCoverage());
            Shader.Parameters["uTyphoonRange"].SetValue(OlympusCrossingIncidents.TyphoonRange);
            Shader.Parameters["uWaveFrequency"].SetValue(OlympusStormSea.Frequency);
            Shader.Parameters["uWaveHeight"].SetValue(OlympusStormSea.Height);
            Shader.Parameters["uWavePhase"].SetValue(OlympusStormSea.Phases);
            Shader.Parameters["uWaveShape"].SetValue(OlympusStormSea.Shape);
            Shader.Parameters["uBoatWaveBreak"].SetValue(OlympusStormSea.RecentBoatImpact?.BreakParameters ?? Vector4.Zero);
            Vector4 vortex = valid
                ? OlympusWaterspoutFog.SubmergedVortex(incident, player.Center.X, Main.screenWidth * Math.Abs(inverse.M11))
                : Vector4.Zero;
            Shader.Parameters["uSpoutVortex"].SetValue(vortex);
            Shader.Parameters["uSpoutVortexReach"].SetValue(vortex.Z > 0f
                ? Math.Clamp(246f + vortex.Y * .96f, 280f, MaxSubmergedVortexReach) * (incident.IsLargeSpout ? 1f : .67f)
                : 0f);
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
