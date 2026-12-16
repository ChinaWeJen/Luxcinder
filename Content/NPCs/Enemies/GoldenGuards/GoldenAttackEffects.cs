using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace Luxcinder.Content.NPCs.Enemies.GoldenGuards;

internal static class GoldenAttackEffects
{
    internal static readonly Color Copper = new(196, 86, 42);
    internal static readonly Color Amber = new(255, 183, 82);
    internal static readonly Color Ivory = new(255, 239, 187);
    private static readonly Color Outline = new(63, 34, 40);
    private static readonly Rectangle Pixel = new(0, 0, 1, 1);

    internal static void DrawCharge(SpriteBatch batch, Vector2 screen, Vector2 origin, Vector2 direction,
        float timer, int lockTick, int releaseTick, float length, float spread)
    {
        float charge = MathHelper.Clamp(timer / releaseTick, 0f, 1f);
        bool locked = timer >= lockTick;
        if (timer >= 4f)
        {
            int count = spread == 0f ? 0 : 1;
            for (int i = -count; i <= count; i++)
                DrawSightline(batch, screen, origin, direction.RotatedBy(i * spread), length,
                    charge, locked, i == 0);
        }

        Vector2 perpendicular = new(-direction.Y, direction.X);
        float width = spread == 0f ? 11f : 22f;
        float gap = MathHelper.Lerp(width, width * .29f, charge);
        float strength = .55f + charge * .4f;

        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 offset = perpendicular * (gap * side);
            Vector2 from = origin + offset - direction * (width * .32f);
            Vector2 tip = origin + offset * .75f + direction * (width * .12f);
            Vector2 to = origin + offset + direction * (width * .52f);
            Stroke(batch, screen, from, tip, 4f, Outline * strength);
            Stroke(batch, screen, tip, to, 4f, Outline * strength);
            Stroke(batch, screen, from, tip, 2f, Copper * strength);
            Stroke(batch, screen, tip, to, 2f, Color.Lerp(Copper, Amber, charge) * strength);
        }

        int motes = spread == 0f ? 4 : 6;
        for (int i = 0; i < motes; i++)
        {
            float t = (timer * .048f + i / (float)motes) % 1f;
            Vector2 offset = (i * MathHelper.TwoPi / motes + timer * .034f).ToRotationVector2();
            Vector2 point = origin + offset * ((1f - t) * width + 3f);
            Stroke(batch, screen, point + offset * 4f, point, 2f, Amber * (.32f + .44f * t));
        }

        DrawStar(batch, screen, origin, direction, 3f + charge * (spread == 0f ? 4f : 7f), strength);
    }

    private static void DrawSightline(SpriteBatch batch, Vector2 screen, Vector2 origin, Vector2 direction,
        float reach, float charge, bool locked, bool centerRay)
    {
        float end = 0f;
        for (float distance = 0f; distance <= reach; distance += 4f)
        {
            Vector2 probe = origin + direction * distance;
            if (!WorldGen.InWorld((int)(probe.X / 16f), (int)(probe.Y / 16f), 1) ||
                Collision.SolidCollision(probe - Vector2.One, 2, 2))
                break;

            end = distance;
        }

        Vector2 normal = new(-direction.Y, direction.X);
        float strength = locked ? (centerRay ? .66f : .54f) + charge * .17f : .23f + charge * .15f;
        float lineWidth = locked ? 2f : 1f;
        for (float start = 22f; start + 2f < end; start += 27f)
        {
            Vector2 a = origin + direction * start;
            Vector2 b = origin + direction * Math.Min(end - 2f, start + (centerRay ? 17f : 12f));
            Stroke(batch, screen, a, b, lineWidth + 2f, Outline * strength);
            Stroke(batch, screen, a, b, lineWidth, Amber * strength);
        }

        if (!locked)
            return;

        for (float distance = 74f; distance + 15f < end; distance += 108f)
        {
            Vector2 point = origin + direction * distance;
            Vector2 tail = point - direction * 7f;
            Stroke(batch, screen, tail + normal * 4f, point, 2f, Ivory * strength);
            Stroke(batch, screen, tail - normal * 4f, point, 2f, Ivory * strength);
        }
    }

    internal static void DrawDischarge(SpriteBatch batch, Vector2 screen, Vector2 origin, Vector2 direction, float timer, float spread)
    {
        float remaining = MathHelper.Clamp(1f - timer / 10f, 0f, 1f);
        DrawStar(batch, screen, origin, direction, (spread == 0f ? 15f : 23f) * remaining, remaining);

        if (spread != 0f)
            for (int i = -1; i <= 1; i += 2)
            {
                Vector2 branch = direction.RotatedBy(i * spread * 1.85f);
                Stroke(batch, screen, origin + branch * 8f, origin + branch * (8f + 22f * remaining), 3f, Amber * remaining);
            }
    }

    private static void DrawStar(SpriteBatch batch, Vector2 screen, Vector2 origin, Vector2 direction, float size, float opacity)
    {
        Vector2 normal = new(-direction.Y, direction.X);
        Stroke(batch, screen, origin - direction * size, origin + direction * size * 1.25f, 4f, Copper * opacity);
        Stroke(batch, screen, origin - normal * size * .62f, origin + normal * size * .62f, 4f, Copper * opacity);
        Stroke(batch, screen, origin - direction * size * .7f, origin + direction * size, 2f, Ivory * opacity);
        Stroke(batch, screen, origin - normal * size * .48f, origin + normal * size * .48f, 2f, Amber * opacity);
    }

    internal static void Stroke(SpriteBatch batch, Vector2 screen, Vector2 start, Vector2 end, float width, Color color)
    {
        Vector2 delta = end - start;
        float length = delta.Length();
        if (length < 1f)
            return;

        batch.Draw(TextureAssets.MagicPixel.Value, start - screen, Pixel, color, delta.ToRotation(),
            new Vector2(0, .5f), new Vector2(length, width), SpriteEffects.None, 0f);
    }
}
