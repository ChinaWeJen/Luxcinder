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
using Shore = Luxcinder.Content.World.OlympusRange.OlympusLayeredSea.Shore;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusSeaReflectionSystem : ModSystem
{
    private const string FilterKey = "Luxcinder:OlympusSeaReflection";
    internal const float TransmissionReach = 672f;
    private const float MaxSubmergedVortexReach = 730f;
    private Filter? _filter;
    private Hook? _sharedReflectionHook;
    private Asset<Effect>? _surfaceEffect;
    private readonly OlympusLayeredSea _layeredSea = new();
    private MoonFrame? _moon;

    private readonly record struct MoonFrame(Texture2D Texture, Vector2 Center, float Diameter, Vector4 Frame,
        Vector3 Tint, float Light, uint Tick);

    internal bool DrawsTransmittedLight => _filter?.IsActive() == true &&
        CanRenderSurface(Main.waterTarget, Main.instance?.tileTarget);

    private static bool CanRenderSurface(RenderTarget2D? water, RenderTarget2D? tiles, Shore shore = Shore.Crossing) =>
        !Main.gameMenu && !Main.mapFullscreen && !Main.drawToScreen &&
        (shore != Shore.Crossing || OlympusDarkSea.WaterBlend(Main.LocalPlayer.Center.X) > 0f) &&
        Lighting.NotRetro && water is { IsDisposed: false } && tiles is { IsDisposed: false };

    public override void Load()
    {
        _surfaceEffect = Mod.Assets.Request<Effect>("Assets/Shaders/OlympusSeaReflection",
            AssetRequestMode.ImmediateLoad);
        _filter = new Filter(new ReflectionShader(_surfaceEffect, this), EffectPriority.High);
        Filters.Scene[FilterKey] = _filter;
    }

    [System.Diagnostics.CodeAnalysis.MemberNotNullWhen(true, nameof(_surfaceEffect))]
    internal bool DrawsLayeredCrossing => OlympusLayeredSea.Enabled && _surfaceEffect is { IsLoaded: true } &&
        CanRenderSurface(Main.waterTarget, Main.instance?.tileTarget);

    internal float WakeProjectionAt(float worldX)
    {
        if (!OlympusLayeredSea.Enabled || _surfaceEffect is not { IsLoaded: true }) return 0f;
        Shore shore = GetShore(out _);
        return CanRenderSurface(Main.waterTarget, Main.instance?.tileTarget, shore)
            ? OlympusLayeredSea.VisualGain(worldX, shore) : 0f;
    }

    internal void DrawBehindHull(SpriteBatch batch)
    {
        if (!DrawsLayeredCrossing) return;

        float waterline = OlympusDarkSeaWaterDepth.SurfaceWorldY;
        Effect effect = _surfaceEffect.Value;
        ConfigureSurface(effect, Main.GameViewMatrix.ZoomMatrix, waterline, Shore.Crossing, valid: true);
        OlympusBoatLanterns.Apply(effect, waterline);
        _layeredSea.DrawBehindHull(batch, effect, ProceduralNoises.WavyBlotchNoise, waterline);
    }

    public override void PostSetupContent() => HookSharedReflection();

    public override void PostUpdateEverything()
    {
        Shore shore = GetShore(out float waterline);
        bool visible = CanRenderSurface(Main.waterTarget, Main.instance?.tileTarget, shore) && SurfaceInRange(shore, waterline);
        if (visible && _filter?.IsActive() == false)
            Filters.Scene.Activate(FilterKey);
        else if (!visible)
            Deactivate();
    }

    public override void OnWorldUnload()
    {
        Deactivate();
        _layeredSea.Reset();
        _moon = null;
    }

    public override void Unload()
    {
        Deactivate();
        _layeredSea.Dispose();
        _filter = null;
        _surfaceEffect = null;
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
            Mod.Logger.Warn("Could not locate the LuxSR liquid reflection pass for the Dark Sea.");
            return;
        }

        try
        {
            _sharedReflectionHook = new Hook(prepare, SkipSharedReflectionInCrossing);
        }
        catch (Exception error)
        {
            Mod.Logger.Warn("Could not hook the LuxSR liquid reflection pass for the Dark Sea.", error);
        }
    }

    private static bool SkipSharedReflectionInCrossing(Func<GraphicsDevice, bool> orig, GraphicsDevice device)
    {
        Shore shore = GetShore(out float waterline);
        // The projected surface fades to zero at the gates. Keep LuxSR's full-strength
        // sun reflection from switching on just for that short stretch of native water.
        if (shore == Shore.Crossing && !Main.gameMenu && OlympusVoyageSea.Active &&
            OlympusLayeredSea.Enabled && Main.LocalPlayer.GetModPlayer<OlympusVoyagePlayer>().AtHelm &&
            SurfaceInRange(shore, waterline))
            return false;

        return !(CanRenderSurface(Main.waterTarget, Main.instance?.tileTarget, shore) &&
            SurfaceInRange(shore, waterline)) && orig(device);
    }

    private void Deactivate()
    {
        if (_filter?.IsActive() == true)
            Filters.Scene.Deactivate(FilterKey);
    }

    private static float SurfaceOnScreen(Matrix view, float waterline) =>
        Vector2.Transform(new Vector2(0f, waterline) - Main.screenPosition, view).Y;

    private static Shore GetShore(out float waterline)
    {
        waterline = OlympusDarkSeaWaterDepth.SurfaceWorldY;
        if (Main.gameMenu || !OlympusLayeredSea.Enabled) return Shore.Crossing;

        if (OlympusLayeredSea.MountainCoast && MountainCoastInView())
        {
            waterline = OlympusIsland.SeaLevel * 16f + 2f;
            return Shore.Mountain;
        }

        Player player = Main.LocalPlayer;
        if (OlympusMainlandSea.IsNearEastOcean(player) &&
            player.GetModPlayer<OlympusVoyagePlayer>().MainlandWaterline is float nativeWaterline)
        {
            waterline = nativeWaterline;
            return Shore.Mainland;
        }

        return Shore.Crossing;
    }

    private static bool MountainCoastInView()
    {
        Matrix inverse = Matrix.Invert(Main.GameViewMatrix.ZoomMatrix);
        float left = Main.screenPosition.X + inverse.M41;
        return OlympusLayeredSea.MountainInView(left, left + Main.screenWidth * inverse.M11);
    }

    private static bool SurfaceInRange(Shore shore, float waterline)
    {
        Matrix view = Main.GameViewMatrix.ZoomMatrix;
        float surface = SurfaceOnScreen(view, waterline);
        float reach = shore != Shore.Crossing ? OlympusLayeredSea.Reach :
            OlympusDarkSeaIncidents.Current.IsLargeSpout ? MaxSubmergedVortexReach : TransmissionReach;
        return surface < Main.screenHeight + OlympusStormSea.MaxLift * view.M22 &&
            surface > -reach * view.M22;
    }

    internal void ObserveMoon(Main.SceneArea scene, Color tint)
    {
        // Keep the reflected image on the orbit and atlas frame drawn by Main.DrawSunAndMoon.
        int moonType = Math.Clamp(Main.moonType, 0, TextureAssets.Moon.Length - 1);
        Texture2D normal = TextureAssets.Moon[moonType].Value;
        bool smile = WorldGen.drunkWorldGen;
        Texture2D texture = smile ? TextureAssets.SmileyMoon.Value : Main.pumpkinMoon ? TextureAssets.PumpkinMoon.Value :
            Main.snowMoon ? TextureAssets.SnowMoon.Value : normal;
        double night = Main.time / Main.nightLength;
        double arc = (2d * night - 1d) * (2d * night - 1d);
        var position = new Vector2((int)(night * (scene.totalWidth + normal.Width * 2f)) - normal.Width,
            (int)(scene.bgTopY + 180d + 250d * arc) + Main.moonModY);
        Matrix background = Main.BackgroundViewMatrix.ZoomMatrix;
        Vector2 center = Vector2.Transform(position + scene.SceneLocalScreenPositionOffset, background);
        float scale = (float)(1.2d - arc * .4d) * Main.ForcedMinimumZoom;
        float rotation = (float)night * 2f - 7.3f;
        if (smile) rotation = rotation * .5f + MathHelper.Pi;
        float frameHeight = (smile ? texture.Height : texture.Width) / (float)texture.Height;
        float frameTop = smile ? 0f : Math.Clamp(Main.moonPhase, 0, 7) * frameHeight;
        float clear = Math.Max(0f, 1f - Main.cloudAlpha * 1.5f * Main.atmo);
        float phase = OlympusRangeSky.Moonlight;
        _moon = new MoonFrame(texture, center, texture.Width * scale * background.M11,
            new Vector4(MathF.Cos(rotation), MathF.Sin(rotation), frameTop, frameHeight),
            tint.ToVector3() * clear, phase, Main.GameUpdateCount);
    }

    private void ConfigureMoon(Effect effect, Matrix view, float waterline, bool valid)
    {
        if (valid && !Main.dayTime && _moon is { } moon && moon.Tick == Main.GameUpdateCount &&
            SurfaceOnScreen(view, waterline) > moon.Center.Y - moon.Diameter * .5f)
        {
            Matrix inverse = Matrix.Invert(view);
            Vector2 world = Vector2.Transform(moon.Center, inverse) + Main.screenPosition;
            effect.Parameters["uMoonWater"].SetValue(new Vector4(world.X, waterline - world.Y,
                moon.Diameter * inverse.M11, moon.Light));
            effect.Parameters["uMoonFrame"].SetValue(moon.Frame);
            effect.Parameters["uMoonTint"].SetValue(moon.Tint);
            effect.Parameters["uMoonDisc"].SetValue(moon.Texture);
        }
        else
        {
            effect.Parameters["uMoonWater"].SetValue(Vector4.Zero);
            effect.Parameters["uMoonDisc"].SetValue(TextureAssets.MagicPixel.Value);
        }
    }

    // Both passes shade the same sea. Only the foreground pass has access to the scene and liquid masks.
    private void ConfigureSurface(Effect effect, Matrix view, float waterline, Shore shore, bool valid)
    {
        Player player = Main.LocalPlayer;
        bool native = shore != Shore.Crossing;
        float night = OlympusDarkSea.NightAmount();
        float wind = valid ? OlympusDarkSea.WindAt(player.Center.X / 16f) : 0f;
        var weather = valid ? player.GetModPlayer<OlympusDarkSeaWeather>().GetRainEvent() : default;
        float storm = valid ? OlympusDarkSeaWeather.StormAt(player.Center.X) : 0f;
        float flash = valid && !native
            ? OlympusDarkSeaWeather.LightningFlash(weather.Flash * storm, OlympusDarkSeaWeather.SpoutCoverAt(player.Center.X))
            : weather.Flash * storm * VfxSystem.Settings.FlashGain;
        effect.Parameters["uReflection"].SetValue(new Vector3(SurfaceOnScreen(view, waterline), view.M22, night));
        effect.Parameters["uConditions"].SetValue(new Vector3(Math.Abs(wind), flash,
            valid ? (native ? 1f : OlympusDarkSea.WaterBlend(player.Center.X)) : 0f));
        effect.Parameters["uRain"].SetValue(valid ? new Vector3(OlympusDarkSeaWeather.PreviewRain,
            OlympusDarkSeaWeather.DownpourAt(player.Center.X, weather.Gust), OlympusDarkSea.StormIntensity) : Vector3.Zero);
        double seconds = Main.GameUpdateCount / 60d;
        effect.Parameters["uSurfaceFlow"].SetValue(new Vector4((float)(seconds * -.019d % 1d),
            (float)(seconds * .027d % 1d), (float)(seconds * .66d % Math.Tau), (float)(seconds * 1.27d % Math.Tau)));
        float timeOfDay = (float)(Main.time / (Main.dayTime ? Main.dayLength : Main.nightLength));
        float lightDirection = MathHelper.Lerp(-.8f, .8f, MathHelper.Clamp(timeOfDay, 0f, 1f));
        float warmth = Main.dayTime ? night * (1f - Math.Min(.6f, storm)) : 0f;
        if (valid && !native && OlympusDarkSeaIncidents.Current.TryStormWind(player.Center.X, out float gale, out float gust))
            wind = MathHelper.Lerp(wind, gale, MathHelper.Clamp(gust, 0f, 1f));
        float centerX = Main.screenPosition.X + Main.screenWidth * .5f;
        effect.Parameters["uSeaView"].SetValue(new Vector2(centerX, OlympusLayeredSea.HorizonDistance));
        effect.Parameters["uSeaLight"].SetValue(new Vector4(lightDirection, warmth,
            shore == Shore.Mountain ? OlympusConnectedIsland.OffshoreExtension * 16f : 0f, wind));
        effect.Parameters["uMoonlight"].SetValue(OlympusRangeSky.Moonlight);
        ConfigureMoon(effect, view, waterline, valid);
        effect.Parameters["uWaveHeight"].SetValue(OlympusStormSea.Height);
        effect.Parameters["uWavePhase"].SetValue(OlympusStormSea.Phases);
        effect.Parameters["uSurfaceColor"].SetValue(OlympusDarkSeaWaterDepth.SurfaceColor(night,
            valid && !native ? OlympusDarkSeaWeather.StormAt(centerX) : 0f));
    }

    private sealed class ReflectionShader(Asset<Effect> effect, OlympusSeaReflectionSystem owner) : ScreenShaderData(effect, "ReflectionPass")
    {
        public override void Apply()
        {
            // Scene filters process an upright capture, including when the player's gravity is inverted.
            Matrix view = Main.GameViewMatrix.ZoomMatrix;
            Matrix inverse = Matrix.Invert(view);
            RenderTarget2D? water = Main.waterTarget;
            RenderTarget2D? tiles = Main.instance?.tileTarget;
            Shore shore = GetShore(out float waterline);
            bool native = shore != Shore.Crossing;
            bool valid = CanRenderSurface(water, tiles, shore);
            Texture2D waterMask = valid ? water! : TextureAssets.MagicPixel.Value;
            Texture2D tileMask = valid ? tiles! : TextureAssets.MagicPixel.Value;
            UseImage(waterMask, 0, SamplerState.PointClamp);
            UseImage(tileMask, 1, SamplerState.PointClamp);
            UseImage(valid ? ProceduralNoises.WavyBlotchNoise : TextureAssets.MagicPixel.Value, 2, SamplerState.LinearWrap);

            Player player = Main.LocalPlayer;
            var incident = OlympusDarkSeaIncidents.Current;
            owner.ConfigureSurface(Shader, view, waterline, shore, valid);
            Shader.Parameters["uSceneSize"].SetValue(new Vector2(Main.screenWidth, Main.screenHeight));
            Shader.Parameters["uWaterUV"].SetValue(MaskTransform(inverse, waterMask, Main.sceneWaterPos));
            Shader.Parameters["uTileUV"].SetValue(MaskTransform(inverse, tileMask, Main.sceneTilePos));
            // Wrap each repeating coordinate at its own period before converting to GPU floats.
            double seconds = Main.GameUpdateCount / 60d;
            Shader.Parameters["uTransmissionFlow"].SetValue(new Vector2((float)(seconds * -.006d % 1d),
                (float)(seconds * .011d % 1d)));
            float left = Main.screenPosition.X + inverse.M41;
            GraphicsDevice device = Main.spriteBatch.GraphicsDevice;
            Vector4 surfaceProfile = Vector4.Zero;
            Texture2D profile = TextureAssets.MagicPixel.Value;
            bool layered = valid && OlympusLayeredSea.Enabled;
            if (layered)
                profile = owner._layeredSea.Sample(device, left, left + Main.screenWidth * inverse.M11, shore, waterline, out surfaceProfile);
            Shader.Parameters["uSeaProfile"].SetValue(surfaceProfile);
            Shader.Parameters["uTransmissionReach"].SetValue(TransmissionReach);
            Shader.Parameters["uLiquidFadeDepth"].SetValue((float)OlympusDarkSeaWaterDepth.LiquidFadeDepth);
            Shader.Parameters["uWorldX"].SetValue(new Vector2(inverse.M11, inverse.M41 + Main.screenPosition.X));
            OlympusBoatLanterns.Apply(Shader, native ? waterline : null);
            Shader.Parameters["uStormRange"].SetValue(OlympusDarkSea.StormWorldRange);
            Shader.Parameters["uTyphoonEye"].SetValue(incident.TyphoonEye);
            Shader.Parameters["uTyphoonEyeRange"].SetValue(OlympusDarkSeaIncidents.TyphoonEyeRange);
            Shader.Parameters["uWaveFrequency"].SetValue(OlympusStormSea.Frequency);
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
            device.Textures[4] = profile;
            device.SamplerStates[4] = SamplerState.LinearClamp;
        }

        private static Vector4 MaskTransform(Matrix inverse, Texture2D texture, Vector2 origin)
        {
            Vector2 offset = new Vector2(inverse.M41, inverse.M42) + Main.screenPosition - origin;
            return new Vector4(inverse.M11 / texture.Width, inverse.M22 / texture.Height,
                offset.X / texture.Width, offset.Y / texture.Height);
        }
    }
}
