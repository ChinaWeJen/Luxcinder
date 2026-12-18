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
    private void DrawDownwelling(GraphicsDevice device, int waterTop, float night, float storm, float blend)
    {
        int reach = (int)MathHelper.Lerp(OlympusSeaReflectionSystem.TransmissionReach, 420f, night);
        if (waterTop + reach <= 0) return;
        _beams ??= CreateBeams(device);
        double seconds = Main.GameUpdateCount / 60d;
        Color tint = Color.Lerp(new Color(152, 220, 211), new Color(105, 156, 217), night);
        float moon = MathHelper.Lerp(.042f, .14f, OlympusRangeSky.Moonlight);
        float strength = MathHelper.Lerp(.29f, moon, night) * MathHelper.Lerp(1f, .33f, storm) * blend;
        DrawBeamLayer(waterTop, 1120, reach, Main.screenPosition.X - seconds * 5.4d,
            tint * strength);
        DrawBeamLayer(waterTop, 1730, (int)(reach * .78f), Main.screenPosition.X + seconds * 3.9d + 340d,
            tint * (strength * .38f));
    }

    private void DrawBeamLayer(int y, int width, int height, double offset, Color tint)
    {
        int start = -(int)Math.Floor(offset % width);
        if (start > 0) start -= width;
        for (int x = start; x < Main.screenWidth; x += width)
            Main.spriteBatch.Draw(_beams, new Rectangle(x, y, width, height), tint);
    }

    private void DrawTrench(float depth, float night, float blend)
    {
        float fade = MathHelper.SmoothStep(0f, 1f, (depth - 62f) / 94f) * blend;
        if (fade <= 0f)
            return;

        float time = Main.GameUpdateCount / 60f;
        float abyss = MathHelper.SmoothStep(0f, 1f, (depth - SunlightDepth) / 215f);
        float center = Main.screenHeight * .5f;
        float camera = Main.screenPosition.X + Main.screenWidth * .5f;
        Color veilTint = Color.Lerp(new Color(90, 138, 151), new Color(48, 65, 87), abyss);
        veilTint = Color.Lerp(veilTint, new Color(43, 50, 78), night);
        Color nearRidge = Color.Lerp(new Color(144, 177, 188), new Color(114, 142, 163), abyss);
        nearRidge = Color.Lerp(nearRidge, new Color(73, 85, 118), night);
        Color farRidge = Color.Lerp(nearRidge, veilTint, .48f);
        float farVisibility = fade * MathHelper.Lerp(1f, .37f, night);
        float nearVisibility = fade * MathHelper.Lerp(1f, .58f, night);
        var ambience = ModContent.GetInstance<OlympusDarkSeaAmbience>();
        float pass = ambience.PassSeconds;
        float presence = ambience.PassVisibility(depth);

        // The passing silhouette sits between the distant cliffs and the nearer silt.
        Repeat(_veil.Value, camera * .09f + time * 3f, center - 755f - abyss * 180f,
            veilTint * (farVisibility * (.90f - .25f * abyss)));
        Repeat(_scarps.Value, camera * .16f + 760f, center - 255f - (depth - 180f) * 2.25f,
            farRidge * (farVisibility * .54f), SpriteEffects.FlipHorizontally);
        if (presence > 0f)
            DrawPass(_shadow.Value, pass, ambience.Side, ambience.PassOffset(camera), presence * blend, night);

        Repeat(_veil.Value, camera * .22f - time * 5f + 970f, center - 590f - abyss * 225f,
            veilTint * (nearVisibility * .34f));
        Repeat(_scarps.Value, camera * .38f, center + 165f - (depth - 180f) * 3.75f,
            nearRidge * (nearVisibility * .82f));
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

    private static void DrawPass(Texture2D texture, float seconds, int side, float offset, float presence, float night)
    {
        const int eyeX = 276;
        float x = Main.screenWidth * .5f + offset - (side > 0 ? eyeX : texture.Width - eyeX);
        float y = Main.screenHeight * .5f - 287f + MathF.Sin(seconds * .28f) * 17f;
        var flip = side > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        Color tint = Color.Lerp(new Color(145, 169, 183), new Color(66, 78, 107), night);
        Main.spriteBatch.Draw(texture, new Vector2(MathF.Round(x), MathF.Round(y)), null,
            tint * (.66f * presence), 0f, Vector2.Zero, 1.0f, flip, 0f);
    }

    private static void DrawSuspendedParticles(int waterTop, float night, float storm, float blend)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle source = new Rectangle(0, 0, 1, 1);
        int width = Main.screenWidth + 64;
        int height = Main.screenHeight + 64;
        int count = Math.Min(280, width * height / 12800);
        float time = Main.GameUpdateCount / 60f;
        Vector2 camera = Main.screenPosition;
        Color shallowTint = Color.Lerp(new Color(171, 224, 206), new Color(107, 153, 188), night);
        Color deepTint = Color.Lerp(new Color(111, 151, 165), new Color(91, 106, 150), night);
        for (int i = 0; i < count; i++)
        {
            float parallax = .38f + i % 5 * .12f;
            float x = i * 719.3f + time * 2.1f * parallax - camera.X * parallax;
            float y = i * i * .53f + i * 81f + time * (2.8f + i % 7 * .27f) - camera.Y * parallax;
            x -= MathF.Floor(x / width) * width + 32f;
            y -= MathF.Floor(y / height) * height + 32f;
            float depth = (y - waterTop) / 16f;
            if (depth < 0f) continue;

            float lit = MathHelper.SmoothStep(0f, 1f, depth / 4f) *
                MathHelper.SmoothStep(1f, 0f, (depth - 9f) / 37f);
            float snow = MathHelper.SmoothStep(0f, 1f, (depth - 54f) / 80f) *
                MathHelper.SmoothStep(1f, .34f, (depth - 205f) / 190f);
            float opacity = (lit * MathHelper.Lerp(.42f, .18f, night) + snow * MathHelper.Lerp(.23f, .085f, night)) *
                blend * parallax * MathHelper.Lerp(1f, .72f, storm);
            int size = i % 9 == 0 && parallax > .6f ? 2 : 1;
            Color tint = Color.Lerp(deepTint, shallowTint, lit) * opacity;
            Main.spriteBatch.Draw(pixel, new Rectangle((int)x, (int)y, size, size), source, tint);
        }
    }

    private static readonly (float Depth, Color Day, Color Night) ClearSurface = (0, new(87, 155, 151), new(25, 52, 74));
    private static readonly (float Depth, Color Day, Color Night) StormSurface = (0, new(59, 106, 114), new(20, 39, 57));

    // The back of the surface starts with the same texel as the visible water column.
    internal static Vector3 SurfaceColor(float night, float storm)
    {
        float column = MathF.Round(night * (GradientNightSteps - 1)) / (GradientNightSteps - 1);
        return Color.Lerp(Color.Lerp(ClearSurface.Day, ClearSurface.Night, column),
            Color.Lerp(StormSurface.Day, StormSurface.Night, column), storm).ToVector3();
    }

    private static Texture2D CreateGradient(GraphicsDevice device, bool storm)
    {
        ReadOnlySpan<(float Depth, Color Day, Color Night)> stops = storm
            ? [StormSurface, (5, new(48, 93, 105), new(14, 29, 45)),
                (17, new(33, 77, 93), new(8, 19, 34)), (37, new(22, 56, 76), new(5, 13, 26)),
                (66, new(14, 37, 57), new(3, 8, 19)), (103, new(9, 23, 41), new(2, 5, 12)),
                (155, new(5, 14, 27), new(1, 3, 8)), (SunlightDepth, Abyss, NightAbyss)]
            : [ClearSurface, (5, new(64, 137, 135), new(17, 38, 56)),
                (17, new(40, 111, 119), new(11, 25, 43)), (37, new(28, 83, 106), new(6, 15, 32)),
                (66, new(18, 54, 80), new(4, 10, 22)), (103, new(11, 32, 56), new(2, 6, 14)),
                (155, new(6, 18, 34), new(1, 3, 9)), (SunlightDepth, Abyss, NightAbyss)];
        var colors = new Color[GradientHeight * GradientNightSteps];
        int stop = 1;
        for (int row = 0; row < GradientHeight; row++)
        {
            float depth = row * SunlightDepth / (float)(GradientHeight - 1);
            if (depth > stops[stop].Depth) stop++;
            float amount = (depth - stops[stop - 1].Depth) / (stops[stop].Depth - stops[stop - 1].Depth);
            Color day = Color.Lerp(stops[stop - 1].Day, stops[stop].Day, amount);
            Color night = Color.Lerp(stops[stop - 1].Night, stops[stop].Night, amount);
            for (int column = 0; column < GradientNightSteps; column++)
                colors[row * GradientNightSteps + column] = Color.Lerp(day, night, column / (GradientNightSteps - 1f));
        }

        var texture = new Texture2D(device, GradientNightSteps, GradientHeight);
        texture.SetData(colors);
        return texture;
    }

    private static Texture2D CreateBeams(GraphicsDevice device)
    {
        const int width = 256;
        const int height = 256;
        var random = new Random(4217);
        var shafts = new (float Origin, float Width, float Tilt, float Intensity, float Reach)[11];
        for (int i = 0; i < shafts.Length; i++)
            shafts[i] = ((i + random.NextSingle()) / shafts.Length, .008f + .026f * random.NextSingle(),
                .055f + .15f * random.NextSingle(), .35f + .65f * random.NextSingle(), .38f + .62f * random.NextSingle());

        var colors = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float depth = y / (height - 1f);
            float fade = MathHelper.SmoothStep(0f, 1f, depth / .033f) * MathF.Exp(-3.4f * depth);
            float coreFade = .28f * MathF.Exp(-depth * 10f);
            for (int x = 0; x < width; x++)
            {
                float light = 0f;
                foreach (var shaft in shafts)
                {
                    float delta = x / (width - 1f) - shaft.Origin - depth * shaft.Tilt;
                    float distance = MathF.Abs(delta - MathF.Round(delta));
                    float spread = shaft.Width + depth * .044f;
                    float penumbra = MathHelper.SmoothStep(1f, 0f, distance / spread);
                    float core = MathHelper.SmoothStep(1f, 0f, distance / (shaft.Width * .52f));
                    float reach = MathHelper.SmoothStep(1f, 0f, (depth / shaft.Reach - .32f) / .68f);
                    light += shaft.Intensity * reach * (.72f * penumbra + coreFade * core);
                }
                colors[y * width + x] = Color.White * Math.Min(1f, fade * light);
            }
        }
        Texture2D texture = new(device, width, height);
        texture.SetData(colors);
        return texture;
    }
}
