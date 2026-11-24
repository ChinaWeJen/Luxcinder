using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

/// <summary>2-3 曼陀罗弹幕：5 发扇形散射，越靠外弧度越大（近似 a√x 的弧形轨迹）。</summary>
public sealed class MandalaArc : ModProjectile
{
    /// <summary>前向加速：出膛慢 → 逐渐压上来（场地大，最终速度要够）。</summary>
    private const float Acceleration = 0.55f;
    private const float MaxSpeed = 26f;

    public override string Texture => "Luxcinder/Assets/Textures/Particles/Particle_DiamondBloom";

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 200;
        Projectile.aiStyle = -1;
    }

    public override void AI()
    {
        float curve = Projectile.ai[0]; // -2..2：离中心线越远弧度越大
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 perpendicular = dir.RotatedBy(MathHelper.PiOver2);
        float sign = MathF.Sign(curve);
        if (sign == 0f)
            sign = 1f;

        // 慢 → 快：前向加速，封顶 MaxSpeed；横向分量保留原来的弧线
        float speed = MathF.Min(MaxSpeed, Projectile.velocity.Length() + Acceleration);
        Projectile.velocity = dir * speed + perpendicular * (sign * 0.05f * MathF.Abs(curve));
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;

        Lighting.AddLight(Projectile.Center, 0.32f, 0.05f, 0.42f);
        if (Main.rand.NextBool(2))
        {
            Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.PurpleTorch,
                -Projectile.velocity * 0.1f + Main.rand.NextVector2Circular(0.5f, 0.5f), 120, default, 1.0f);
            dust.noGravity = true;
        }
    }

    public override void OnKill(int timeLeft)
    {
        for (int i = 0; i < 5; i++)
        {
            Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.PurpleTorch,
                Main.rand.NextVector2Circular(2.2f, 2.2f), 100, default, 1.0f);
            dust.noGravity = true;
        }
    }
}
