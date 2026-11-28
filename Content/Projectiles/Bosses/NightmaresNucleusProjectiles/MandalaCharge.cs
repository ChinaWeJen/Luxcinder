using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

/// <summary>
/// 2-3 曼陀罗的「前摇」：本体花 45f 把粒子吸进眼睛里聚能，结束时由本体发射引导弹。
/// 纯表现，无伤害、无碰撞；位置每帧跟住本体（ai[1] = 本体 whoAmI + 1）。
/// </summary>
public sealed class MandalaCharge : ModProjectile
{
    public const int WindupTicks = 45;

    /// <summary>本体激光原点相对 Center 的偏移（与 NightmaresNucleus.GetLaserOrigin 一致）。</summary>
    private static readonly Vector2 OriginOffset = new(-5f, 0.18f);

    public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

    private int BossId => (int)Projectile.ai[1] - 1;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = WindupTicks;
        Projectile.aiStyle = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int bossId = BossId;
        if (bossId < 0 || bossId >= Main.maxNPCs || !Main.npc[bossId].active)
        {
            Projectile.Kill();
            return;
        }

        NPC boss = Main.npc[bossId];
        Projectile.Center = boss.Center + new Vector2(OriginOffset.X, boss.height * OriginOffset.Y);

        if (Main.dedServ)
            return;

        // 外圈往里吸的粒子：越接近发射越密、越快
        int age = WindupTicks - Projectile.timeLeft;
        float progress = MathHelper.Clamp(age / (float)WindupTicks, 0f, 1f);
        if (Main.rand.NextBool(2))
        {
            float angle = Main.rand.NextFloat(MathHelper.TwoPi);
            float radius = MathHelper.Lerp(150f, 20f, progress) * Main.rand.NextFloat(0.7f, 1.2f);
            Vector2 spawn = Projectile.Center + angle.ToRotationVector2() * radius;
            Vector2 velocity = (Projectile.Center - spawn) * (0.06f + 0.10f * progress);

            Dust dust = Dust.NewDustPerfect(spawn, DustID.PurpleTorch, velocity, 120, default,
                MathHelper.Lerp(0.8f, 1.35f, progress));
            dust.noGravity = true;
        }

        Lighting.AddLight(Projectile.Center, 0.40f + 0.5f * progress, 0.10f, 0.62f + 0.5f * progress);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
        if (bloom is not { IsDisposed: false })
            return false;

        int age = WindupTicks - Projectile.timeLeft;
        float progress = MathHelper.Clamp(age / (float)WindupTicks, 0f, 1f);
        float eased = progress * progress;

        Vector2 center = Projectile.Center - Main.screenPosition;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        SpriteBatch spriteBatch = Main.spriteBatch;

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, view);

        // 1) 内吸粒子：沿角度均匀分布，半径随时间收紧（旋转给出“涡流”感）
        const int ParticleCount = 16;
        float spin = Main.GlobalTimeWrappedHourly * 2.4f;
        for (int i = 0; i < ParticleCount; i++)
        {
            float baseAngle = MathHelper.TwoPi * i / ParticleCount;
            float wobble = 0.22f * MathF.Sin(spin * 1.7f + i * 2.1f);
            float radius = MathHelper.Lerp(132f, 10f, eased) * (0.78f + 0.22f * MathF.Sin(i * 1.9f + spin));
            Vector2 p = center + (baseAngle + wobble + spin * 0.35f).ToRotationVector2() * radius;

            float size = MathHelper.Lerp(5f, 9f, progress);
            Color color = Color.Lerp(new Color(170, 90, 255), new Color(255, 190, 255), eased);
            spriteBatch.Draw(bloom, p, null, color * (0.35f + 0.55f * progress), 0f,
                bloomOrigin, size * 2f / bloom.Width, SpriteEffects.None, 0f);
        }

        // 2) 核心蓄能球：越接近发射越小越亮（被压进眼里）
        float coreScale = MathHelper.Lerp(74f, 30f, eased) * 2f / bloom.Width;
        spriteBatch.Draw(bloom, center, null, new Color(150, 60, 235) * (0.30f + 0.45f * eased), 0f,
            bloomOrigin, coreScale, SpriteEffects.None, 0f);
        spriteBatch.Draw(bloom, center, null, new Color(255, 220, 255) * (0.20f + 0.75f * eased), 0f,
            bloomOrigin, coreScale * 0.42f, SpriteEffects.None, 0f);

        // 3) 收缩环：给“快好了”的读数
        float ringRadius = MathHelper.Lerp(96f, 14f, eased);
        const int RingSteps = 26;
        for (int i = 0; i < RingSteps; i++)
        {
            Vector2 p = center + (MathHelper.TwoPi * i / RingSteps + spin * 0.6f)
                .ToRotationVector2() * ringRadius;
            spriteBatch.Draw(bloom, p, null, new Color(255, 170, 255) * (0.10f + 0.45f * progress), 0f,
                bloomOrigin, 0.05f, SpriteEffects.None, 0f);
        }

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);

        return false;
    }
}
