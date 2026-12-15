using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

/// <summary>2-3 曼陀罗弹幕：9 发扇形散射，越靠外弧度越大（近似 a√x 的弧形轨迹）。</summary>
public sealed class MandalaArc : ModProjectile
{
    /// <summary>前向加速：出膛慢 → 逐渐压上来（场地大，最终速度要够）。</summary>
    private const float Acceleration = 0.55f;
    private const float MaxSpeed = 26f;

    /// <summary>枯萎星火贴图是 256×80、横向 4 帧，必须自己取帧绘制。</summary>
    private const int SpriteFrameCount = 4;
    private const int SpriteFrameTicks = 6;
    private const float SpriteScale = 0.5f;

    /// <summary>起飞前的弹道预警：定在原地拉出直线弹道，之后才加速飞出去。</summary>
    public const int TelegraphTicks = 26;

    /// <summary>预警线长度（弧弹会转，但起点方向足够读）。</summary>
    private const float TelegraphLength = 620f;

    public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/DecayedProjectile1";

    private int Age => (int)Projectile.localAI[0];

    public override void SetStaticDefaults()
    {
        // 线性拖尾：按历史轨迹点连成条带（14 段足够读完 26px/t 的弧线）。
        ProjectileID.Sets.TrailCacheLength[Type] = 14;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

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
        AnimateSprite();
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

    private void AnimateSprite()
    {
        Projectile.frameCounter++;
        if (Projectile.frameCounter >= SpriteFrameTicks)
        {
            Projectile.frameCounter = 0;
            Projectile.frame = (Projectile.frame + 1) % SpriteFrameCount;
        }
    }

    /// <summary>预警期画弹道；起飞后画本体（枯萎星火 4 帧横向贴图，必须自己取帧）。</summary>
    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D strip = ProceduralNoises.SoftStripPremultiplied;
        Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
        Texture2D body = TextureAssets.Projectile[Type].Value;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        SpriteBatch spriteBatch = Main.spriteBatch;

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, view);

        if (Age < TelegraphTicks)
        {
            float progress = MathHelper.Clamp(Age / (float)TelegraphTicks, 0f, 1f);
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            float angle = dir.ToRotation();
            Vector2 origin = Projectile.Center - Main.screenPosition;
            float length = TelegraphLength * MathHelper.Lerp(0.45f, 1f, progress);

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
        }
        else if (body is not null)
        {
            // 线性拖尾：把历史轨迹点连成条带，越旧越细越暗（线性衰减）。
            if (strip is { IsDisposed: false })
            {
                Vector2 half = new(Projectile.width * 0.5f, Projectile.height * 0.5f);
                Vector2 stripOrigin = new(0f, strip.Height * 0.5f);
                int last = Projectile.oldPos.Length;
                for (int i = last - 1; i > 0; i--)
                {
                    Vector2 tailPos = Projectile.oldPos[i];
                    Vector2 headPos = Projectile.oldPos[i - 1];
                    if (tailPos == Vector2.Zero || headPos == Vector2.Zero)
                        continue;

                    Vector2 tail = tailPos + half;
                    Vector2 head = headPos + half;
                    Vector2 delta = head - tail;
                    float length = delta.Length();
                    if (length < 0.5f)
                        continue;

                    float t = 1f - i / (float)last;   // 0 = 最旧，1 = 最新
                    float width = MathHelper.Lerp(2f, 11f, t);
                    Vector2 along = new Vector2(length / strip.Width, width / strip.Height);
                    Vector2 alongCore = new Vector2(length / strip.Width, width * 0.35f / strip.Height);
                    float rot = delta.ToRotation();

                    spriteBatch.Draw(strip, tail, null, new Color(165, 75, 250) * (0.05f + 0.28f * t),
                        rot, stripOrigin, along, SpriteEffects.None, 0f);
                    spriteBatch.Draw(strip, tail, null, new Color(255, 200, 255) * (0.04f + 0.24f * t),
                        rot, stripOrigin, alongCore, SpriteEffects.None, 0f);
                }
            }

            int frameWidth = body.Width / SpriteFrameCount;
            if (frameWidth > 0)
            {
                Rectangle source = new(frameWidth * Projectile.frame, 0, frameWidth, body.Height);
                Vector2 origin = new(frameWidth * 0.5f, body.Height * 0.5f);
                spriteBatch.Draw(body, Projectile.Center - Main.screenPosition, source,
                    Color.White, Projectile.rotation, origin, SpriteScale, SpriteEffects.None, 0f);
            }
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
