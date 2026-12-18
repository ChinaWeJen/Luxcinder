using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Liquid;
using Terraria.Graphics;
using Terraria.Graphics.Light;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed partial class OlympusDarkSeaWaterDepth
{
    private void DrawWaterBackground(On_Main.orig_DrawBackgroundBlackFill orig, Main main)
    {
        if (Main.gameMenu || !OlympusDarkSea.Local)
        {
            orig(main);
            return;
        }

        float blend = OlympusDarkSea.WaterBlend(Main.LocalPlayer.Center.X);
        if (blend < 1f)
            orig(main);

        // The world sprite batch is active here, before back water and terrain.
        var reflection = GetInstance<OlympusSeaReflectionSystem>();
        bool layered = reflection.DrawsLayeredCrossing;
        var incidents = GetInstance<OlympusDarkSeaIncidentScene>();
        var stormSky = GetInstance<OlympusDarkSeaStormSky>();
        if (blend > 0f && !layered)
        {
            incidents.DrawSpoutBackground(Main.spriteBatch, OlympusWaterspoutFog.Layer.BehindClouds, layered);
            stormSky.Draw(Main.spriteBatch, 0f);
        }

        int waterTop = (int)MathF.Round(SurfaceWorldY - Main.screenPosition.Y);
        int columnStart = (int)MathF.Floor(Main.screenPosition.X / SurfaceColumnWidth) * SurfaceColumnWidth;
        int screenStart = (int)MathF.Round(columnStart - Main.screenPosition.X);
        int columnCount = blend > 0f && waterTop > -SwellGradientDepth && waterTop < Main.screenHeight + OlympusStormSea.MaxLift
            ? (Main.screenWidth - screenStart + SurfaceColumnWidth - 1) / SurfaceColumnWidth
            : 0;
        Span<int> lifts = stackalloc int[columnCount];
        if (!SampleSurfaceLifts(lifts, columnStart))
            lifts = [];

        if (Main.BackgroundEnabled && !Main.mapFullscreen && waterTop > 0)
            DrawOceanHorizon(waterTop, screenStart, lifts);

        if (blend <= 0f)
            return;

        float depth = (Main.screenHeight * .5f - waterTop) / 16f;
        float night = OlympusDarkSea.NightAmount();
        float storm = OlympusDarkSeaWeather.StormAt(Main.screenPosition.X + Main.screenWidth * .5f);
        int darkTop = waterTop + SunlightDepth * 16;
        Color tint = Color.White * blend;
        int nightColumn = (int)MathF.Round(night * (GradientNightSteps - 1));
        bool columnVisible = waterTop < Main.screenHeight + OlympusStormSea.MaxLift;
        if (columnVisible && darkTop > 0)
        {
            _clearWater ??= CreateGradient(main.GraphicsDevice, storm: false);
            if (storm > .001f)
                _stormWater ??= CreateGradient(main.GraphicsDevice, storm: true);

            int shallowBottom = waterTop + SwellGradientDepth;
            if (shallowBottom > 0)
                DrawSurfaceGradient(waterTop, nightColumn, tint, storm, screenStart, lifts);
            DrawWaterGradient(new Rectangle(0, shallowBottom, Main.screenWidth, darkTop - shallowBottom),
                new Rectangle(nightColumn, SwellGradientRows, 1, GradientHeight - SwellGradientRows), tint, storm);
            if (!reflection.DrawsTransmittedLight)
                DrawDownwelling(main.GraphicsDevice, waterTop, night, storm, blend);
        }

        // Cover the rounded tops of the two-pixel gradient columns with the continuous surface.
        reflection.DrawBehindHull(Main.spriteBatch);
        if (layered)
        {
            incidents.DrawSpoutBackground(Main.spriteBatch, OlympusWaterspoutFog.Layer.BehindClouds, layered);
            stormSky.Draw(Main.spriteBatch, OlympusLayeredSea.HorizonDistance);
            GetInstance<OlympusDarkSeaRain>().DrawOffshoreRain(Main.spriteBatch);
        }
        incidents.DrawSpoutBackground(Main.spriteBatch, OlympusWaterspoutFog.Layer.AboveClouds, layered);
        if (!columnVisible)
            return;

        darkTop = Math.Max(0, darkTop);
        if (darkTop < Main.screenHeight)
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,
                new Rectangle(0, darkTop, Main.screenWidth, Main.screenHeight - darkTop),
                new Rectangle(0, 0, 1, 1), Color.Lerp(Abyss, NightAbyss, nightColumn / (GradientNightSteps - 1f)) * blend);

        if (Main.LocalPlayer.Center.Y >= SurfaceWorldY)
            DrawTrench(depth, night, blend);
        DrawSuspendedParticles(waterTop, night, storm, blend);
        if (waterTop < Main.screenHeight)
            DrawSeafloorBacking(blend);
    }

    private static void DrawSeafloorBacking(float blend)
    {
        Vector2 camera = Main.screenPosition;
        int left = Math.Max(0, (int)MathF.Floor(camera.X / 16f));
        int right = Math.Min(OlympusDarkSea.CurrentSeaWidth, (int)MathF.Ceiling((camera.X + Main.screenWidth) / 16f));
        int top = Math.Max(OlympusDarkSea.WaterY, (int)MathF.Floor(camera.Y / 16f));
        int bottom = Math.Min(Main.maxTilesY, (int)MathF.Ceiling((camera.Y + Main.screenHeight) / 16f));
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle source = new(0, 0, 1, 1);
        Color tint = Color.Black * blend;

        // Vanilla can skip unlit tiles over its black cave background. Mask our seascape with the real seabed.
        for (int x = left; x < right; x++)
        {
            int screenX = x * 16 - (int)camera.X;
            int y = top;
            while (y < bottom)
            {
                Tile tile = Main.tile[x, y];
                if (!IsSeafloorTile(tile))
                {
                    y++;
                    continue;
                }

                int screenY = y * 16 - (int)camera.Y;
                if (tile.IsHalfBlock || tile.Slope != SlopeType.Solid)
                {
                    DrawShapedSeafloorTile(pixel, source, tint, screenX, screenY, tile);
                    y++;
                    continue;
                }

                int start = y++;
                while (y < bottom && IsFullSeafloorTile(Main.tile[x, y])) y++;
                Main.spriteBatch.Draw(pixel, new Rectangle(screenX, screenY, 16, (y - start) * 16), source, tint);
            }
        }
    }

    private static bool IsSeafloorTile(Tile tile) => tile.HasUnactuatedTile && !tile.IsTileInvisible &&
        OlympusDarkSeaSeafloor.IsSeabedMaterial(tile.TileType);

    private static bool IsFullSeafloorTile(Tile tile) =>
        IsSeafloorTile(tile) && !tile.IsHalfBlock && tile.Slope == SlopeType.Solid;

    private static void DrawShapedSeafloorTile(Texture2D pixel, Rectangle source, Color tint, int x, int y, Tile tile)
    {
        if (tile.IsHalfBlock)
        {
            Main.spriteBatch.Draw(pixel, new Rectangle(x, y + 8, 16, 8), source, tint);
            return;
        }

        // Match Terraria's two-pixel steps, including the solid strip at the foot or ceiling of the slope.
        bool down = tile.Slope is SlopeType.SlopeDownLeft or SlopeType.SlopeDownRight;
        bool reverse = tile.Slope is SlopeType.SlopeDownRight or SlopeType.SlopeUpRight;
        for (int step = 0; step < 16; step += 2)
        {
            int offsetX = reverse ? 14 - step : step;
            Main.spriteBatch.Draw(pixel, new Rectangle(x + offsetX, y + (down ? step : 0), 2, 16 - step), source, tint);
        }
    }

    private void DrawWaterGradient(Rectangle destination, Rectangle source, Color tint, float storm)
    {
        Main.spriteBatch.Draw(_clearWater, destination, source, tint);
        if (storm > .001f)
            Main.spriteBatch.Draw(_stormWater, destination, source, tint * storm);
    }

    private static bool SampleSurfaceLifts(Span<int> lifts, int columnStart)
    {
        Vector3 phases = OlympusStormSea.Phases;
        bool hasWaves = false;
        for (int i = 0; i < lifts.Length; i++)
        {
            float worldX = columnStart + i * SurfaceColumnWidth + SurfaceColumnWidth * .5f;
            int lift = (int)MathF.Round(OlympusStormSea.LiftAt(worldX, phases));
            lifts[i] = lift > 0 && OpenWater(worldX, SurfaceWorldY, ignoreFloatingBuildings: true) ? lift : 0;
            hasWaves |= lifts[i] > 0;
        }
        return hasWaves;
    }

    private static void DrawOceanHorizon(int waterTop, int screenStart, ReadOnlySpan<int> lifts)
    {
        Texture2D ocean = OlympusOceanBackground.Texture;
        int height = OlympusOceanBackground.OpaqueWaterRow;
        int top = waterTop - height;
        int offsetX = -(int)(Main.screenPosition.X * .15f);
        if (lifts.IsEmpty)
        {
            OlympusOceanBackground.DrawTiles(Main.spriteBatch, ocean, Main.screenWidth, offsetX,
                top, new Rectangle(0, 0, ocean.Width, height), Main.ColorOfTheSkies);
            return;
        }

        // Clip the backdrop at the crest so its flat edge does not show through translucent coastal water.
        int column = 0;
        while (column < lifts.Length)
        {
            int lift = lifts[column];
            int x = screenStart + column * SurfaceColumnWidth;
            do { column++; }
            while (column < lifts.Length && lifts[column] == lift);

            int right = screenStart + column * SurfaceColumnWidth;
            while (x < right)
            {
                int sourceX = ((x - offsetX) % ocean.Width + ocean.Width) % ocean.Width;
                int width = Math.Min(right - x, ocean.Width - sourceX);
                Main.spriteBatch.Draw(ocean, new Vector2(x, top), new Rectangle(sourceX, 0, width, height - lift),
                    Main.ColorOfTheSkies, 0f, Vector2.Zero, 1.0f, SpriteEffects.None, 0f);
                x += width;
            }
        }
    }

    private void DrawSurfaceGradient(int waterTop, int nightColumn, Color tint, float storm,
        int screenStart, ReadOnlySpan<int> lifts)
    {
        Rectangle source = new(nightColumn, 0, 1, SwellGradientRows);
        int flatStart = 0;
        for (int i = 0; i < lifts.Length; i++)
        {
            int lift = lifts[i];
            if (lift == 0) continue;

            int screenX = screenStart + i * SurfaceColumnWidth;
            if (screenX > flatStart)
                DrawWaterGradient(new Rectangle(flatStart, waterTop, screenX - flatStart, SwellGradientDepth), source, tint, storm);

            // Draw each shallow column once so the coastal fade is applied uniformly across the wave.
            Rectangle destination = new(screenX, waterTop - lift, SurfaceColumnWidth, SwellGradientDepth + lift);
            DrawWaterGradient(destination, source, tint, storm);
            flatStart = screenX + SurfaceColumnWidth;
        }

        if (flatStart < Main.screenWidth)
            DrawWaterGradient(new Rectangle(flatStart, waterTop, Main.screenWidth - flatStart, SwellGradientDepth), source, tint, storm);
    }
}
