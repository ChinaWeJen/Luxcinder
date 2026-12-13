using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Content.Menu;

internal sealed class MenuGlass
{
    internal const string EffectPath = "Luxcinder/Assets/Shaders/MenuWindowFrost";
    private const float ReferenceHeight = 1080f;
    private readonly Random _random;
    private readonly Deposit[] _deposits = new Deposit[5];
    private float _contactDelay;
    private float _mistPhase;

    public MenuGlass(Random random) => _random = random;

    // Own the background passes so all screen-space optics are independent of UI scaling.
    public void DrawBackground(SpriteBatch batch, Effect effect, Texture2D current, Texture2D incoming, float transition,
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
        effect.Parameters["uCurrentCover"].SetValue(Cover(current, screen));
        effect.Parameters["uIncomingCover"].SetValue(Cover(incoming, screen));
        effect.Parameters["uIncomingScene"].SetValue(incoming);
        effect.Parameters["uThemeBlend"].SetValue(transition);
        effect.Parameters["uMistDrift"].SetValue(new Vector2(MathF.Sin(_mistPhase) * 0.23f, MathF.Cos(_mistPhase) * 0.15f));
        effect.Parameters["uSceneDepth"].SetValue(deferForeground ? 1f : 0f);
        effect.Parameters["uRibbonHeight"].SetValue(ribbonHeight);

        effect.CurrentTechnique = effect.Techniques["GlassFog"];
        batch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
        batch.Draw(current, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.White);
        batch.End();

        snowfall.Update(batch.GraphicsDevice, this, step);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        snowfall.Draw(batch, foreground: false);
        batch.End();

        if (!deferForeground)
            DrawForeground(batch, effect, current, snowfall, false, default);
    }


    public void DrawForeground(SpriteBatch batch, Effect effect, Texture2D current, MenuSnowfall snowfall,
        bool drawVeil, Color airTint)
    {
        Viewport viewport = batch.GraphicsDevice.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0)
            return;

        if (drawVeil)
        {
            effect.Parameters["uAirTint"].SetValue(airTint.ToVector3());
            effect.CurrentTechnique = effect.Techniques["FrontVeil"];
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, effect);
            batch.Draw(current, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.White);
            batch.End();
        }

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        snowfall.Draw(batch, foreground: true);
        batch.End();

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
            float wetness = MathHelper.SmoothStep(0f, 1f, melt * 1.45f) * (1f - dried);
            float radius = deposit.Radius * (0.63f + 0.37f * melt) * (1f - 0.26f * dried);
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
            snowfall.DrawAdhered(batch, center, size, deposit.Shape, deposit.Rotation, (1f - melt) * 0.86f);
            snowfall.DrawAdhered(batch, center + new Vector2(deposit.Skew * 0.62f, 0.28f) * size,
                size * 0.37f, deposit.Shape, -deposit.Rotation, (1f - melt) * 0.54f);
        }
        batch.End();
    }

    public bool TryLand(Vector2 anchor, float snowSize, int shape, float rotation)
    {
        if (_contactDelay > 0f || anchor.X < 0.045f || anchor.X > 0.955f ||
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
        float scale = Math.Max(screen.X / texture.Width, screen.Y / texture.Height);
        return screen / (new Vector2(texture.Width, texture.Height) * scale);
    }

    private float Range(float min, float max) => MathHelper.Lerp(min, max, _random.NextSingle());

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
