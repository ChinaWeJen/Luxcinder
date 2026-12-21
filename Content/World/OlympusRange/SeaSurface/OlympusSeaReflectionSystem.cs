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
    private GraphicsDevice? _preparedDevice;
    private MoonFrame? _moon;

    private readonly record struct MoonFrame(Texture2D Texture, Vector2 Center, float Diameter, Vector4 Frame,
        Vector3 Tint, float Light, float CloudTransmission, uint Tick);

    internal bool DrawsTransmittedLight => _filter?.IsActive() == true &&
        CanRenderSurface(Main.waterTarget, Main.instance?.tileTarget);

    private static bool CanRenderSurface(RenderTarget2D? water, RenderTarget2D? tiles, Shore shore = Shore.Crossing) =>
        !Main.gameMenu && !Main.mapFullscreen && !Main.drawToScreen &&
        (shore != Shore.Crossing || OlympusDarkSea.Local &&
            (OlympusLayeredSea.Enabled || OlympusDarkSea.WaterBlend(Main.LocalPlayer.Center.X) > 0f)) &&
        Lighting.NotRetro && water is { IsDisposed: false } && tiles is { IsDisposed: false };

    public override void Load()
    {
        _surfaceEffect = Mod.Assets.Request<Effect>("Assets/Shaders/OlympusSeaReflection",
            AssetRequestMode.ImmediateLoad);
        _filter = new Filter(new ReflectionShader(_surfaceEffect, this), EffectPriority.High);
        Filters.Scene[FilterKey] = _filter;
    }

    internal void PrepareCoast()
    {
        // Loading an Effect does not build the driver's sprite pipelines. Submit
        // each pass once during world entry, before the first interactive frame.
        Main.QueueMainThreadAction(() =>
        {
            if (!OlympusMainWorld.Active || _surfaceEffect == null || _filter == null || !Lighting.NotRetro) return;
            GraphicsDevice device = Main.instance.GraphicsDevice;
            if (_preparedDevice == device) return;
            var targets = device.GetRenderTargets();
            var viewport = device.Viewport;
            using var target = new RenderTarget2D(device, 1, 1);
            var batch = Main.spriteBatch;
            try
            {
                device.SetRenderTarget(target);
                bool layered = OlympusLayeredSea.Enabled;
                if (layered)
                {
                    DrawPass(_surfaceEffect.Value, "OlympusFarSea");
                    DrawPass(Mod.Assets.Request<Effect>("Assets/Shaders/OlympusNightSeaFog",
                        AssetRequestMode.ImmediateLoad).Value, "OlympusDistantSeaFog");
                }
                Effect storm = Mod.Assets.Request<Effect>("Assets/Shaders/OlympusStormSky",
                    AssetRequestMode.ImmediateLoad).Value;
                DrawPass(storm, layered ? "ProjectedStormSky" : "OlympusStormSky");
                DrawPass(storm, layered ? "ProjectedStormAir" : "StormAir");
                DrawPass(storm, layered ? "ProjectedStormClouds" : "StormClouds");
                DrawFilter(_filter);
                DrawFilter(Filters.Scene[OlympusDarkSeaRain.FogFilterKey]);
                _preparedDevice = device;
            }
            catch (Exception error)
            {
                Mod.Logger.Warn("Could not prepare ocean shaders during world entry.", error);
            }
            finally
            {
                device.SetRenderTargets(targets);
                device.Viewport = viewport;
            }

            void DrawFilter(Filter filter)
            {
                batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend);
                try
                {
                    filter.Apply();
                    batch.Draw(TextureAssets.MagicPixel.Value, Vector2.Zero, new Rectangle(0, 0, 1, 1),
                        Color.White, 0f, Vector2.Zero, 1.0f, SpriteEffects.None, 0f);
                }
                finally { batch.End(); }
            }

            void DrawPass(Effect effect, string technique)
            {
                var previous = effect.CurrentTechnique;
                try
                {
                    effect.CurrentTechnique = effect.Techniques[technique];
                    batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                        DepthStencilState.None, RasterizerState.CullNone, effect);
                    try
                    {
                        batch.Draw(TextureAssets.MagicPixel.Value, Vector2.Zero, new Rectangle(0, 0, 1, 1),
                            Color.White, 0f, Vector2.Zero, 1.0f, SpriteEffects.None, 0f);
                    }
                    finally { batch.End(); }
                }
                finally { effect.CurrentTechnique = previous; }
            }
        });
    }

    internal bool DrawsLayeredCrossing => OlympusLayeredSea.Enabled && _surfaceEffect is { IsLoaded: true } &&
        CanRenderSurface(Main.waterTarget, Main.instance?.tileTarget);

    internal float? CoastBackdropBlend()
    {
        if (!OlympusLayeredSea.Enabled || _surfaceEffect is not { IsLoaded: true })
            return null;

        Shore shore = GetShore(out _);
        bool coastal = shore is Shore.Mainland or Shore.Mountain ||
            OlympusMainWorld.Active && shore == Shore.Crossing && OlympusDarkSea.Local;
        return coastal && CanRenderSurface(Main.waterTarget, Main.instance?.tileTarget, shore)
            ? OlympusLayeredSea.VisualGain(Main.LocalPlayer.Center.X, shore)
            : null;
    }

    internal float WakeProjectionAt(float worldX)
    {
        if (!OlympusLayeredSea.Enabled || _surfaceEffect is not { IsLoaded: true }) return 0f;
        Shore shore = GetShore(out _);
        return CanRenderSurface(Main.waterTarget, Main.instance?.tileTarget, shore)
            ? OlympusLayeredSea.VisualGain(worldX, shore) : 0f;
    }

    internal void DrawBehindHull(SpriteBatch batch)
    {
        if (!OlympusLayeredSea.Enabled || _surfaceEffect is not { IsLoaded: true }) return;
        Shore shore = GetShore(out float waterline);
        if (shore == Shore.LampWater || !CanRenderSurface(Main.waterTarget, Main.instance?.tileTarget, shore)) return;
        Effect effect = _surfaceEffect.Value;
        ConfigureSurface(effect, Main.GameViewMatrix.ZoomMatrix, waterline, shore, valid: true);
        OlympusSeaSurfaceLighting.Apply(effect, waterline);
        _layeredSea.DrawBehindHull(batch, effect, ProceduralNoises.WavyBlotchNoise, waterline, shore);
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
        return !(shore != Shore.LampWater && CanRenderSurface(Main.waterTarget, Main.instance?.tileTarget, shore) &&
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
        if (Main.gameMenu) return Shore.Crossing;

        // One projection, world-space phase and mask for the entire strait,
        // including columns on the other side of either regional boundary.
        if (OlympusMainWorld.Active && OlympusLayeredSea.Enabled)
        {
            if (OlympusDarkSea.Local) return Shore.Crossing;
            Matrix inverse = Matrix.Invert(Main.GameViewMatrix.ZoomMatrix);
            float left = Main.screenPosition.X + inverse.M41;
            if (left < OlympusIsland.PierWestX &&
                left + Main.screenWidth * inverse.M11 > (OlympusMainWorld.SeaStart - 280f) * 16f)
                return Shore.Mainland;
        }

        if (OlympusLayeredSea.Enabled && OlympusLayeredSea.MountainCoast && MountainCoastInView())
        {
            waterline = OlympusIsland.SeaLevel * 16f + 2f;
            return Shore.Mountain;
        }

        Player player = Main.LocalPlayer;
        if (OlympusLayeredSea.Enabled)
        {
            Matrix inverse = Matrix.Invert(Main.GameViewMatrix.ZoomMatrix);
            float right = Main.screenPosition.X + inverse.M41 + Main.screenWidth * inverse.M11;
            if (OlympusMainlandSea.IsEastOcean((int)(right / 16f)) &&
                OlympusLayeredSea.VisualGain(right, Shore.Mainland) > 0f &&
                OlympusMainlandSea.TryGetProjectedWaterline(out float coast))
            {
                waterline = coast;
                return Shore.Mainland;
            }
        }

        if (!(OlympusLayeredSea.Enabled && OlympusDarkSea.Local) && OlympusDarkSea.WaterBlend(player.Center.X) <= 0f &&
            OlympusSeaSurfaceLighting.NativeWaterline(player.Center) is float lampWaterline)
        {
            waterline = lampWaterline;
            return Shore.LampWater;
        }

        return Shore.Crossing;
    }

    private static bool MountainCoastInView()
    {
        Matrix inverse = Matrix.Invert(Main.GameViewMatrix.ZoomMatrix);
        float left = Main.screenPosition.X + inverse.M41;
        return OlympusLayeredSea.MountainInView(left);
    }

    private static bool SurfaceInRange(Shore shore, float waterline)
    {
        Matrix view = Main.GameViewMatrix.ZoomMatrix;
        float surface = SurfaceOnScreen(view, waterline);
        float reach = shore != Shore.Crossing ? OlympusLayeredSea.Reach :
            OlympusDarkSeaIncidents.Current.IsLargeSpout ? MaxSubmergedVortexReach : TransmissionReach;
        float aboveWater = shore is Shore.Mainland or Shore.Mountain ? OlympusLayeredSea.HorizonDistance : OlympusStormSea.MaxLift;
        return surface < Main.screenHeight + aboveWater * view.M22 &&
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
        int frameHeight = smile ? texture.Height : texture.Width;
        float frameTop = smile ? 0f : Math.Clamp(Main.moonPhase, 0, 7) * frameHeight;
        float clear = Math.Max(0f, 1f - Main.cloudAlpha * 1.5f * Main.atmo);
        float phase = OlympusRangeSky.Moonlight;
        _moon = new MoonFrame(texture, center, texture.Width * scale * background.M11,
            new Vector4(MathF.Cos(rotation), MathF.Sin(rotation), (frameTop + .5f) / texture.Height,
                (frameHeight - 1f) / texture.Height), tint.ToVector3(), phase, clear, Main.GameUpdateCount);
    }

    private void ConfigureMoon(Effect effect, Matrix view, float waterline, bool valid)
    {
        var moonWater = effect.Parameters["uMoonWater"];
        var moonDisc = effect.Parameters["uMoonDisc"];
        // A failed hot reload can leave the previous shader active.
        if (valid && !Main.dayTime && _moon is { } moon && moon.Tick == Main.GameUpdateCount &&
            moonWater != null && moonDisc != null &&
            effect.Parameters["uMoonFrame"] is { } moonFrame && effect.Parameters["uMoonColor"] is { } moonColor)
        {
            Matrix inverse = Matrix.Invert(view);
            Vector2 world = Vector2.Transform(moon.Center, inverse) + Main.screenPosition;
            moonWater.SetValue(new Vector4(world.X, waterline - world.Y,
                moon.Diameter * inverse.M11, moon.Light));
            moonFrame.SetValue(moon.Frame);
            moonColor.SetValue(new Vector4(moon.Tint, moon.CloudTransmission));
            moonDisc.SetValue(moon.Texture);
        }
        else
        {
            moonWater?.SetValue(Vector4.Zero);
            moonDisc?.SetValue(TextureAssets.MagicPixel.Value);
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
        float depthBlend = native ? 0f : OlympusDarkSea.WaterBlend(player.Center.X);
        effect.Parameters["uConditions"].SetValue(new Vector3(Math.Abs(wind), flash,
            valid ? (native || OlympusLayeredSea.Enabled ? 1f : depthBlend) : 0f));
        effect.Parameters["uDepthBlend"].SetValue(OlympusLayeredSea.Enabled ? depthBlend : 1f);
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
        // Map the two native approaches onto the dark sea's wave coordinates.
        float phaseOffset = shore switch
        {
            Shore.Mainland when !OlympusMainWorld.Active => OlympusConnectedIsland.GateTileX * 16f - OlympusMainlandSea.GateX,
            Shore.Mountain => (OlympusConnectedIsland.OffshoreExtension +
                OlympusDarkSea.SeaWidth - OlympusDarkSea.PreviousVoyageWidth) * 16f,
            _ => 0f
        };
        effect.Parameters["uSeaLight"].SetValue(new Vector4(lightDirection, warmth, phaseOffset, wind));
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
            bool lampWater = shore == Shore.LampWater;
            bool layered = valid && !lampWater && OlympusLayeredSea.Enabled;
            if (layered)
                profile = owner._layeredSea.Sample(device, left, left + Main.screenWidth * inverse.M11, shore, waterline, out surfaceProfile);
            Shader.Parameters["uSeaProfile"].SetValue(surfaceProfile);
            Shader.Parameters["uNativeLampWater"].SetValue(lampWater ? 1f : 0f);
            Shader.Parameters["uTransmissionReach"].SetValue(TransmissionReach);
            Shader.Parameters["uLiquidFadeDepth"].SetValue((float)OlympusDarkSeaWaterDepth.LiquidFadeDepth);
            Shader.Parameters["uWorldX"].SetValue(new Vector2(inverse.M11, inverse.M41 + Main.screenPosition.X));
            OlympusSeaSurfaceLighting.Apply(Shader, native ? waterline : null);
            Shader.Parameters["uStormRange"].SetValue(OlympusDarkSea.StormWorldRange);
            Shader.Parameters["uTyphoonEye"].SetValue(incident.TyphoonEye);
            Shader.Parameters["uTyphoonEyeRange"].SetValue(OlympusDarkSeaIncidents.TyphoonEyeRange);
            Shader.Parameters["uWaveFrequency"].SetValue(OlympusStormSea.Frequency);
            Shader.Parameters["uWaveShape"].SetValue(OlympusStormSea.Shape);
            Shader.Parameters["uBoatWaveBreak"].SetValue(OlympusStormSea.RecentBoatImpact?.BreakParameters ?? Vector4.Zero);
            Vector4 vortex = valid
                ? OlympusWaterspoutFog.SubmergedVortex(incident, player.Center.X)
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
