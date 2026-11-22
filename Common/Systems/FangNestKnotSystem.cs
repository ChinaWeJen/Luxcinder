using System;
using Luxcinder.Content.NPCs.Bosses;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Luxcinder.Content.World.FangCrimson;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>A nonblocking, source-bound silk object drawn with one-pixel samples and no new world tiles.</summary>
[Autoload(Side = ModSide.Client)]
public sealed class FangNestKnotSystem : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FleshSacrificedFang;
    private static bool Visible(out FleshSacrificedFang fang)
    {
        fang = null;
        if (Main.gameMenu || !FangArenaSystem.HasArena || Main.LocalPlayer.dead
            || !FangArenaSystem.Contains(Main.LocalPlayer, 40)) return false;
        if (FangArenaSystem.Resident?.ModNPC is not FleshSacrificedFang actor) return false;
        if (Collision.SolidCollision(FangArenaSystem.KnotWorld - new Vector2(16, 21), 32, 42)) return false;
        Vector2 delta = FangArenaSystem.KnotWorld - Main.screenPosition;
        if (delta.X < -1200 || delta.Y < -1200 || delta.X > Main.screenWidth + 1200 || delta.Y > Main.screenHeight + 1200) return false;
        fang = actor; return true;
    }

    public override void PostUpdateDusts()
    {
        if (!Visible(out _)) return;
        Lighting.AddLight(FangArenaSystem.KnotWorld, .20f, .065f, .055f);
    }

    public override void PostDrawTiles()
    {
        if (!Visible(out FleshSacrificedFang fang)) return;
        var batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try { DrawKnot(batch, fang); }
        finally { batch.End(); }
    }

    private static void DrawKnot(SpriteBatch batch, FleshSacrificedFang fang)
    {
        Vector2 knot = FangArenaSystem.KnotWorld, junction = FangArenaSystem.CocoonWorld;
        var input = Main.LocalPlayer.GetModPlayer<FangNestInteractionPlayer>();
        float tension = fang.IsNestDormant ? fang.NestPullProgress : 1f;
        if (fang.IsNestDormant && input.Pulling && (fang.NestPuller < 0 || fang.NestPuller == Main.myPlayer))
            tension = Math.Max(tension, input.LocalTicks / (float)FangNestPull.RequiredTicks);
        float time = (float)Main.GlobalTimeWrappedHourly;
        bool pulse = fang.IsNestAwakening && fang.NestWakeTick <= FangNestAwakening.PulseTicks;
        float front = pulse ? fang.NestWakeTick / (float)FangNestAwakening.PulseTicks : -1f;
        Vector2 top = knot - new Vector2(0, 20);
        Vector2 attachment = fang.NestSilkAttachment;
        Color light = Lighting.GetColor((int)knot.X / 16, (int)knot.Y / 16);
        float brightness = Math.Clamp((light.R + light.G + light.B) / 765f + .18f, .28f, 1f);
        Color silk = Shade(new Color(164, 121, 123), brightness);
        // The hanging knot remains tied to its cocoon; the temporary strand to the foot releases after the vibration.
        DrawSilk(batch, top, junction - new Vector2(42, 68), junction, silk, tension, time, front, 0f, .4f);
        if (fang.IsNestDormant || pulse)
            DrawSilk(batch, junction, (junction + attachment) * .5f + new Vector2(0, 20), attachment,
                silk * .65f, tension, time, front, .4f, 1f);
        float rx = 14f * (1f - tension * .16f), ry = 21f + tension * 2f;
        Vector2 center = knot + new Vector2(MathF.Sin(time * 1.4f) * (1f - tension), tension * 2f);
        Color shell = Shade(new Color(81, 39, 45), brightness);
        Color fiber = Shade(Color.Lerp(new Color(157, 106, 110), new Color(204, 142, 128), tension), brightness);
        for (int row = -20; row <= 20; row += 2)
        {
            float u = row / ry;
            float width = rx * MathF.Sqrt(Math.Max(0f, 1f - u * u));
            Line(batch, center + new Vector2(-width, row), center + new Vector2(width, row), shell, 2f);
        }
        for (int i = 0; i < 20; i++)
        {
            float a = i * MathHelper.TwoPi / 20f, b = (i + 1) * MathHelper.TwoPi / 20f;
            Line(batch, center + new Vector2(MathF.Cos(a) * rx, MathF.Sin(a) * ry),
                center + new Vector2(MathF.Cos(b) * rx, MathF.Sin(b) * ry), fiber, 1.4f);
        }
        for (int y = -15; y <= 15; y += 5)
        {
            float width = rx * MathF.Sqrt(Math.Max(0f, 1f - y * y / (ry * ry))) * .86f;
            Line(batch, center + new Vector2(-width, y - 2), center + new Vector2(width, y + 2), fiber * .8f, 1f);
            Line(batch, center + new Vector2(-width, y + 2), center + new Vector2(width, y - 2), fiber * .5f, 1f);
        }
        // A restrained blood seam opens in steps, so the hold reads through deformation and sound.
        for (int i = 0; i < 6; i++)
        {
            if (i > 1 + tension * 4f) break;
            Vector2 a = center + new Vector2(i % 2 == 0 ? -1f : 2f, -14 + i * 5);
            Vector2 b = center + new Vector2(i % 2 == 0 ? 2f : -1f, -9 + i * 5);
            Line(batch, a, b, Shade(new Color(172, 58, 57), brightness), 1f + tension);
        }
    }

    private static Color Shade(Color color, float value)
        => new((byte)(color.R * value), (byte)(color.G * value), (byte)(color.B * value), color.A);
    private static void DrawSilk(SpriteBatch batch, Vector2 a, Vector2 control, Vector2 b, Color color,
        float tension, float time, float front, float from, float to)
    {
        Vector2 previous = a;
        for (int i = 1; i <= 24; i++)
        {
            float t = i / 24f, inv = 1f - t;
            Vector2 point = inv * inv * a + 2f * inv * t * control + t * t * b;
            point.X += MathF.Sin(t * 24f - time * 12f) * MathF.Sin(t * MathF.PI) * (.35f + tension * 1.3f);
            float path = MathHelper.Lerp(from, to, t);
            float flash = front < 0 ? 0f : Math.Max(0f, 1f - MathF.Abs(front - path) * 8f);
            Line(batch, previous, point, Color.Lerp(color, new Color(235, 163, 132), flash * .85f), 1f + flash);
            previous = point;
        }
    }
    private static void Line(SpriteBatch batch, Vector2 a, Vector2 b, Color color, float width)
    {
        Vector2 delta = b - a; float length = delta.Length();
        if (length < .1f) return;
        batch.Draw(TextureAssets.MagicPixel.Value, a - Main.screenPosition, new Rectangle(0, 0, 1, 1), color,
            MathF.Atan2(delta.Y, delta.X), new Vector2(0f, .5f), new Vector2(length, width), SpriteEffects.None, 0f);
    }

    public override void PostDrawInterface(SpriteBatch spriteBatch)
    {
        if (!Visible(out FleshSacrificedFang fang) || !fang.IsNestDormant || !FangNestInteractionPlayer.InputAvailable
            || !FangArenaSystem.CanPull(Main.LocalPlayer, fang.NPC)) return;
        var input = Main.LocalPlayer.GetModPlayer<FangNestInteractionPlayer>();
        if (!input.Pulling && !FangNestInteractionPlayer.Hovering(FangArenaSystem.KnotWorld)) return;
        string key = fang.NestPuller >= 0 && fang.NestPuller != Main.myPlayer ? "KnotOccupied" : input.Pulling ? "KnotPulling" : "KnotHint";
        string text = Language.GetTextValue("Mods.Luxcinder.FangArena." + key);
        Vector2 measured = FontAssets.MouseText.Value.MeasureString(text);
        float uiWidth = Main.screenWidth / Main.UIScale, uiHeight = Main.screenHeight / Main.UIScale;
        float scale = Math.Min(.8f, Math.Max(1f, uiWidth - 32f) / Math.Max(1f, measured.X));
        Vector2 size = measured * scale;
        Vector2 position = Vector2.Transform(FangArenaSystem.KnotWorld - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix) / Main.UIScale;
        float left = size.X * .5f + 16f;
        position.X = Math.Clamp(position.X, left, Math.Max(left, uiWidth - left));
        position.Y = Math.Clamp(position.Y + 48f, 32f, Math.Max(32f, uiHeight - size.Y - 32f));
        Utils.DrawBorderString(spriteBatch, text, position, new Color(225, 187, 167), scale, .5f);
    }
}
