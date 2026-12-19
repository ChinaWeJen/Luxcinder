using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses;

/// <summary>Straight hostile icicle fired inward by the Frost Biting Giant Worm's opening orbit.</summary>
public sealed class FrostWormIceSpike : ModProjectile
{
    /// <summary>Warning-line duration before the icicle launches (half a second at 60 ticks per second).</summary>
    public const int WarningTicks = 30;

    /// <summary>180 tiles per second = 2880 px/s = 48 px per tick (16 px per tile, 3x the 60 tiles/s base).</summary>
    public const float Speed = 3f * 60f * 16f / 60f;

    public override string Texture => "Luxcinder/Assets/Textures/Particles/Particle_SharpTearClean";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 6;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.aiStyle = -1;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = 1;
        Projectile.timeLeft = WarningTicks + 120;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.scale = 0.5f;
    }

    public override bool? CanDamage() => Projectile.ai[0] <= 0f;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Projectile.ai[0] > 0f)
            return false;
        // Swept hit test: 48 px/tick would otherwise skip through a player hitbox between frames.
        float collisionPoint = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            Projectile.Center - Projectile.velocity,
            Projectile.Center,
            Projectile.width,
            ref collisionPoint);
    }

    /// <summary>Two bright flashes over the warning window (zero-based warning frame).</summary>
    public static float WarningFlashIntensity(int elapsedTicks)
    {
        float halfWave = MathF.PI / (WarningTicks / 4f);
        float wave = MathF.Max(0f, MathF.Cos((elapsedTicks - WarningTicks / 10f) * halfWave));
        return wave * wave;
    }

    public override void AI()
    {
        // ai0: remaining warning ticks (spawned with WarningTicks + 1 so the spawning tick counts
        // as the first preview frame); ai1: launch angle locked at spawn (never tracks the player);
        // ai2: warning-line length from the portal to the player's spawn-time position.
        if (Projectile.ai[0] > 0f)
        {
            Projectile.velocity = Vector2.Zero;
            Projectile.ai[0] -= 1f;
            float launchAngle = Projectile.ai[1];
            Vector2 direction = launchAngle.ToRotationVector2();
            Projectile.rotation = launchAngle + MathHelper.PiOver2;
            if (Projectile.ai[0] <= 0f)
                Projectile.velocity = direction * Speed;
            if (Main.netMode != NetmodeID.Server)
            {
                Lighting.AddLight(Projectile.Center, 0.08f, 0.22f, 0.40f);
                if (Main.rand.NextBool(4))
                {
                    Dust dust = Dust.NewDustPerfect(
                        Projectile.Center + Main.rand.NextVector2Circular(8f, 8f),
                        DustID.IceTorch,
                        -direction * Main.rand.NextFloat(0.5f, 1.4f),
                        120,
                        new Color(160, 230, 255),
                        0.9f);
                    dust.noGravity = true;
                }
            }
            if (Projectile.ai[0] > 0f)
                return;
        }

        if (Projectile.velocity.LengthSquared() > 0.0001f)
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;

        if (Main.netMode == NetmodeID.Server)
            return;

        Lighting.AddLight(Projectile.Center, 0.10f, 0.28f, 0.48f);
        if (Main.rand.NextBool(3))
        {
            Dust dust = Dust.NewDustPerfect(
                Projectile.Center,
                DustID.IceTorch,
                -Projectile.velocity * 0.08f + Main.rand.NextVector2Circular(0.6f, 0.6f),
                120,
                new Color(150, 225, 255),
                1.0f);
            dust.noGravity = true;
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        for (int i = 0; i < 6; i++)
        {
            Dust dust = Dust.NewDustPerfect(
                Projectile.Center,
                DustID.IceTorch,
                Main.rand.NextVector2Circular(2.2f, 2.2f),
                100,
                new Color(150, 225, 255),
                1.0f);
            dust.noGravity = true;
        }
    }

    private void DrawWarningLine()
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (pixel == null)
            return;
        float directionAngle = Projectile.ai[1];
        // Extend the locked warning ray well past the player so it always leaves the screen.
        float lineLength = MathF.Max(64f, Projectile.ai[2] + 3200f);
        int elapsed = Math.Clamp(WarningTicks - (int)Projectile.ai[0], 0, WarningTicks - 1);
        float progress = MathHelper.Clamp((elapsed + 1f) / WarningTicks, 0f, 1f);
        float flash = WarningFlashIntensity(elapsed);
        float brightness = (0.55f + 0.45f * progress) * (0.25f + 0.75f * flash);
        Vector2 start = Projectile.Center - Main.screenPosition;
        Vector2 origin = new Vector2(0f, 0.5f);
        // Thin DoG-style telegraph beam: soft outer glow, crisp icy middle, white-hot 1px core.
        Color glow = new Color(70, 165, 255, 0) * (brightness * 0.45f);
        Main.EntitySpriteDraw(pixel, start, new Rectangle(0, 0, 1, 1), glow, directionAngle, origin,
            new Vector2(lineLength, 5f + 3f * flash), SpriteEffects.None);
        Color middle = new Color(150, 226, 255, 0) * (brightness * 0.85f);
        Main.EntitySpriteDraw(pixel, start, new Rectangle(0, 0, 1, 1), middle, directionAngle, origin,
            new Vector2(lineLength, 1.6f + 1.2f * flash), SpriteEffects.None);
        Color core = new Color(240, 252, 255, 0) * (brightness * (0.55f + 0.45f * flash));
        Main.EntitySpriteDraw(pixel, start, new Rectangle(0, 0, 1, 1), core, directionAngle, origin,
            new Vector2(lineLength, 0.9f + 0.6f * flash), SpriteEffects.None);
        Texture2D spike = TextureAssets.Projectile[Type].Value;
        if (spike != null)
        {
            Color forming = new Color(190, 238, 255, 0) * ((0.25f + 0.5f * progress) * (0.35f + 0.65f * flash));
            Main.EntitySpriteDraw(spike, start, null, forming, directionAngle + MathHelper.PiOver2,
                spike.Size() * 0.5f, Projectile.scale * (0.4f + 0.25f * progress), SpriteEffects.None);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Projectile.ai[0] > 0f)
        {
            DrawWarningLine();
            return false;
        }
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Vector2 origin = texture.Size() * 0.5f;
        for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
        {
            if (Projectile.oldPos[i] == Vector2.Zero)
                continue;
            float progress = 1f - i / (float)Projectile.oldPos.Length;
            Color trail = new Color(120, 210, 255, 0) * (progress * progress * 0.35f);
            Vector2 position = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;
            Main.EntitySpriteDraw(texture, position, null, trail, Projectile.oldRot[i] == 0f ? Projectile.rotation : Projectile.oldRot[i],
                origin, Projectile.scale * (0.65f + progress * 0.15f), SpriteEffects.None);
        }

        Main.EntitySpriteDraw(texture, Projectile.Center - Main.screenPosition, null,
            new Color(190, 238, 255, 0), Projectile.rotation, origin, Projectile.scale, SpriteEffects.None);
        return false;
    }
}
