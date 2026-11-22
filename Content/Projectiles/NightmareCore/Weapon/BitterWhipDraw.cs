using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.NightmareCore.Weapon;

/// <summary>
/// 苦恨鞭的鞭身绘制（2026-11-21）：
/// 右键钩住时把鞭子从手铺到敌人身上，分段规则与 <c>Main.DrawWhip_WhipBland</c> 一致（原版观感），
/// 不做断节 / 行波 / 倒钩这些自定义花活。
/// </summary>
public static class BitterWhipDraw
{
    /// <summary>把一段甩出去的鞭子铺成控制点：手 → 目标；sagFactor = 0 时是笔直的一条线。</summary>
    public static void BuildTetherPoints(List<Vector2> points, Vector2 start, Vector2 end, int count,
        float sagFactor = 1f)
    {
        points.Clear();

        Vector2 delta = end - start;
        float length = delta.Length();
        float sag = MathHelper.Min(42f, length * 0.10f) * sagFactor;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)(count - 1);
            points.Add(Vector2.Lerp(start, end, t) + new Vector2(0f, sag * 4f * t * (1f - t)));
        }
    }

    /// <summary>沿控制点逐段画鞭子（贴图分段与 <c>Main.DrawWhip_WhipBland</c> 一致）。</summary>
    public static void Draw(List<Vector2> points, Color body, Color tipColor, float tipScale, bool flip)
    {
        if (points.Count < 2)
            return;

        Texture2D texture = TextureAssets.Projectile[ModContent.ProjectileType<BitterProjectile>()].Value;
        if (texture is null || texture.IsDisposed)
            return;

        Rectangle frame = texture.Frame(1, 5);
        int frameHeight = frame.Height;
        Rectangle source = frame;
        source.Height -= 2;
        Vector2 origin = source.Size() * 0.5f;
        Vector2 position = points[0];
        SpriteEffects effects = flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        for (int i = 0; i < points.Count - 1; i++)
        {
            Rectangle src = source;
            Vector2 segmentOrigin = origin;
            Color color = body;
            float scale = 1f;

            if (i == 0)
                segmentOrigin.Y -= 4f;
            else
                src.Y = frameHeight * (1 + i % 3);

            if (i == points.Count - 2)
            {
                src.Y = frameHeight * 4;
                color = tipColor;
                scale = tipScale;
            }

            Vector2 step = points[i + 1] - points[i];
            float rotation = step.ToRotation() - MathHelper.PiOver2;

            Main.EntitySpriteDraw(texture, position - Main.screenPosition, src, color,
                rotation, segmentOrigin, scale, effects, 0f);

            position += step;
        }
    }
}
