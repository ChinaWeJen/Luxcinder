#nullable enable

using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusScreenWind
{
    private const float Step = 1f / 60f;
    private readonly Random _random;
    private readonly Flake[] _flakes = new Flake[168];
    private bool _active;

    internal Vector3 Seed { get; private set; }

    internal OlympusScreenWind(Random? random = null)
    {
        _random = random ?? new Random();
        Reset();
    }

    internal void Reset()
    {
        Seed = new Vector3(Next(0f, 90f), Next(0f, 90f), Next(0f, 90f));
        _active = false;
    }

    internal void Update(float speed, float gust, float time, float exposure)
    {
        if (exposure < .004f)
        {
            _active = false;
            return;
        }

        bool populate = !_active;
        _active = true;
        for (int i = 0; i < _flakes.Length; i++)
        {
            ref Flake flake = ref _flakes[i];
            if (populate || flake.Age >= flake.Lifetime ||
                flake.Position.X < -.21f || flake.Position.X > 1.21f || flake.Position.Y > 1.11f)
                flake = Spawn(speed, populate);

            // Every trajectory responds to the common gust with its own inertia and flutter.
            float flutter = MathF.Sin(time * flake.Frequency + flake.Phase) * .050f +
                MathF.Sin(time * (flake.Frequency * .63f) - flake.Phase) * .032f;
            Vector2 target = new(speed * flake.Response * (.26f + gust * .48f) + flutter * .38f,
                flake.Fall + flutter * (.54f + gust * .36f));
            flake.Velocity = Vector2.Lerp(flake.Velocity, target, .12f);
            flake.Position += flake.Velocity * Step;
            flake.Age += Step;
        }
    }

    internal void Draw(SpriteBatch batch, Effect effect, Texture2D pixel, Vector4 sight, Color light, float exposure)
    {
        if (!_active)
            return;

        Viewport viewport = batch.GraphicsDevice.Viewport;
        Vector2 size = new(viewport.Width, viewport.Height);
        Vector2 center = new(sight.X, sight.Y);
        float scale = MathF.Sqrt(viewport.Height / 900f);
        effect.CurrentTechnique = effect.Techniques["OlympusWindSnow"];
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
        try
        {
            foreach (Flake flake in _flakes)
            {
                Vector2 position = flake.Position * size;
                Vector2 velocity = flake.Velocity * size;
                float distance = Vector2.Distance(position, center) / sight.Z;
                float clearance = MathHelper.SmoothStep(.20f, 1f, (distance - .35f) / 1.44f);
                float envelope = MathHelper.SmoothStep(0f, 1f, flake.Age / .32f) *
                    MathHelper.SmoothStep(0f, 1f, (flake.Lifetime - flake.Age) / .53f);
                float opacity = exposure * clearance * envelope * flake.Opacity;
                if (opacity < .005f)
                    continue;

                float length = flake.Size * scale + Math.Min(velocity.Length() * flake.Shutter, 22f * scale);
                int width = Math.Max(2, (int)MathF.Round(length));
                int height = Math.Max(1, (int)MathF.Round(flake.Size * scale));
                var destination = new Rectangle((int)position.X, (int)position.Y, width, height);
                batch.Draw(pixel, destination, new Rectangle(0, 0, 1, 1), light * opacity,
                    MathF.Atan2(velocity.Y, velocity.X), new Vector2(.5f), SpriteEffects.None, 0f);
            }
        }
        finally
        {
            batch.End();
        }
    }

    private Flake Spawn(float speed, bool populate)
    {
        float depth = MathF.Pow(_random.NextSingle(), 2.3f);
        float lifetime = Next(1.45f, 4.8f);
        float x = !populate && Math.Abs(speed) > .12f && _random.NextSingle() < .48f
            ? speed > 0f ? -.028f : 1.028f
            : Next(-.03f, 1.03f);
        float response = Next(.58f, 1.25f) * (.58f + depth * .89f);
        return new Flake
        {
            Position = new Vector2(x, Next(-.04f, 1.02f)),
            Velocity = new Vector2(speed * response * .51f, .02f),
            Age = populate ? Next(0f, lifetime) : 0f,
            Lifetime = lifetime,
            Response = response,
            Fall = Next(.003f, .057f) * (.62f + depth * .72f),
            Phase = Next(0f, MathF.Tau),
            Frequency = Next(1.4f, 4.7f),
            Size = (.94f + depth * 4.3f) * Next(.80f, 1.18f),
            Shutter = Next(.004f, .018f) * (.59f + depth * 1.21f),
            Opacity = Next(.12f, .70f) * (1f - depth * .38f)
        };
    }

    private float Next(float min, float max) => MathHelper.Lerp(min, max, _random.NextSingle());

    private struct Flake
    {
        internal Vector2 Position;
        internal Vector2 Velocity;
        internal float Age;
        internal float Lifetime;
        internal float Response;
        internal float Fall;
        internal float Phase;
        internal float Frequency;
        internal float Size;
        internal float Shutter;
        internal float Opacity;
    }
}
