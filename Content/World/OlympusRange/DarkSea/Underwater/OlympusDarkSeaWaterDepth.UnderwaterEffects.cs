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

    private const float FarCurrentSpeed = 12f;
    private const float NearCurrentSpeed = 24f;
    private const float TrenchBackdropStart = 55f;

    private static float AbyssAmount(float depth) => MathHelper.SmoothStep(0f, 1f, (depth - 153f) / 159f);

    private static float CurrentAmount(float depth) =>
        MathHelper.SmoothStep(0f, 1f, (depth - 43f) / 38f) * (1f - AbyssAmount(depth));

    private void DrawTrench(float depth, float night, float storm, float blend, bool submerged)
    {
        float fade = MathHelper.SmoothStep(0f, 1f, (depth - TrenchBackdropStart) / 55f) * blend;
        if (fade <= 0f)
            return;

        var seafloor = ModContent.GetInstance<OlympusDarkSeaSeafloor>();
        float referenceDepth = seafloor.DeepFloorY is float floorY
            ? Math.Max(245f, floorY - OlympusDarkSea.WaterY)
            : OlympusDarkSea.MaxDeepSeaDepth;
        float distance = depth - TrenchBackdropStart;
        float descent = distance / (referenceDepth - TrenchBackdropStart);
        // Raise the low shelves into view as the real terrain fills the bottom of the screen.
        float floorRise = descent * descent;
        // Deeper routes reveal the cliffs early while reserving vertical travel for the descent to the floor.
        float earlyTravel = MathHelper.Clamp((referenceDepth - OlympusDarkSea.MaxDeepSeaDepth) / 800f, 0f, .78f);
        descent += (1f - descent) * earlyTravel * (1f - MathF.Exp(-distance / 160f));
        float time = Main.GameUpdateCount / 60f;
        float abyss = AbyssAmount(depth);
        float current = submerged ? CurrentAmount(depth) : 0f;
        float center = Main.screenHeight * .5f;
        float camera = Main.screenPosition.X + Main.screenWidth * .5f;
        Color veilTint = Color.Lerp(new Color(105, 153, 154), new Color(48, 58, 91), abyss);
        veilTint = Color.Lerp(veilTint, new Color(61, 80, 113), night * .72f);
        Color farRidge = Color.Lerp(new Color(166, 191, 192), new Color(112, 136, 171), abyss);
        farRidge = Color.Lerp(farRidge, new Color(99, 115, 145), night * .76f);
        float farVisibility = fade * MathHelper.Lerp(1f, .37f, night);
        var ambience = ModContent.GetInstance<OlympusDarkSeaAmbience>();
        float pass = ambience.PassSeconds;
        float presence = ambience.PassVisibility(depth);

        Repeat(_veil.Value, camera * .09f + time * 3f, center + MathHelper.Lerp(-755f, -995f, descent),
            veilTint * (farVisibility * (.62f - .44f * abyss) * (1f - current * .58f)));
        Repeat(_scarps.Value, camera * .12f + 760f, center + MathHelper.Lerp(-200f, -664f, descent),
            farRidge * (farVisibility * MathHelper.Lerp(.60f, .32f, abyss)), SpriteEffects.FlipHorizontally);

        Color distantSand = Color.Lerp(new Color(150, 177, 207), new Color(87, 108, 157), night);
        Repeat(_seafloorSediment.Value, camera * .16f + 1137f, center + MathHelper.Lerp(330f, -50f, descent) - 172f * floorRise,
            distantSand * (fade * .53f * BackdropVisibility(descent, .18f, .80f)));
        Color middleRidge = Color.Lerp(new Color(167, 187, 193), new Color(106, 128, 158), night);
        Repeat(_middleScarps.Value, camera * .20f + 284f, center + MathHelper.Lerp(12f, -540f, descent),
            middleRidge * (fade * MathHelper.Lerp(.54f, .71f, abyss) * BackdropVisibility(descent, .07f, .65f)));
        Color rockShelf = Color.Lerp(new Color(145, 173, 207), new Color(102, 126, 169), night);
        Repeat(_seafloorShelf.Value, camera * .29f + 731f, center + MathHelper.Lerp(460f, -45f, descent) - 155f * floorRise,
            rockShelf * (fade * .73f * BackdropVisibility(descent, .32f, .90f)));

        float silt = current * blend * MathHelper.Lerp(1f, .68f, night) * MathHelper.Lerp(1f, .84f, storm);
        Vector2 view = Main.screenPosition;
        if (silt > .001f)
            DrawCurrentVeil(new Vector2(view.X * .19f - time * FarCurrentSpeed, view.Y * .19f + 65f),
                veilTint * (silt * .44f), SpriteEffects.None);

        if (presence > 0f)
            DrawPass(_shadow.Value, pass, ambience.Side, ambience.PassOffset(camera), presence * blend, night);

        // The closest spurs cover the creature and its eye light as it passes behind them.
        Color foregroundRidge = Color.Lerp(new Color(204, 219, 240), new Color(139, 167, 210), night);
        Repeat(_foregroundScarps.Value, camera * .44f - 150f, center + MathHelper.Lerp(310f, -420f, descent),
            foregroundRidge * (fade * BackdropVisibility(descent, .33f, .75f)));
        Color rubble = Color.Lerp(new Color(174, 193, 224), new Color(114, 146, 195), night);
        Repeat(_seafloorRubble.Value, camera * .59f - 507f, center + MathHelper.Lerp(475f, 115f, descent) - 250f * floorRise,
            rubble * (fade * .88f * BackdropVisibility(descent, .46f, 1f)));
        if (silt > .001f)
            DrawCurrentVeil(new Vector2(view.X * .46f - time * NearCurrentSpeed + 1273f, view.Y * .46f + 360f),
                veilTint * (silt * .31f), SpriteEffects.FlipVertically);
        if (submerged && abyss > .001f)
            DrawCurrentVeil(new Vector2(view.X * .24f + 383f, view.Y * .24f - time * 2.6f + 273f),
                new Color(28, 44, 73) * (abyss * blend * .52f), SpriteEffects.FlipVertically);
    }

    private static float BackdropVisibility(float descent, float from, float to) =>
        MathHelper.SmoothStep(0f, 1f, (descent - from) / (to - from));

    private void DrawCurrentVeil(Vector2 origin, Color tint, SpriteEffects effects)
    {
        Texture2D texture = _currentSilt.Value; // RGB stores the premultiplied white mask.
        int left = -(int)MathF.Floor(Wrap(origin.X, texture.Width));
        int top = -(int)MathF.Floor(Wrap(origin.Y, texture.Height));
        for (int y = top; y < Main.screenHeight; y += texture.Height)
        for (int x = left; x < Main.screenWidth; x += texture.Width)
            Main.spriteBatch.Draw(texture, new Vector2(x, y), null, tint,
                0f, Vector2.Zero, 1.0f, effects, 0f);
    }

    private static float Wrap(float value, int period) => value - MathF.Floor(value / period) * period;

    private static void Repeat(Texture2D texture, float offset, float y, Color tint,
        SpriteEffects effects = SpriteEffects.None)
    {
        if (tint.A == 0 || y >= Main.screenHeight || y + texture.Height <= 0f)
            return;

        int x = (int)MathF.Round(Main.screenWidth * .5f - offset) % texture.Width;
        if (x > 0) x -= texture.Width;
        for (; x < Main.screenWidth; x += texture.Width)
            Main.spriteBatch.Draw(texture, new Vector2(x, MathF.Round(y)), null, tint,
                0f, Vector2.Zero, 1.0f, effects, 0f);
    }

    private static readonly Rectangle PassEye = new(240, 198, 72, 26);

    private void DrawPass(Texture2D texture, float seconds, int side, float offset, float presence, float night)
    {
        const int eyeX = 276;
        const int headWidth = OlympusSoundingRig.HeadWidth;
        const int artWidth = OlympusSoundingRig.ArtWidth;
        const int artHeight = OlympusSoundingRig.ArtHeight;
        bool mirrored = side < 0;
        float x = Main.screenWidth * .5f + offset - (mirrored ? artWidth - eyeX : eyeX);
        float glide = MathF.Sin((seconds - 7f) * .24f) * 24f + MathF.Sin(seconds * .46f) * 6f;
        float y = Main.screenHeight * .5f - 287f + glide;
        var origin = new Vector2(MathF.Round(x), MathF.Round(y));
        Color tint = Color.Lerp(new Color(145, 169, 183), new Color(66, 78, 107), night) * (.66f * presence);
        Texture2D blink = _shadowBlink.Value;
        int blinkFrames = blink.Width / PassEye.Width;
        int blinkFrame = PassBlinkFrame(seconds, blinkFrames);
        if (blinkFrame == 0)
        {
            DrawPassSlice(texture, new Rectangle(0, 0, headWidth, artHeight), origin, 0, mirrored, tint);
        }
        else
        {
            // Replace the eye patch so both textures use the same opacity during the pass fade.
            DrawPassSlice(texture, new Rectangle(0, 0, headWidth, PassEye.Top), origin, 0, mirrored, tint);
            DrawPassSlice(texture, new Rectangle(0, PassEye.Bottom, headWidth, artHeight - PassEye.Bottom),
                origin, 0, mirrored, tint);
            DrawPassSlice(texture, new Rectangle(0, PassEye.Y, PassEye.Left, PassEye.Height),
                origin, 0, mirrored, tint);
            DrawPassSlice(texture, new Rectangle(PassEye.Right, PassEye.Y, headWidth - PassEye.Right, PassEye.Height),
                origin, PassEye.Right, mirrored, tint);
            DrawPassSlice(blink, new Rectangle((blinkFrame - 1) * PassEye.Width, 0, PassEye.Width, PassEye.Height),
                origin + new Vector2(0f, PassEye.Y), PassEye.X, mirrored, tint);
        }

        SpriteBatch batch = Main.spriteBatch;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        batch.End();
        try
        {
            _shadowRig ??= new OlympusSoundingRig(batch.GraphicsDevice, texture);
            _shadowRig.Draw(origin, view, seconds, mirrored, tint);
        }
        finally
        {
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, view);
        }

        if (blinkFrame < blinkFrames)
            DrawPassEyeLight(origin, seconds, blinkFrame, mirrored, presence, night);
    }

    private void DrawPassEyeLight(Vector2 origin, float seconds, int blinkFrame, bool mirrored, float presence, float night)
    {
        const int padding = 16;
        const int bandHeight = 2;
        int width = PassEye.Width + padding * 2;
        int height = PassEye.Height + padding * 2;
        int left = PassEye.Left - padding;
        int top = PassEye.Top - padding;
        if (mirrored)
            left = OlympusSoundingRig.ArtWidth - left - width;

        Texture2D light = _shadowEyeLight.Value;
        SpriteEffects flip = mirrored ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 at = origin + new Vector2(left, top);
        int frameX = blinkFrame * width;
        float direction = mirrored ? -1f : 1f;
        float strength = presence * MathHelper.Lerp(.72f, .53f, night);
        Color hue = Color.Lerp(new Color(42, 119, 130), new Color(48, 95, 126), night);
        float swell = MathF.Sin(seconds * 1.13f);

        Main.spriteBatch.Draw(light, at + new Vector2(swell * .7f * direction, 0f),
            new Rectangle(frameX, 0, width, height), EyeLightTint(hue, strength * (.34f + swell * .04f)),
            0f, Vector2.Zero, 1.0f, flip, 0f);

        // Move a soft band through the emission mask. The eyelid still controls the exposed light.
        for (int y = 0; y < height; y += bandHeight)
        {
            float ripple = MathF.Sin(y * .36f - seconds * 1.45f);
            float bend = MathF.Sin(y * .24f + seconds * 1.22f) * 1.35f * direction;
            Main.spriteBatch.Draw(light, at + new Vector2(bend, y),
                new Rectangle(frameX, height + y, width, bandHeight),
                EyeLightTint(hue, strength * (.19f + ripple * .07f)), 0f, Vector2.Zero, 1.0f, flip, 0f);
        }
    }

    // AlphaBlend adds this premultiplied emission without dimming the silhouette beneath it.
    private static Color EyeLightTint(Color hue, float strength) =>
        new((byte)(hue.R * strength), (byte)(hue.G * strength), (byte)(hue.B * strength), 0);

    private static int PassBlinkFrame(float seconds, int frameCount)
    {
        const float closeStart = 11.9f;
        const float closeDuration = .55f;
        const float closedUntil = closeStart + closeDuration + .20f;
        const float openDuration = .88f;
        float closure = MathHelper.SmoothStep(0f, 1f, (seconds - closeStart) / closeDuration) *
            MathHelper.SmoothStep(1f, 0f, (seconds - closedUntil) / openDuration);
        return (int)MathF.Round(closure * frameCount);
    }

    private static void DrawPassSlice(Texture2D texture, Rectangle source, Vector2 origin, int left, bool mirrored, Color tint)
    {
        float x = mirrored ? OlympusSoundingRig.ArtWidth - left - source.Width : left;
        var flip = mirrored ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Main.spriteBatch.Draw(texture, origin + new Vector2(x, source.Y), source, tint,
            0f, Vector2.Zero, 1.0f, flip, 0f);
    }

    private static void DrawSuspendedParticles(int waterTop, float night, float storm, float blend, bool submerged)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle source = new Rectangle(0, 0, 1, 1);
        int width = Main.screenWidth + 64;
        int height = Main.screenHeight + 64;
        int count = Math.Min(280, width * height / 12800);
        float time = Main.GameUpdateCount / 60f;
        Vector2 camera = Main.screenPosition;
        float viewDepth = (Main.LocalPlayer.Center.Y - SurfaceWorldY) / 16f;
        float current = submerged ? CurrentAmount(viewDepth) : 0f;
        float abyss = submerged ? AbyssAmount(viewDepth) : 0f;
        Color shallowTint = Color.Lerp(new Color(171, 224, 206), new Color(107, 153, 188), night);
        Color siltTint = Color.Lerp(new Color(144, 189, 173), new Color(105, 145, 158), night);
        Color deepTint = Color.Lerp(new Color(119, 141, 177), new Color(90, 105, 149), night);
        for (int i = 0; i < count; i++)
        {
            float parallax = .38f + i % 5 * .12f;
            float grain = i * 719.3f;
            float speed = MathHelper.Lerp(FarCurrentSpeed, NearCurrentSpeed, (parallax - .38f) / .48f);
            float driftY = MathF.Sin(time * .31f + i * 1.21f) * (1.5f + current * 3f);
            float x = grain + time * speed - camera.X * parallax;
            float y = i * i * .53f + i * 81f + time * (1.5f + i % 7 * .24f) - camera.Y * parallax + driftY;
            x = Wrap(x, width) - 32f;
            y = Wrap(y, height) - 32f;
            float depth = (y - waterTop) / 16f;
            if (depth < 0f) continue;

            float lit = MathHelper.SmoothStep(0f, 1f, depth / 4f) *
                MathHelper.SmoothStep(1f, 0f, (depth - 9f) / 37f);
            float exposure = blend * parallax * MathHelper.Lerp(1f, .78f, storm);
            float silt = current * MathHelper.SmoothStep(0f, 1f, (depth - 36f) / 26f);
            float opacity = (lit * MathHelper.Lerp(.42f, .18f, night) + silt * MathHelper.Lerp(.48f, .34f, night)) * exposure;
            if (opacity > .005f)
            {
                bool streak = silt > .15f && parallax > .6f && i % 3 == 0;
                int length = streak ? 3 + i % 4 : 1;
                Color tint = Color.Lerp(siltTint, shallowTint, lit) * opacity;
                Main.spriteBatch.Draw(pixel, new Rectangle((int)x, (int)y, length, 1), source, tint);
                if (streak)
                    Main.spriteBatch.Draw(pixel, new Rectangle((int)x - 2, (int)y, 2, 1), source, tint * .35f);
            }

            if (abyss <= .005f || i % 3 != 0)
                continue;

            // Keep a separate slow drift so changing depth fades particles without teleporting their positions.
            float snowX = Wrap(grain + time * (1.9f + parallax) - camera.X * parallax + driftY, width) - 32f;
            float snowY = Wrap(i * i * .53f + i * 81f + time * (5.6f + i % 7 * .61f) - camera.Y * parallax, height) - 32f;
            Vector2 world = camera + new Vector2(snowX, snowY);
            Point tile = world.ToTileCoordinates();
            if (!WorldGen.InWorld(tile.X, tile.Y, 1) || !OlympusMarineEcology.IsWater(Main.tile[tile.X, tile.Y]))
                continue;

            Color light = Lighting.GetColor(tile.X, tile.Y);
            float illumination = Math.Max(light.R, Math.Max(light.G, light.B)) / 255f;
            float snowOpacity = abyss * exposure * (.20f + illumination * .77f);
            int size = i % 11 == 0 && illumination > .20f ? 2 : 1;
            Main.spriteBatch.Draw(pixel, new Rectangle((int)snowX, (int)snowY, size, size), source, deepTint * snowOpacity);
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
                (66, new(18, 40, 53), new(8, 19, 31)), (103, new(14, 32, 45), new(6, 15, 27)),
                (155, new(12, 22, 34), new(8, 13, 25)), (SunlightDepth, Abyss, NightAbyss)]
            : [ClearSurface, (5, new(64, 137, 135), new(17, 38, 56)),
                (17, new(40, 111, 119), new(11, 25, 43)), (37, new(28, 83, 106), new(6, 15, 32)),
                (66, new(24, 52, 63), new(11, 25, 37)), (103, new(18, 42, 52), new(8, 19, 31)),
                (155, new(14, 26, 39), new(9, 16, 29)), (SunlightDepth, Abyss, NightAbyss)];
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
