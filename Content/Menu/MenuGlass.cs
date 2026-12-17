using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.ModLoader;

namespace Luxcinder.Content.Menu;

internal sealed class MenuGlass
{
    internal const string EffectPath = "Luxcinder/Assets/Shaders/MenuWindowFrost";
    private const float ReferenceHeight = 1080f;
    private const float RuinsTop = 1f + 2060f / 720f;
    private static readonly RainBead[] RainBeads =
    [
        new(new Vector2(0.129f, 0.23f), 9.0f, 122f, 12.9f, 0.8f, 0.12f),
        new(new Vector2(0.857f, 0.40f), 7.5f, 94f, 11.2f, 3.4f, -0.18f),
        new(new Vector2(0.924f, 0.12f), 3.9f, 68f, 13.7f, 6.8f, 0.23f),
        new(new Vector2(0.229f, 0.62f), 5.0f, 89f, 14.5f, 9.1f, -0.16f),
        new(new Vector2(0.071f, 0.53f), 3.4f, 52f, 10.9f, 5.7f, -0.22f),
        new(new Vector2(0.774f, 0.66f), 4.3f, 79f, 15.3f, 10.7f, 0.17f)
    ];
    private readonly Random _random;
    private readonly Deposit[] _deposits = new Deposit[5];
    private float _contactDelay;
    private float _mistPhase;
    private double _rainTime;
    private float _rainOpacity;
    private Asset<Texture2D> _cavePassage;
    private Asset<Texture2D> _caveForeground;
    private float _snowLine;
    private float _snowOpacity;

    public MenuGlass(Random random) => _random = random;

    // Own the background passes so all screen-space optics are independent of UI scaling.
    public void DrawBackground(SpriteBatch batch, Effect effect, Texture2D current, Texture2D incoming,
        bool mountain, Vector3 caveTravel, Vector2 shake,
        MenuSnowfall snowfall, float elapsedSeconds, bool deferForeground, float ribbonHeight)
    {
        Viewport viewport = batch.GraphicsDevice.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0)
            return;

        // Let the scene resume smoothly after the menu stops drawing.
        float step = MathHelper.Clamp(elapsedSeconds, 0f, 0.05f);
        _contactDelay = Math.Max(0f, _contactDelay - step);
        _mistPhase = (_mistPhase + step * 0.22f) % MathHelper.TwoPi;
        for (int i = 0; i < _deposits.Length; i++)
            _deposits[i].Age += step;

        Vector2 screen = new(viewport.Width, viewport.Height);
        effect.Parameters["uScreenSize"].SetValue(screen);
        Vector2 cover = Cover(current, screen);
        effect.Parameters["uCurrentCover"].SetValue(cover);
        effect.Parameters["uIncomingScene"].SetValue(incoming);
        effect.Parameters["uCaveTravel"].SetValue(caveTravel);
        effect.Parameters["uCaveShake"].SetValue(shake / ReferenceHeight);
        effect.Parameters["uMountainWeather"].SetValue(mountain ? 1f : 0f);
        _snowLine = mountain ? 1.1f : -0.1f;
        _rainOpacity = mountain ? 0f : 1f;
        if (caveTravel.Y != 0f)
        {
            float distance = caveTravel.Y > 0 ? caveTravel.X : 1f - caveTravel.X;
            float zoom = 1f - .035f * MathF.Sin(distance * MathF.PI) - .018f * shake.Length() / 8f;
            _snowLine = .5f + (.5f - distance * RuinsTop - shake.Y / ReferenceHeight) /
                (cover.Y * zoom);
            float ruinsLine = .5f + ((1f - distance) * RuinsTop - .5f - shake.Y / ReferenceHeight) /
                (cover.Y * zoom);
            _rainOpacity = 1f - MathHelper.SmoothStep(0f, 1f, (ruinsLine - 0.12f) / 0.58f);
        }
        if (_rainOpacity > 0f)
            _rainTime += step;
        _snowOpacity = MathHelper.SmoothStep(0f, 1f, (_snowLine + .03f) / .30f);
        if (caveTravel.Y != 0f)
        {
            const string path = "Luxcinder/Content/Menu/WallpaperMotion/";
            _cavePassage ??= ModContent.Request<Texture2D>(path + "CavePassage", AssetRequestMode.ImmediateLoad);
            _caveForeground ??= ModContent.Request<Texture2D>(path + "CavePassageForeground", AssetRequestMode.ImmediateLoad);
            effect.Parameters["uCavePassage"].SetValue(_cavePassage.Value);
            effect.Parameters["uCaveForeground"].SetValue(_caveForeground.Value);
        }
        effect.Parameters["uMistDrift"].SetValue(new Vector2(MathF.Sin(_mistPhase) * 0.23f, MathF.Cos(_mistPhase) * 0.15f));
        effect.Parameters["uSceneDepth"].SetValue(deferForeground ? 1f : 0f);
        effect.Parameters["uRibbonHeight"].SetValue(ribbonHeight);

        effect.CurrentTechnique = effect.Techniques["GlassFog"];
        batch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
        batch.Draw(current, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.White);
        batch.End();

        if (_snowOpacity > 0f)
        {
            snowfall.Update(batch.GraphicsDevice, this, step);
            DrawSnow(batch, snowfall, foreground: false);
        }

        if (!deferForeground)
            DrawForeground(batch, effect, current, snowfall, false, default);
    }


    public void DrawForeground(SpriteBatch batch, Effect effect, Texture2D current, MenuSnowfall snowfall,
        bool drawVeil, Color airTint)
    {
        Viewport viewport = batch.GraphicsDevice.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0)
            return;

        if (_snowOpacity <= 0f)
        {
            DrawRainBeads(batch, effect, current);
            return;
        }

        if (drawVeil)
        {
            effect.Parameters["uAirTint"].SetValue(airTint.ToVector3());
            effect.CurrentTechnique = effect.Techniques["FrontVeil"];
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, effect);
            batch.Draw(current, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.White);
            batch.End();
        }

        DrawSnow(batch, snowfall, foreground: true);

        Vector2 screen = new(viewport.Width, viewport.Height);
        float pixelScale = screen.Y / ReferenceHeight;
        effect.CurrentTechnique = effect.Techniques["Meltwater"];
        batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
        foreach (Deposit deposit in _deposits)
        {
            if (!deposit.Active)
                continue;

            float melt = deposit.Melt;
            float dried = MathHelper.SmoothStep(0f, 1f, (deposit.Age / deposit.Lifetime - 0.66f) / 0.34f);
            float runoff = MathHelper.SmoothStep(0f, 1f, (deposit.Age - deposit.MeltTime - 0.40f) /
                (deposit.Lifetime * 0.84f - deposit.MeltTime - 0.40f));
            Vector2 center = deposit.Anchor * screen;
            Vector2 slide = new(deposit.Skew * runoff * 4.8f, deposit.Runoff * runoff);
            float radius = deposit.Radius * (0.63f + 0.37f * melt) * (1f - 0.26f * dried);
            float weather = SnowAt(deposit.Anchor.Y, radius * 2.5f / ReferenceHeight);
            if (weather <= 0f)
                continue;
            float wetness = MathHelper.SmoothStep(0f, 1f, melt * 1.45f) * (1f - dried) * weather;
            DrawBead(batch, effect, current, center + slide * pixelScale, radius * pixelScale,
                0.87f + 0.31f * melt + 0.24f * runoff, deposit.Skew, wetness,
                Math.Max(0.01f, slide.Y / radius), 1f);

            Vector2 satellite = new(deposit.Skew * deposit.Radius * 1.26f, -deposit.Radius * 0.66f + runoff * 6f);
            DrawBead(batch, effect, current, center + satellite * pixelScale,
                radius * 0.29f * pixelScale, 0.91f, -deposit.Skew, wetness * 0.74f, 0.01f, 0.76f);
        }
        batch.End();

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        foreach (Deposit deposit in _deposits)
        {
            if (!deposit.Active || deposit.Age >= deposit.MeltTime)
                continue;

            float melt = deposit.Melt;
            Vector2 center = deposit.Anchor * screen;
            float size = deposit.SnowSize * pixelScale * (1f - 0.73f * melt);
            float weather = SnowAt(deposit.Anchor.Y, deposit.SnowSize / ReferenceHeight);
            snowfall.DrawAdhered(batch, center, size, deposit.Shape, deposit.Rotation, (1f - melt) * 0.86f * weather);
            snowfall.DrawAdhered(batch, center + new Vector2(deposit.Skew * 0.62f, 0.28f) * size,
                size * 0.37f, deposit.Shape, -deposit.Rotation, (1f - melt) * 0.54f * weather);
        }
        batch.End();
    }

    private void DrawSnow(SpriteBatch batch, MenuSnowfall snowfall, bool foreground)
    {
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        snowfall.Draw(batch, foreground, _snowLine, _snowOpacity);
        batch.End();
    }

    private void DrawRainBeads(SpriteBatch batch, Effect effect, Texture2D wallpaper)
    {
        if (_rainOpacity <= 0f)
            return;

        Viewport viewport = batch.GraphicsDevice.Viewport;
        Vector2 screen = new(viewport.Width, viewport.Height);
        float scale = screen.Y / ReferenceHeight;
        effect.CurrentTechnique = effect.Techniques["Meltwater"];
        batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
        try
        {
            foreach (RainBead bead in RainBeads)
            {
                float age = (float)((_rainTime + bead.Offset) % bead.Period);
                float wetness = _rainOpacity * MathHelper.SmoothStep(0f, 1f, age / 0.19f) *
                    (1f - MathHelper.SmoothStep(0f, 1f, (age - 4.1f) / 2f));
                if (wetness <= 0.008f)
                    continue;

                float travel = MathHelper.Clamp((age - 0.6f) / 3.85f, 0f, 1f);
                float slide = bead.Runoff * travel * travel;
                float radius = bead.Radius * (1f - 0.27f * travel);
                Vector2 center = bead.Anchor * screen + new Vector2(-bead.Skew * 0.19f, 1f) * (slide * scale);
                float stretch = 1.04f + 0.54f * MathHelper.SmoothStep(0f, 1f, travel * 1.4f);
                DrawBead(batch, effect, wallpaper, center, radius * scale, stretch, bead.Skew,
                    wetness * 0.86f, MathHelper.Clamp(slide / radius, 0.01f, 11f), 1.18f);
            }
        }
        finally
        {
            batch.End();
        }
    }

    private float SnowAt(float y, float radius) =>
        _snowOpacity * MathHelper.SmoothStep(0f, 1f, (_snowLine - y - radius) / .10f);

    public bool TryLand(Vector2 anchor, float snowSize, int shape, float rotation)
    {
        if (SnowAt(anchor.Y, snowSize / ReferenceHeight) < 0.95f ||
            _contactDelay > 0f || anchor.X < 0.045f || anchor.X > 0.955f ||
            (MathF.Abs(anchor.X - 0.5f) < 0.18f && anchor.Y < 0.76f))
            return false;

        for (int i = 0; i < _deposits.Length; i++)
        {
            if (_deposits[i].Active)
                continue;

            float size = MathHelper.Clamp(snowSize * 1.08f, 22f, 39f);
            _deposits[i] = new Deposit
            {
                Anchor = anchor,
                Shape = shape,
                Rotation = rotation,
                SnowSize = size,
                Radius = size * 0.48f,
                MeltTime = Range(1.40f, 2.05f),
                Lifetime = Range(5.8f, 8.6f),
                Runoff = Range(17f, 48f) * size / 30f,
                Skew = (_random.Next(2) == 0 ? -1f : 1f) * Range(0.64f, 1f)
            };
            _contactDelay = Range(0.75f, 1.35f);
            return true;
        }
        return false;
    }

    private static void DrawBead(SpriteBatch batch, Effect effect, Texture2D wallpaper, Vector2 center, float radius,
        float stretch, float skew, float wetness, float track, float bevel)
    {
        if (wetness < 0.008f || radius < 0.75f)
            return;

        float halfWidth = 1.55f * radius;
        float top = Math.Max(stretch + 0.32f, track + 0.35f) * radius;
        float bottom = (stretch + 0.32f) * radius;
        var quad = new Rectangle((int)MathF.Floor(center.X - halfWidth), (int)MathF.Floor(center.Y - top),
            (int)MathF.Ceiling(halfWidth * 2f) + 1, (int)MathF.Ceiling(top + bottom) + 1);
        var pivot = new Vector2((center.X - quad.X) / quad.Width, (center.Y - quad.Y) / quad.Height);
        effect.Parameters["uDropRect"].SetValue(new Vector4(quad.X, quad.Y, quad.Width, quad.Height));
        effect.Parameters["uDropShape"].SetValue(new Vector4(pivot, radius, stretch));
        effect.Parameters["uDropOptics"].SetValue(new Vector4(skew, wetness, track, bevel));
        batch.Draw(wallpaper, quad, Color.White);
    }

    private static Vector2 Cover(Texture2D texture, Vector2 screen)
    {
        Vector2 size = new(texture.Width, texture.Height);
        return screen / (size * CoverScale(size, screen));
    }

    internal static float CoverScale(Vector2 size, Vector2 screen) => Math.Max(screen.X / size.X, screen.Y / size.Y);

    private float Range(float min, float max) => MathHelper.Lerp(min, max, _random.NextSingle());

    private readonly record struct RainBead(Vector2 Anchor, float Radius, float Runoff,
        float Period, float Offset, float Skew);

    private struct Deposit
    {
        public Vector2 Anchor;
        public int Shape;
        public float Rotation;
        public float SnowSize;
        public float Radius;
        public float MeltTime;
        public float Lifetime;
        public float Runoff;
        public float Skew;
        public float Age;

        public readonly bool Active => Age < Lifetime;
        public readonly float Melt => MathHelper.SmoothStep(0f, 1f, Age / MeltTime);
    }
}
