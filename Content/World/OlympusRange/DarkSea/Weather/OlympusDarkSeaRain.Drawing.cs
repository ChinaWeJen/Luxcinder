using Luxcinder.Common.Graphics.Vfx;
using MonoMod.Cil;
using ReLogic.Content;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed partial class OlympusDarkSeaRain
{
    private void DrawRainSheet(SpriteBatch batch, Vector2 camera, float left, float right, float night, float downpour, bool offshore)
    {
        const float spacing = 478f;
        const float radius = 420f;
        const float height = 310f;
        Color tint = Color.Lerp(new Color(108, 148, 164), new Color(67, 103, 135), night) * (.18f + downpour * .14f);
        float drift = _drift / MathHelper.TwoPi * spacing;
        int start = (int)MathF.Floor((left - radius - drift) / spacing);
        int end = (int)MathF.Ceiling((right + radius - drift) / spacing);
        for (int i = start; i <= end; i++)
        {
            float x = i * spacing + drift;
            float strength = OlympusDarkSeaWeather.StormAt(x);
            if (strength <= .001f) continue;
            float offset = MathF.Sin(x * .006f) * height * .25f;
            float y = offshore ? SeaSurface - OlympusLayeredSea.HorizonDistance - height * .85f + offset * .45f :
                SeaSurface - 146f - height * .5f + offset;
            DrawTexture(batch, OlympusRainAtlas.RainSheet, new Vector2(x - radius, y) - camera,
                new Vector2(radius * 2f, height), tint * strength);
        }
    }

    private void DrawDrops(SpriteBatch batch, Vector2 camera, float night, float flash, float downpour, bool offshore)
    {
        foreach (RainLayer layer in _layers)
        {
            if (offshore != (_layeredRain && layer == _layers[0])) continue;
            Color color = Color.Lerp(Color.Lerp(layer.Color, new Color(156, 192, 218), night * .33f),
                LightningTint, flash * .53f);
            for (int i = 0; i < layer.Count; i++)
            {
                Drop drop = layer.Drops[i];
                float density = DropDensity(drop.Tip.X, drop.Threshold, downpour);
                if (density <= .008f) continue;
                Vector2 velocity = Velocity(layer, drop);
                float surface = MathHelper.SmoothStep(0f, 1f, (drop.Tip.Y - SeaSurface) / 44f);
                float length = layer.Length * (.58f + drop.Variation * .66f + downpour * .28f) * (1f - surface * .55f);
                float opacity = layer.Opacity * density * (1f - surface * .58f) *
                    (.8f + drop.Variation * .4f + downpour * .30f + flash * .27f);
                Color lit = color;
                if (!offshore && OlympusSeaSurfaceLighting.HasLights)
                {
                    Vector2 midpoint = drop.Tip - Vector2.Normalize(velocity) * (length * .5f);
                    lit = OlympusSeaSurfaceLighting.LightSpray(color, midpoint, layer.DeepestContact, ref opacity);
                }
                DrawStreak(batch, drop.Tip - camera, velocity, layer.Width * (.75f + drop.Variation * .45f),
                    length, lit * Math.Clamp(opacity, 0f, 1f));
            }
        }
    }

    private void DrawImpacts(SpriteBatch batch, Vector2 camera, float night, float flash,
        Vector3 wavePhases, bool offshore)
    {
        Color tint = Color.Lerp(Color.Lerp(new Color(185, 204, 207), new Color(149, 174, 191), night),
            LightningTint, flash * .52f);
        foreach (Impact hit in _impacts)
        {
            if (hit.Remaining <= 0f || offshore != (hit.Depth < 0f)) continue;
            float age = hit.Duration - hit.Remaining;
            float progress = age / hit.Duration;
            float x = hit.X + hit.Drift * age;
            if ((int)(x / 16f) != (int)(hit.X / 16f) && !OpenWaterAtDepth(x, hit.Depth))
                continue;

            float depth = Math.Max(0f, hit.Depth / SurfaceReach);
            Vector2 center = new Vector2(x, SurfaceY(x, hit.Depth, wavePhases)) - camera;
            const float probe = 6f;
            float left = SurfaceY(x - probe, hit.Depth, wavePhases);
            float right = SurfaceY(x + probe, hit.Depth, wavePhases);
            float slope = (right - left) / (2f * probe);
            float glint = MathHelper.SmoothStep(.54f, 1f, (slope + .65f) / 1.25f);
            float distanceFade = offshore ? MathHelper.SmoothStep(.06f, .46f, 1f + hit.Depth / OlympusLayeredSea.HorizonDistance) :
                MathHelper.SmoothStep(.32f, 1f, depth / .45f) * MathHelper.SmoothStep(1f, 0f, (depth - .72f) / .28f);
            float fade = hit.Strength * distanceFade * glint * (1f + flash * .28f);

            float perspective = offshore ? MathHelper.Lerp(.43f, .21f, -hit.Depth / OlympusLayeredSea.HorizonDistance) :
                MathHelper.Lerp(.43f, 1.05f, depth);
            float width = MathHelper.Lerp(3f, 12f + hit.Variation * 13f, MathF.Sqrt(progress)) * perspective;
            Vector2 size = new(width, Math.Max(2.1f, width * (.20f + depth * .13f)));
            float ripple = MathHelper.SmoothStep(.35f, 1f, progress * 9f) *
                MathHelper.SmoothStep(1f, 0f, progress) * fade * .91f;
            Color rippleTint = offshore ? tint : OlympusSeaSurfaceLighting.LightSpray(tint, center + camera, hit.Depth, ref ripple);
            Rectangle source = OlympusRainAtlas.RippleCrest(hit.Variation);
            batch.Draw(_atlas, center, source, rippleTint * ripple, MathF.Atan(slope),
                new Vector2(source.Width, source.Height) * .5f, size / new Vector2(source.Width, source.Height),
                hit.Variation > .50f ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);

            if (age < 7f && depth > .24f && hit.Variation > .40f)
            {
                float life = 1f - age / 7f;
                float splash = fade * life * (.73f + hit.Variation * .34f);
                float up = 1.4f + hit.Variation * .65f;
                float drift = Math.Clamp(_wind * .33f, -.7f, .7f);
                float flight = age + .8f;
                Vector2 spray = center + new Vector2(flight * (drift + .64f), flight * (flight * .25f - up)) * perspective;
                Color sprayTint = OlympusSeaSurfaceLighting.LightSpray(tint, spray + camera, hit.Depth, ref splash);
                DrawStreak(batch, spray, new Vector2(drift + .64f, flight * .50f - up), 2.2f,
                    1.6f + life * 2.4f, sprayTint * splash);
                if (hit.Variation > .68f)
                {
                    Vector2 shed = center + new Vector2(flight * (drift - .78f), flight * (flight * .20f - up * .76f)) * perspective;
                    DrawStreak(batch, shed, new Vector2(drift - .78f, flight * .40f - up * .76f), 1.8f,
                        1.4f + life * 1.9f, sprayTint * (splash * .66f));
                }
            }
        }
    }

    private void DrawLightning(SpriteBatch batch, Vector2 camera, float flash)
    {
        Vector2 center = new Vector2(_lightningX, SeaSurface - 251f) - camera;
        DrawTexture(batch, OlympusRainAtlas.Glow, center - new Vector2(385f, 135f), new Vector2(770f, 245f),
            new Color(137, 168, 229) * (flash * .55f));
        DrawTexture(batch, OlympusRainAtlas.Mist, center + new Vector2(-270f, 252f), new Vector2(540f, 34f),
            new Color(151, 185, 233) * (flash * .35f));

        float core = Math.Clamp((flash - .21f) * 1.35f, 0f, .83f);
        if (core <= 0f) return;
        ReadOnlySpan<Vector2> bolt = [new(-145f, -55f), new(-112f, -37f), new(-85f, -42f), new(-69f, -21f),
            new(-26f, -25f), new(-5f, 0f), new(25f, -7f), new(62f, 17f), new(106f, 22f), new(131f, 45f)];
        ReadOnlySpan<Vector2> fork = [new(-5f, 0f), new(7f, 14f), new(34f, 21f), new(49f, 38f), new(77f, 46f)];
        DrawLightningPath(batch, center, bolt, core, 1.2f);
        DrawLightningPath(batch, center, fork, core * .61f, .85f);
    }

    private static void DrawLightningPath(SpriteBatch batch, Vector2 center, ReadOnlySpan<Vector2> path, float opacity, float width)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle source = new(0, 0, 1, 1);
        for (int i = 1; i < path.Length; i++)
        {
            Vector2 step = path[i] - path[i - 1];
            float fade = opacity * (1f - .48f * i / path.Length);
            batch.Draw(pixel, center + path[i - 1], source, new Color(111, 145, 235) * (fade * .38f), step.ToRotation(),
                new Vector2(0f, .5f), new Vector2(step.Length() + 1.2f, width + 3f), SpriteEffects.None, 0f);
            batch.Draw(pixel, center + path[i - 1], source, LightningTint * fade, step.ToRotation(),
                new Vector2(0f, .5f), new Vector2(step.Length() + .6f, width), SpriteEffects.None, 0f);
        }
    }

    private void DrawBreaker(SpriteBatch batch, Vector2 camera, OlympusDarkSeaWeather.RainEvent weather)
    {
        float progress = weather.Breaker;
        float fade = MathF.Sin(MathHelper.Pi * MathHelper.Clamp(progress * .84f + .12f, 0f, 1f));
        float x = weather.BreakerWorldX;
        Vector2 center = new Vector2(x, SeaSurface - OlympusStormSea.LiftAt(x)) - camera;
        DrawTexture(batch, OlympusRainAtlas.Mist, center - new Vector2(106f, 46f), new Vector2(212f, 48f),
            SprayTint * (fade * .65f));
        for (int i = 0; i < 31; i++)
        {
            float offset = MathF.Sin(i * 2.39f);
            float height = (9f + (i % 7) * 5f) * fade;
            Vector2 spray = center + new Vector2(offset * (44f + progress * 88f), -height);
            DrawStreak(batch, spray, new Vector2(weather.Direction * -.8f + offset, progress - .43f),
                2.3f, 4f + i % 6, SprayTint * (fade * .68f));
        }
    }

    private void DrawTexture(SpriteBatch batch, Rectangle source, Vector2 position, Vector2 size, Color tint) =>
        batch.Draw(_atlas, position, source, tint, 0f, Vector2.Zero,
            size / new Vector2(source.Width, source.Height), SpriteEffects.None, 0f);

    private void DrawStreak(SpriteBatch batch, Vector2 tip, Vector2 velocity, float width, float length, Color tint)
    {
        Rectangle source = OlympusRainAtlas.Streak;
        batch.Draw(_atlas, tip, source, tint, -MathF.Atan2(velocity.X, velocity.Y),
            new Vector2(source.Width * .5f, source.Height),
            new Vector2(width / source.Width, length / source.Height), SpriteEffects.None, 0f);
    }
}
