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

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusCrossingWaterDepth : ModSystem
{
    internal const float SurfaceWorldY = OlympusCrossing.WaterY * 16f + 2f;
    internal const int LiquidFadeDepth = 4 * 16;
    private const int SunlightDepth = 205;
    private const int BeamDepth = 75;
    private const int GradientHeight = 1024;
    private const int SwellGradientRows = 64;
    private const int SwellGradientDepth = SunlightDepth * 16 * SwellGradientRows / GradientHeight;
    private static readonly Color ClearSurface = new(88, 150, 154);
    private static readonly Color StormSurface = new(58, 104, 117);
    private static readonly Color Abyss = new(1, 3, 8);
    private static readonly Color NightTint = new(87, 122, 154);
    private static readonly Vector3 WaterLightTint = new(.60f, .81f, .96f);
    private Texture2D _clearWater;
    private Texture2D _stormWater;
    private Texture2D _beams;
    private const string Art = "Luxcinder/Content/World/OlympusRange/Depths/";
    private Asset<Texture2D> _veil;
    private Asset<Texture2D> _scarps;
    private Asset<Texture2D> _shadow;

    public override void Load()
    {
        _veil = ModContent.Request<Texture2D>(Art + "Veil");
        _scarps = ModContent.Request<Texture2D>(Art + "Scarps");
        _shadow = ModContent.Request<Texture2D>(Art + "Sounding");
        On_Main.DrawBackground += DrawCaveBackground;
        On_Main.DrawUnderworldBackground += DrawUnderworldBackground;
        On_Main.DrawBackgroundBlackFill += DrawWaterBackground;
        On_Main.DrawLiquid += DrawLiquid;
        IL_LiquidRenderer.DrawNormalLiquids += FadeSurfaceLiquid;
        On_TileLightScanner.ApplyHellLight += ApplyHellLight;
        On_TileLightScanner.GetTileLight += AddWaterLight;
    }

    public override void Unload()
    {
        On_Main.DrawBackground -= DrawCaveBackground;
        On_Main.DrawUnderworldBackground -= DrawUnderworldBackground;
        On_Main.DrawBackgroundBlackFill -= DrawWaterBackground;
        On_Main.DrawLiquid -= DrawLiquid;
        IL_LiquidRenderer.DrawNormalLiquids -= FadeSurfaceLiquid;
        On_TileLightScanner.ApplyHellLight -= ApplyHellLight;
        On_TileLightScanner.GetTileLight -= AddWaterLight;

        if (_clearWater is { } clearWater) Main.QueueMainThreadAction(clearWater.Dispose);
        if (_stormWater is { } stormWater) Main.QueueMainThreadAction(stormWater.Dispose);
        if (_beams is { } beams) Main.QueueMainThreadAction(beams.Dispose);
        _clearWater = _stormWater = _beams = null;
    }

    private static void DrawCaveBackground(On_Main.orig_DrawBackground orig, Main main)
    {
        if (Main.gameMenu || !OlympusCrossing.Active)
            orig(main);
    }

    private static void DrawUnderworldBackground(On_Main.orig_DrawUnderworldBackground orig, Main main, bool flat)
    {
        if (Main.gameMenu || !OlympusCrossing.Active)
            orig(main, flat);
    }

    private static void ApplyHellLight(On_TileLightScanner.orig_ApplyHellLight orig, TileLightScanner scanner,
        Tile tile, int x, int y, ref Vector3 lightColor)
    {
        if (!OlympusCrossing.Active)
            orig(scanner, tile, x, y, ref lightColor);
    }

    private static void DrawLiquid(On_Main.orig_DrawLiquid orig, Main main, bool background, int waterStyle,
        float opacity, bool drawSinglePassLiquids)
    {
        if (OlympusCrossing.Active && !Main.gameMenu)
        {
            float depth = (Main.screenPosition.Y + Main.screenHeight * .5f) / 16f - OlympusCrossing.WaterY;
            float clarity = MathHelper.SmoothStep(0f, 1f, depth / 108f);
            // Keep Terraria's moving liquid edges and local lighting over the ocean's depth colors.
            opacity *= MathHelper.Lerp(background ? .19f : .40f, background ? 0f : .22f, clarity);
        }

        orig(main, background, waterStyle, opacity, drawSinglePassLiquids);
    }

    private delegate void FadeLiquidVertices(ref VertexColors vertices, int x, int y);

    private void FadeSurfaceLiquid(ILContext il)
    {
        var cursor = new ILCursor(il);
        int x = -1, y = -1, colors = -1;
        if (!cursor.TryGotoNext(MoveType.After, i => i.MatchLdloc(out x), i => i.MatchLdloc(out y),
            i => i.MatchLdloca(out colors), i => i.MatchLdcR4(1f),
            i => i.MatchCall<Lighting>(nameof(Lighting.GetCornerColors))))
        {
            Mod.Logger.Warn("Could not locate the Olympus sea surface liquid vertices.");
            return;
        }

        cursor.Emit(OpCodes.Ldloca, il.Body.Variables[colors]);
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[x]);
        cursor.Emit(OpCodes.Ldloc, il.Body.Variables[y]);
        cursor.EmitDelegate<FadeLiquidVertices>(FadeSurfaceVertices);
    }

    private static void FadeSurfaceVertices(ref VertexColors vertices, int x, int y)
    {
        if (!FadeSurfaceTile(x, y))
            return;

        float depth = (y - OlympusCrossing.WaterY) * 16f;
        float top = SurfaceTextureOpacity(depth);
        float bottom = SurfaceTextureOpacity(depth + 16f);
        vertices.TopLeftColor *= top;
        vertices.TopRightColor *= top;
        vertices.BottomLeftColor *= bottom;
        vertices.BottomRightColor *= bottom;
    }

    private static bool FadeSurfaceTile(int x, int y) =>
        y is >= OlympusCrossing.WaterY and < OlympusCrossing.WaterY + LiquidFadeDepth / 16 &&
        OlympusCrossing.Active && OpenWater(x * 16f + 8f, y * 16f);

    private static float SurfaceTextureOpacity(float depth) => MathHelper.SmoothStep(0f, 1f, depth / LiquidFadeDepth);

    private void DrawWaterBackground(On_Main.orig_DrawBackgroundBlackFill orig, Main main)
    {
        if (Main.gameMenu || !OlympusCrossing.Active)
        {
            orig(main);
            return;
        }

        // The world sprite batch is active here, before back water and terrain.
        GetInstance<OlympusCrossingStormSky>().Draw(Main.spriteBatch);
        int waterTop = (int)MathF.Round(SurfaceWorldY - Main.screenPosition.Y);
        bool aboveWater = Main.LocalPlayer.Center.Y < SurfaceWorldY;
        if (aboveWater && Main.BackgroundEnabled && !Main.mapFullscreen && waterTop > 0)
        {
            Texture2D ocean = OlympusOceanBackground.Texture;
            Rectangle coast = new(0, 0, ocean.Width, OlympusOceanBackground.OpaqueWaterRow);
            int offsetX = -(int)(Main.screenPosition.X * .15f);
            OlympusOceanBackground.DrawTiles(Main.spriteBatch, ocean, Main.screenWidth, offsetX,
                waterTop - coast.Height, coast, Main.ColorOfTheSkies);
        }
        GetInstance<OlympusCrossingIncidentScene>().DrawSpoutBackground(Main.spriteBatch);
        if (waterTop >= Main.screenHeight + OlympusStormSea.MaxLift)
            return;

        float depth = (Main.screenHeight * .5f - waterTop) / 16f;
        float night = OlympusCrossing.NightAmount();
        float storm = OlympusCrossingWeather.StormAt(Main.screenPosition.X + Main.screenWidth * .5f);
        int darkTop = waterTop + SunlightDepth * 16;
        Color tint = Color.Lerp(Color.White, NightTint, night);
        if (darkTop > 0)
        {
            _clearWater ??= CreateGradient(main.GraphicsDevice, storm: false);
            Rectangle column = new(0, waterTop, Main.screenWidth, SunlightDepth * 16);
            if (storm > .001f)
                _stormWater ??= CreateGradient(main.GraphicsDevice, storm: true);
            DrawWaterGradient(column, null, tint, storm);
            if (waterTop + SwellGradientDepth > 0)
                DrawSwellGradient(waterTop, tint, storm);
            DrawDownwelling(main.GraphicsDevice, waterTop, night, storm);
        }

        darkTop = Math.Max(0, darkTop);
        if (darkTop < Main.screenHeight)
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,
                new Rectangle(0, darkTop, Main.screenWidth, Main.screenHeight - darkTop),
                new Rectangle(0, 0, 1, 1), Abyss.MultiplyRGB(tint));

        if (!aboveWater)
            DrawTrench(depth, night);
    }

    private void DrawWaterGradient(Rectangle destination, Rectangle? source, Color tint, float storm)
    {
        Main.spriteBatch.Draw(_clearWater, destination, source, tint);
        if (storm > .001f)
            Main.spriteBatch.Draw(_stormWater, destination, source, tint * storm);
    }

    private void DrawSwellGradient(int waterTop, Color tint, float storm)
    {
        const int step = 2;
        float cameraX = Main.screenPosition.X;
        int start = (int)MathF.Floor(cameraX / step) * step;
        float end = cameraX + Main.screenWidth;
        Vector3 phases = OlympusStormSea.Phases;
        Rectangle source = new(0, 0, 1, SwellGradientRows);
        for (int x = start; x < end; x += step)
        {
            float worldX = x + step * .5f;
            int lift = (int)MathF.Round(OlympusStormSea.LiftAt(worldX, phases));
            if (lift <= 0 || !OpenWater(worldX, SurfaceWorldY)) continue;

            int screenX = (int)MathF.Round(x - cameraX);
            // Stretch the shallow colors up to the crest and meet the flat gradient at its original depth.
            Rectangle destination = new(screenX, waterTop - lift, step, SwellGradientDepth + lift);
            DrawWaterGradient(destination, source, tint, storm);
        }
    }

    internal static bool OpenWater(float worldX, float contactY)
    {
        int tileX = (int)MathF.Floor(worldX / 16f);
        int tileY = OlympusCrossing.WaterY;
        if (!WorldGen.InWorld(tileX, tileY) || WorldGen.SolidTile(tileX, tileY - 1)) return false;

        int bottom = (int)(contactY / 16f);
        for (int y = tileY; y <= bottom; y++)
        {
            Tile tile = Main.tile[tileX, y];
            if (tile.LiquidAmount < 192 || tile.LiquidType != LiquidID.Water ||
                (tile.HasTile && Main.tileSolid[tile.TileType]))
                return false;
        }
        return true;
    }

    private void DrawDownwelling(GraphicsDevice device, int waterTop, float night, float storm)
    {
        if (waterTop + BeamDepth * 16 <= 0) return;
        _beams ??= CreateBeams(device);
        float time = Main.GlobalTimeWrappedHourly;
        Color tint = Color.Lerp(new Color(145, 192, 194), new Color(64, 103, 136), night);
        float strength = (1f - night * .71f) * (1f - storm * .58f);
        DrawBeamLayer(waterTop, 980, BeamDepth * 16, Main.screenPosition.X * .52f + time * 7f,
            tint * (strength * .38f), SpriteEffects.None);
        DrawBeamLayer(waterTop, 1560, BeamDepth * 15, Main.screenPosition.X * .31f - time * 9f,
            tint * (strength * .20f), SpriteEffects.FlipHorizontally);
    }

    private void DrawBeamLayer(int y, int width, int height, float offset, Color tint, SpriteEffects effects)
    {
        int start = -(int)MathF.Floor(offset % width);
        if (start > 0) start -= width;
        for (int x = start; x < Main.screenWidth; x += width)
            Main.spriteBatch.Draw(_beams, new Rectangle(x, y, width, height), null, tint, 0f,
                Vector2.Zero, effects, 0f);
    }

    private void DrawTrench(float depth, float night)
    {
        float fade = MathHelper.SmoothStep(0f, 1f, (depth - 62f) / 94f);
        if (fade <= 0f)
            return;

        float time = Main.GameUpdateCount / 60f;
        float abyss = MathHelper.SmoothStep(0f, 1f, (depth - SunlightDepth) / 215f);
        float center = Main.screenHeight * .5f;
        float camera = Main.screenPosition.X + Main.screenWidth * .5f;
        float absorption = MathHelper.SmoothStep(0f, 1f, (depth - 62f) / 155f);
        Color distanceTint = Color.Lerp(new Color(179, 110, 130), new Color(81, 49, 76), absorption);
        distanceTint = Color.Lerp(distanceTint, distanceTint.MultiplyRGB(NightTint), night * .72f);
        // Keep the rock faces legible after the surrounding water and silt darken.
        Color veilTint = Color.Lerp(distanceTint, new Color(12, 18, 26), abyss);
        float ridgeFade = MathHelper.SmoothStep(0f, 1f, (depth - SunlightDepth) / 155f);
        Color ridgeTint = Color.Lerp(distanceTint,
            Color.Lerp(new Color(180, 203, 224), new Color(122, 137, 163), night), ridgeFade);
        var ambience = ModContent.GetInstance<OlympusCrossingAmbience>();
        float pass = ambience.PassSeconds;
        float presence = ambience.PassVisibility(depth);

        // Two shear planes of suspended silt, separated by distant basalt pinnacles.
        Repeat(_veil.Value, camera * .09f + time * 3f, center - 755f - abyss * 180f,
            veilTint * (fade * (.92f - .37f * abyss)));
        if (presence > 0f)
            DrawPass(_shadow.Value, pass, ambience.Side, ambience.PassOffset(camera), presence);

        Repeat(_scarps.Value, camera * .16f + 760f, center - 255f - (depth - 180f) * 2.25f,
            ridgeTint * (fade * .46f), SpriteEffects.FlipHorizontally);

        Repeat(_veil.Value, camera * .22f - time * 5f + 970f, center - 590f - abyss * 225f,
            veilTint * (fade * .44f));
        Repeat(_scarps.Value, camera * .38f, center + 165f - (depth - 180f) * 3.75f,
            ridgeTint * (fade * .84f));
        DrawMarineSnow(time, fade * MathHelper.Lerp(1f, .28f, abyss), camera, depth);
    }

    private static void Repeat(Texture2D texture, float offset, float y, Color tint,
        SpriteEffects effects = SpriteEffects.None)
    {
        int x = (int)MathF.Round(Main.screenWidth * .5f - offset) % texture.Width;
        if (x > 0) x -= texture.Width;
        for (; x < Main.screenWidth; x += texture.Width)
            Main.spriteBatch.Draw(texture, new Vector2(x, MathF.Round(y)), null, tint,
                0f, Vector2.Zero, 1.0f, effects, 0f);
    }

    private static void DrawPass(Texture2D texture, float seconds, int side, float offset, float presence)
    {
        const int eyeX = 276;
        float x = Main.screenWidth * .5f + offset - (side > 0 ? eyeX : texture.Width - eyeX);
        float y = Main.screenHeight * .5f - 287f + MathF.Sin(seconds * .28f) * 17f;
        float silt = .70f + .30f * MathF.Sin(seconds * .57f + .4f);
        var flip = side > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        Main.spriteBatch.Draw(texture, new Vector2(MathF.Round(x), MathF.Round(y)), null,
            new Color(120, 143, 154) * (.52f * presence * silt), 0f, Vector2.Zero, 1.0f, flip, 0f);
    }

    private static void DrawMarineSnow(float time, float strength, float camera, float depth)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle source = new Rectangle(0, 0, 1, 1);
        int width = Main.screenWidth + 64;
        int height = Main.screenHeight + 64;
        int count = Math.Min(480, width * height / 9600);
        for (int i = 0; i < count; i++)
        {
            float drift = .27f + i % 5 * .14f;
            float phase = i * 13.73f + time * drift;
            float x = i * 719.3f + 23f * MathF.Sin(phase * .54f) - camera * drift;
            float y = i * i * .53f + i * 81f + (time * 13f - depth * 16f) * drift;
            x -= MathF.Floor(x / width) * width + 32f;
            y -= MathF.Floor(y / height) * height + 32f;
            float pulse = .55f + .45f * MathF.Sin(phase);
            int size = i % 5 == 4 ? 2 : 1;
            Color tint = new Color(105, 185, 196) * (strength * drift * pulse * .62f);
            Main.spriteBatch.Draw(pixel, new Rectangle((int)x, (int)y, size, size), source, tint);
        }
    }

    private static Texture2D CreateGradient(GraphicsDevice device, bool storm)
    {
        ReadOnlySpan<(float Depth, Color Tint)> stops = storm
            ? [(0, StormSurface), (5, new(45, 89, 109)), (17, new(32, 72, 98)),
                (37, new(22, 55, 83)), (66, new(14, 36, 62)), (103, new(8, 21, 43)),
                (155, new(5, 12, 28)), (SunlightDepth, Abyss)]
            : [(0, ClearSurface), (5, new(65, 130, 146)), (17, new(43, 105, 133)),
                (37, new(28, 78, 112)), (66, new(17, 49, 81)), (103, new(9, 26, 52)),
                (155, new(5, 13, 30)), (SunlightDepth, Abyss)];
        var colors = new Color[GradientHeight];
        int stop = 1;
        for (int i = 0; i < colors.Length; i++)
        {
            float depth = i * SunlightDepth / (float)(colors.Length - 1);
            if (depth > stops[stop].Depth) stop++;
            float amount = (depth - stops[stop - 1].Depth) / (stops[stop].Depth - stops[stop - 1].Depth);
            colors[i] = Color.Lerp(stops[stop - 1].Tint, stops[stop].Tint, amount);
        }

        var texture = new Texture2D(device, 1, colors.Length);
        texture.SetData(colors);
        return texture;
    }

    private static Texture2D CreateBeams(GraphicsDevice device)
    {
        const int width = 256;
        const int height = 256;
        var colors = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float depth = y / (height - 1f);
            float entry = MathHelper.SmoothStep(0f, 1f, depth / .025f);
            float fade = entry * MathF.Exp(-3.8f * depth) * (1f - MathHelper.SmoothStep(0f, 1f, (depth - .49f) / .51f));
            for (int x = 0; x < width; x++)
            {
                float a = x * MathHelper.TwoPi / (width - 1f);
                float broad = MathF.Sin(5f * a + depth * 2.1f + .46f * MathF.Sin(a * 2f - depth * 4f));
                float narrow = MathF.Sin(13f * a + depth * 5f + MathF.Sin(a * 3f + depth));
                float wisps = MathF.Sin(23f * a - depth * 2.6f + .44f * MathF.Cos(a * 7f));
                float light = Math.Max(0f, .16f + .50f * broad + .25f * narrow + .09f * wisps);
                colors[y * width + x] = Color.White * (fade * light * light);
            }
        }
        Texture2D texture = new(device, width, height);
        texture.SetData(colors);
        return texture;
    }

    private static void AddWaterLight(On_TileLightScanner.orig_GetTileLight orig, TileLightScanner scanner,
        int x, int y, out Vector3 light)
    {
        orig(scanner, x, y, out light);

        int depth = y - OlympusCrossing.WaterY;
        if (depth is < 0 or >= SunlightDepth || !OlympusCrossing.Active)
            return;

        Tile tile = Main.tile[x, y];
        if (tile.LiquidAmount == 0 || tile.LiquidType != LiquidID.Water)
            return;

        Vector3 ambient = Main.tileColor.ToVector3() * WaterLightTint * Transmission(depth);
        light = Vector3.Max(light, ambient);
    }

    private static float Transmission(float depth)
    {
        float extinction = 1f - MathHelper.SmoothStep(0f, 1f, depth / SunlightDepth);
        return MathF.Exp(-depth / 53f) * extinction;
    }
}
