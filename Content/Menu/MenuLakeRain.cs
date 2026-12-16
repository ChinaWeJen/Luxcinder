using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Content.Menu;

internal sealed class MenuLakeRain
{
    // Reference positions correspond to MenuBackground2 at 960 x 540.
    private static readonly Rectangle Streak = new(4, 4, 16, 64);
    private static readonly Rectangle Ring = new(4, 76, 112, 112);
    private static readonly Vector2 StreakHead = new(8f, 58f);
    private static readonly Color RainLight = new(157, 190, 214);
    private static readonly Color WaterLight = new(132, 176, 204);
    private static readonly Color GemLight = new(130, 208, 240);
    private readonly Drop[] _air = new Drop[142];
    private readonly Drop[] _lake = new Drop[78];

    public MenuLakeRain(float loopSeconds)
    {
        var random = new Random(57319);
        for (int i = 0; i < _air.Length; i++)
        {
            float depth = random.NextSingle();
            float x = Range(random, -35f, 1000f);
            float y = Range(random, 278f, 344f);
            _air[i] = CreateDrop(random, new Vector2(x, y), depth, loopSeconds);
        }

        for (int i = 0; i < _lake.Length; i++)
        {
            float depth = random.NextSingle();
            float y = 341f + depth * 194f;
            float x;
            do
            {
                x = Range(random, OpenWaterLeft(y), 967f);
                // Keep the largest rings clear of the broken stones and the gem's main reflection.
            } while ((x > 666f && x < 786f && y > 456f && y < 488f)
                || (x > 426f && x < 529f && y > 429f && y < 474f));

            _lake[i] = CreateDrop(random, new Vector2(x, y), depth, loopSeconds);
        }
    }

    public void Draw(SpriteBatch batch, Texture2D atlas, float time, float scale)
    {
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        try
        {
            foreach (Drop drop in _lake)
            {
                float age = Age(time, drop);
                float life = 0.45f + drop.Depth * 0.42f;
                if (age < life)
                    DrawImpact(batch, atlas, drop, age / life, scale);
            }

            foreach (Drop drop in _air)
            {
                float age = Age(time, drop);
                DrawStreak(batch, atlas, drop, age - drop.Period, scale, 0.88f, fadeAtEnd: true);
            }
            foreach (Drop drop in _lake)
            {
                float age = Age(time, drop);
                DrawStreak(batch, atlas, drop, age - drop.Period, scale, 1f, fadeAtEnd: false);
            }
        }
        finally
        {
            batch.End();
        }
    }

    private static void DrawStreak(SpriteBatch batch, Texture2D atlas, Drop drop, float beforeContact,
        float scale, float strength, bool fadeAtEnd)
    {
        Vector2 head = drop.Contact + drop.Velocity * beforeContact;
        if (head.Y < 0f || head.Y > 560f)
            return;

        // The back of the streak contracts into the contact point on the last frame.
        float visible = MathHelper.Clamp(-beforeContact * 70f, 0f, 1f);
        float opacity = strength * drop.Opacity * visible;
        if (fadeAtEnd)
            opacity *= MathHelper.SmoothStep(0f, 1f, -beforeContact * 8f);

        var destination = new Rectangle((int)MathF.Round(head.X * scale), (int)MathF.Round(head.Y * scale),
            Math.Max(1, (int)MathF.Round((1.0f + drop.Depth * 1.1f) * scale)),
            Math.Max(1, (int)MathF.Round(drop.Length * (0.45f + 0.55f * visible) * scale)));
        float angle = -MathF.Atan2(drop.Velocity.X, drop.Velocity.Y);
        batch.Draw(atlas, destination, Streak, RainLight * opacity, angle, StreakHead, SpriteEffects.None, 0f);
    }

    private static void DrawImpact(SpriteBatch batch, Texture2D atlas, Drop drop, float age, float scale)
    {
        float perspective = drop.Depth;
        float gemDistance = ((drop.Contact - new Vector2(474f, 450f)) * new Vector2(1f, 2.7f)).Length();
        float reflectedLight = 1f - MathHelper.SmoothStep(0f, 1f, gemDistance / 212f);
        Color light = Color.Lerp(WaterLight, GemLight, reflectedLight);
        float energy = (0.43f + drop.Opacity * 0.95f) * (1f + reflectedLight * 0.40f);

        DrawRing(batch, atlas, drop.Contact, age, perspective, scale, light * (energy * 0.69f));
        if (age > 0.17f && perspective > 0.20f)
            DrawRing(batch, atlas, drop.Contact, (age - 0.17f) / 0.83f, perspective * 0.79f,
                scale, light * (energy * 0.23f));

        if (age < 0.19f)
        {
            float jump = age / 0.19f;
            float height = (1.2f + perspective * 4.2f) * 4f * jump * (1f - jump);
            var splash = new Rectangle((int)MathF.Round(drop.Contact.X * scale),
                (int)MathF.Round((drop.Contact.Y - height) * scale),
                Math.Max(1, (int)MathF.Round(scale)), Math.Max(1, (int)MathF.Round((1.5f + perspective * 2f) * scale)));
            batch.Draw(atlas, splash, Streak, light * (energy * (1f - jump) * 0.48f),
                0.12f, StreakHead, SpriteEffects.None, 0f);
        }
    }

    private static void DrawRing(SpriteBatch batch, Texture2D atlas, Vector2 center, float age,
        float depth, float scale, Color color)
    {
        float spread = age * (2f - age);
        float width = (5f + (7.5f + 23f * depth) * spread) * scale;
        float height = width * (0.18f + 0.21f * depth);
        float fade = MathHelper.SmoothStep(0f, 1f, age / 0.14f) *
            (1f - MathHelper.SmoothStep(0f, 1f, (age - 0.19f) / 0.81f));
        var bounds = new Rectangle((int)MathF.Round(center.X * scale - width * 0.5f),
            (int)MathF.Round(center.Y * scale - height * 0.5f),
            Math.Max(2, (int)MathF.Round(width)), Math.Max(1, (int)MathF.Round(height)));
        batch.Draw(atlas, bounds, Ring, color * fade);
    }

    private static float OpenWaterLeft(float y) => y switch
    {
        < 391f => MathHelper.Lerp(511f, 498f, (y - 341f) / 50f),
        < 434f => MathHelper.Lerp(498f, 637f, (y - 391f) / 43f),
        < 457f => MathHelper.Lerp(637f, 496f, (y - 434f) / 23f),
        < 479f => MathHelper.Lerp(496f, 396f, (y - 457f) / 22f),
        _ => MathHelper.Lerp(396f, 461f, (y - 479f) / 56f)
    };

    private static Drop CreateDrop(Random random, Vector2 contact, float depth, float loopSeconds)
    {
        float period = loopSeconds / random.Next(5, 10);
        float speed = Range(random, 218f, 378f) + depth * 52f;
        return new Drop(contact, new Vector2(speed * Range(random, 0.085f, 0.135f), speed),
            period, Range(random, 0f, period), depth, Range(random, 4f, 9f) + depth * 9f,
            Range(random, 0.25f, 0.54f) * (0.67f + depth * 0.33f));
    }

    private static float Age(float time, Drop drop) => (time + drop.Offset) % drop.Period;

    private static float Range(Random random, float from, float to) =>
        MathHelper.Lerp(from, to, random.NextSingle());

    private readonly record struct Drop(Vector2 Contact, Vector2 Velocity,
        float Period, float Offset, float Depth, float Length, float Opacity);
}
