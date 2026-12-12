using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

/// <summary>2-3 曼陀罗弹幕：5 发扇形散射，越靠外弧度越大（近似 a√x 的弧形轨迹）。</summary>
public sealed class MandalaArc : ModProjectile
{
    /// <summary>前向加速：出膛慢 → 逐渐压上来（场地大，最终速度要够）。</summary>
    private const float Acceleration = 0.55f;
    private const float MaxSpeed = 26f;

    /// <summary>起飞前的弹道预警：定在原地拉出直线弹道，之后才加速飞出去。</summary>
    public const int TelegraphTicks = 26;

    /// <summary>预警线长度（弧弹会转，但起点方向足够读）。</summary>
    private const float TelegraphLength = 620f;

    public override string Texture => "Luxcinder/Assets/Textures/Particles/Particle_DiamondBloom";

    private int Age => (int)Projectile.localAI[0];

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 200 + TelegraphTicks;
        Projectile.aiStyle = -1;
    }

    public override void AI()
    {
        int age = (int)Projectile.localAI[0]++;

        if (age < TelegraphTicks)
        {
            // 预警期原地蓄力：保持出发方向，不加速、不位移
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            Lighting.AddLight(Projectile.Center, 0.30f, 0.05f, 0.40f);
            return;
        }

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

    /// <summary>预警期绘制：一条柔光弹道 + 尖端落点光，26f 内从 0 拉满。</summary>
    public override bool PreDraw(ref Color lightColor)
    {
        if (Age >= TelegraphTicks)
            return true;

        Texture2D strip = ProceduralNoises.SoftStripPremultiplied;
        Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
        if (strip is not { IsDisposed: false } && bloom is not { IsDisposed: false })
            return false;

        float progress = MathHelper.Clamp(Age / (float)TelegraphTicks, 0f, 1f);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float angle = dir.ToRotation();
        Vector2 origin = Projectile.Center - Main.screenPosition;
        float length = TelegraphLength * MathHelper.Lerp(0.45f, 1f, progress);

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        SpriteBatch spriteBatch = Main.spriteBatch;

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, view);

        if (strip is { IsDisposed: false })
        {
            Vector2 texOrigin = new(0f, strip.Height * 0.5f);
            float width = MathHelper.Lerp(3f, 9f, progress);
            spriteBatch.Draw(strip, origin, null, new Color(150, 80, 235) * (0.10f + 0.26f * progress),
                angle, texOrigin, new Vector2(length / strip.Width, width / strip.Height), SpriteEffects.None, 0f);
            spriteBatch.Draw(strip, origin, null, new Color(235, 190, 255) * (0.06f + 0.24f * progress),
                angle, texOrigin, new Vector2(length / strip.Width, width * 0.30f / strip.Height), SpriteEffects.None, 0f);
        }

        if (bloom is { IsDisposed: false })
        {
            Vector2 tip = origin + dir * length;
            float pulse = 0.72f + 0.28f * MathF.Sin(Main.GlobalTimeWrappedHourly * 13f);
            spriteBatch.Draw(bloom, tip, null, new Color(255, 200, 255) * ((0.12f + 0.40f * progress) * pulse),
                0f, bloom.Size() * 0.5f, (8f + 16f * progress) / bloom.Width, SpriteEffects.None, 0f);
        }

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);

        return false;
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
