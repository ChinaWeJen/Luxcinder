#nullable enable

using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed partial class OlympusMountainCloudSystem
{
    public override void PostDrawTiles()
    {
        if (CanDraw())
            DrawClouds(Main.spriteBatch, CloudPass.Terrain, 1f);
    }

    internal void DrawBackground(SpriteBatch batch, float opacity)
    {
        if (CanDraw() && opacity >= .004f)
        {
            DrawClouds(batch, CloudPass.Background, opacity);
            DrawFallingSnow(batch, distant: true, opacity);
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (CanDraw() && !Main.LocalPlayer.dead && Math.Max(ScreenWindExposure, _lightSnow.Opacity) >= .004f)
        {
            layers.Insert(0, new LegacyGameInterfaceLayer(
                "Luxcinder: Olympus Mountain Weather", DrawScreenWeather, InterfaceScaleType.None));
        }
    }

    private bool DrawScreenWeather()
    {
        SpriteBatch batch = Main.spriteBatch;
        batch.End();
        try
        {
            if (ScreenWindExposure >= .004f)
                DrawClouds(batch, CloudPass.Screen, ScreenWindExposure);
            DrawFallingSnow(batch, distant: false, 1f);
        }
        finally
        {
            batch.Begin();
        }
        return true;
    }

    private bool CanDraw() => !Main.gameMenu && !Main.mapFullscreen && _clouds is { IsLoaded: true };

    private void DrawFallingSnow(SpriteBatch batch, bool distant, float opacity)
    {
        if (_lightSnow.Opacity < .004f || _clouds is not { IsLoaded: true } asset)
            return;

        // Distant flakes are covered by the normal tile draw. Close flakes fade into the snowpack.
        Func<Vector2, float>? clearance = null;
        if (!distant)
        {
            Matrix inverse = Matrix.Invert(Main.GameViewMatrix.TransformationMatrix);
            Vector2 origin = Main.screenPosition;
            clearance = pixel => SnowClearance(origin + Vector2.Transform(pixel, inverse));
        }

        GetLight(out Vector3 light, out _, out _, out _);
        Color tint = Color.Lerp(new Color(130, 163, 210), new Color(238, 246, 253),
            MathHelper.SmoothStep(0f, 1f, (light.Y - .24f) / .61f)) * opacity;
        _lightSnow.Draw(batch, asset.Value, GetScreenPixel(batch.GraphicsDevice), distant, tint, clearance);
    }

    private float SnowClearance(Vector2 world)
    {
        if (_tileHeights is not { } heights)
            return 1f;

        float tileY = world.Y / 16f;
        int column = (int)MathF.Floor(world.X / 16f) - _tileSurfaceBounds.Left;
        if ((uint)column >= (uint)heights.Length || heights[column].B == 0)
            return 1f;

        Color packed = heights[column];
        float surface = _tileSurfaceBounds.Top + ((packed.R << 8) + packed.G) * .5f;
        return MathHelper.SmoothStep(0f, 1f, (surface - tileY) / 1.3f);
    }

    private void GetLight(out Vector3 light, out Vector3 shadow, out float sun, out float overcast)
    {
        overcast = Math.Clamp(Main.cloudAlpha, 0f, 1f);
        sun = Math.Clamp((float)(Main.time / 54000.0), 0f, 1f);
        float daylight = Main.dayTime ? MathHelper.SmoothStep(0f, 1f, MathF.Sin(sun * MathF.PI) * 3f) : 0f;
        float twilight = Main.dayTime ? 1f - daylight : 0f;
        light = Vector3.Lerp(new Vector3(.22f, .30f, .45f), new Vector3(.80f, .87f, .94f), daylight);
        light = Vector3.Lerp(light, new Vector3(.42f, .48f, .60f), twilight * .40f) * (1f - overcast * .26f);
        shadow = Vector3.Lerp(new Vector3(.065f, .10f, .17f), new Vector3(.31f, .41f, .55f), daylight);
        light *= Vector3.Lerp(Vector3.One, new Vector3(.69f, .76f, .86f), BlizzardStrength);
        shadow *= Vector3.Lerp(Vector3.One, new Vector3(.65f, .75f, .89f), BlizzardStrength);
    }

    private void DrawClouds(SpriteBatch batch, CloudPass pass, float amount)
    {
        GraphicsDevice device = batch.GraphicsDevice;
        if (_clouds is not { IsLoaded: true } asset)
            return;

        Effect effect = asset.Value;
        float profileTexel = 0f;
        if (pass != CloudPass.Screen)
        {
            if (!TryGetRange(out Range range) || !TryGetView(device.Viewport, range, out CloudView view))
                return;

            effect.Parameters["uViewX"].SetValue(view.X);
            effect.Parameters["uViewY"].SetValue(view.Elevation);
            effect.Parameters["uBand"].SetValue(new Vector2(AtmosphereFloor, AtmosphereCeiling));
            if (pass == CloudPass.Background)
            {
                Texture2D profile = GetSurfaceProfile(device, range);
                profileTexel = .5f / profile.Width;
                effect.Parameters["uSurfaceProfile"].SetValue(profile);
            }
            else
            {
                Texture2D terrain = GetTileSurface(device, range, view, out Vector4 transform);
                effect.Parameters["uTerrain"].SetValue(transform);
                effect.Parameters["uTileSurface"].SetValue(terrain);
            }
        }
        GetLight(out Vector3 light, out Vector3 shadow, out float sun, out float overcast);
        effect.Parameters["uCloud"].SetValue(new Vector4(amount, profileTexel, MaximumElevation, overcast));
        effect.Parameters["uWeather"].SetValue(new Vector4(_windTravel, _weatherTime, ScreenGust,
            Main.dayTime ? MathHelper.Lerp(1f, -1f, sun) : -.36f));
        effect.Parameters["uBlizzard"].SetValue(new Vector3(BlizzardStrength, _blizzard.Travel, _blizzard.Wind));
        effect.Parameters["uNoise"].SetValue(LuxNoiseTextures.Soft);
        effect.Parameters["uShadow"].SetValue(shadow);
        effect.Parameters["uLight"].SetValue(light);

        Viewport viewport = device.Viewport;
        Vector2 center = Vector2.Transform(Main.LocalPlayer.Center - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        float sightDistance = SightFadeDistance * Main.GameViewMatrix.Zoom.X;
        Vector4 sight = new(center, sightDistance, ScreenWindSpeed);
        effect.Parameters["uSight"].SetValue(sight);
        effect.Parameters["uViewport"].SetValue(new Vector2(viewport.Width, viewport.Height));
        if (pass == CloudPass.Screen)
            effect.Parameters["uScreenWindSeed"].SetValue(_screenWind.Seed);
        Texture previousProfile = device.Textures[1];
        Texture previousNoise = device.Textures[2];
        Texture previousTerrain = device.Textures[3];
        SamplerState previousProfileSampler = device.SamplerStates[1];
        SamplerState previousNoiseSampler = device.SamplerStates[2];
        SamplerState previousTerrainSampler = device.SamplerStates[3];
        try
        {
            string technique = pass switch
            {
                CloudPass.Background => "OlympusCloudBackground",
                CloudPass.Terrain => "OlympusMountainClouds",
                _ => "OlympusScreenWind"
            };
            DrawEffect(batch, effect, technique, new Rectangle(0, 0, viewport.Width, viewport.Height));
            if (pass == CloudPass.Screen)
                _screenWind.Draw(batch, effect, GetScreenPixel(device), sight, new Color(new Vector4(light, 1f)), amount);
        }
        finally
        {
            effect.Parameters["uSurfaceProfile"].SetValue((Texture2D?)null);
            effect.Parameters["uNoise"].SetValue((Texture2D?)null);
            effect.Parameters["uTileSurface"].SetValue((Texture2D?)null);
            device.Textures[1] = previousProfile;
            device.Textures[2] = previousNoise;
            device.Textures[3] = previousTerrain;
            device.SamplerStates[1] = previousProfileSampler;
            device.SamplerStates[2] = previousNoiseSampler;
            device.SamplerStates[3] = previousTerrainSampler;
        }
    }

    private void DrawEffect(SpriteBatch batch, Effect effect, string technique, Rectangle bounds)
    {
        effect.CurrentTechnique = effect.Techniques[technique];
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
        try
        {
            batch.Draw(GetScreenPixel(batch.GraphicsDevice), bounds,
                new Rectangle(0, 0, 1, 1), Color.White);
        }
        finally
        {
            batch.End();
        }
    }

    private Texture2D GetScreenPixel(GraphicsDevice device)
    {
        if (_screenPixel is { IsDisposed: false } pixel)
            return pixel;

        pixel = new Texture2D(device, 1, 1, false, SurfaceFormat.Color);
        pixel.SetData(new[] { Color.White });
        _screenPixel = pixel;
        return pixel;
    }
}
