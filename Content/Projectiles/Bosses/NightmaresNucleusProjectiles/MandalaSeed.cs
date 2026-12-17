using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

/// <summary>2-3 曼陀罗：引导弹，命中「花」后让花发射 9 发弧形弹幕。</summary>
public sealed class MandalaSeed : ModProjectile
{
    /// <summary>
    /// 复用噩梦吐息的贴图（88×24，纵向 5 帧）：引导弹就是往回飞的一小截吐息。
    /// 原 <c>Particle_ShinyOrb</c> 只是通用占位光球，不是本攻击的美术。
    /// </summary>
    public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmaresBreath";

    private const int SpriteFrameCount = 5;
    private const int SpriteFrameTicks = 8;
    private const float SpriteScale = 0.9f;

    /// <summary>追踪速度（px/t）。原来 ~3.2 太慢，场地大时 280t 的攻击窗口内根本飞不到花。</summary>
    private const float HomingSpeed = 10f;

    /// <summary>转向柔度：越大越快贴住花的方向。</summary>
    private const float Steering = 0.12f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 10;
        ProjectileID.Sets.TrailingMode[Type] = 2;
        Main.projFrames[Type] = SpriteFrameCount;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 600;
        Projectile.aiStyle = -1;
    }

    public override void AI()
    {
        int flowerId = (int)Projectile.ai[0];
        if (flowerId < 0 || flowerId >= Main.maxNPCs)
        {
            Projectile.Kill();
            return;
        }

        NPC flower = Main.npc[flowerId];
        if (!flower.active)
        {
            Projectile.Kill();
            return;
        }

        Vector2 toFlower = flower.Center - Projectile.Center;
        if (toFlower.Length() < 26f)
        {
            Burst(flower);
            Projectile.Kill();
            return;
        }

        Vector2 desired = toFlower.SafeNormalize(Vector2.UnitX) * HomingSpeed;
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, Steering);

        // 兜底：转向被挤慢时直接补到巡航速度，保证能在攻击窗口内到达
        float speed = Projectile.velocity.Length();
        if (speed < HomingSpeed * 0.75f)
            Projectile.velocity = Projectile.velocity.SafeNormalize(desired) * HomingSpeed;

        // 贴图是横向长条（朝 +X），原点在中心：直接对齐飞行方向，不要再加 90°。
        Projectile.rotation = Projectile.velocity.ToRotation();
        AnimateSprite();

        float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f + Projectile.whoAmI);
        Lighting.AddLight(Projectile.Center, 0.55f * pulse, 0.10f * pulse, 0.75f * pulse);
        if (Main.rand.NextBool(2))
        {
            Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.PurpleTorch,
                -Projectile.velocity * 0.2f + Main.rand.NextVector2Circular(0.6f, 0.6f), 120, default, 1.15f);
            dust.noGravity = true;
        }
    }

    /// <summary>2 阶段引导弹要一眼看见：拖尾 + 光核 + 到目标花的引导线/目标环。</summary>
    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
        Texture2D strip = ProceduralNoises.SoftStripPremultiplied;
        Texture2D core = TextureAssets.Projectile[Type].Value;
        if (bloom is not { IsDisposed: false }
            || strip is not { IsDisposed: false }
            || core is null)
            return true;

        Vector2 pos = Projectile.Center - Main.screenPosition;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 stripOrigin = new(0f, strip.Height * 0.5f);
        float time = Main.GlobalTimeWrappedHourly;
        float pulse = 0.82f + 0.18f * MathF.Sin(time * 9f + Projectile.whoAmI);

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        SpriteBatch spriteBatch = Main.spriteBatch;

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, view);

        // 1) 目标花：低频引导线 + 旋转目标环。
        int flowerId = (int)Projectile.ai[0];
        if (flowerId >= 0 && flowerId < Main.maxNPCs)
        {
            NPC flower = Main.npc[flowerId];
            if (flower.active)
            {
                Vector2 flowerPos = flower.Center - Main.screenPosition;
                Vector2 toFlower = flowerPos - pos;
                float distance = toFlower.Length();

                if (distance > 8f)
                {
                    float linePulse = 0.55f + 0.45f * MathF.Sin(time * 7f);
                    spriteBatch.Draw(strip, pos, null,
                        new Color(185, 95, 255) * (0.14f + 0.10f * linePulse),
                        toFlower.ToRotation(), stripOrigin,
                        new Vector2(distance / strip.Width, 5f / strip.Height),
                        SpriteEffects.None, 0f);

                    float dotT = (time * 1.3f) % 1f;
                    Vector2 dotPos = Vector2.Lerp(pos, flowerPos, dotT);
                    spriteBatch.Draw(bloom, dotPos, null,
                        new Color(255, 205, 255) * 0.55f,
                        0f, bloomOrigin, 15f * 2f / bloom.Width,
                        SpriteEffects.None, 0f);
                }

                const int RingSteps = 18;
                float ringRadius = 30f + 4f * MathF.Sin(time * 4.5f);
                for (int i = 0; i < RingSteps; i++)
                {
                    float angle = MathHelper.TwoPi * i / RingSteps + time * 0.9f;
                    Vector2 ringPos = flowerPos + angle.ToRotationVector2() * ringRadius;
                    spriteBatch.Draw(bloom, ringPos, null,
                        new Color(255, 170, 255) * (0.25f + 0.20f * pulse),
                        0f, bloomOrigin, 7f * 2f / bloom.Width,
                        SpriteEffects.None, 0f);
                }
            }
        }

        // 2) 拖尾：越旧越暗、越小。
        Vector2 halfSize = new(Projectile.width * 0.5f, Projectile.height * 0.5f);
        for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
        {
            Vector2 old = Projectile.oldPos[i];
            if (old == Vector2.Zero)
                continue;

            float t = 1f - i / (float)Projectile.oldPos.Length;
            float size = MathHelper.Lerp(8f, 24f, t) * 2f;
            spriteBatch.Draw(bloom, old + halfSize, null,
                new Color(120, 45, 225) * (0.05f + 0.22f * t),
                0f, bloomOrigin, size / bloom.Width,
                SpriteEffects.None, 0f);
        }

        // 3) 光核 + 外层辉光。
        spriteBatch.Draw(bloom, pos, null,
            new Color(135, 55, 245) * (0.38f * pulse),
            0f, bloomOrigin, 52f * 2f / bloom.Width,
            SpriteEffects.None, 0f);
        spriteBatch.Draw(bloom, pos, null,
            new Color(255, 215, 255) * (0.70f * pulse),
            0f, bloomOrigin, 22f * 2f / bloom.Width,
            SpriteEffects.None, 0f);
        // 4) 本体：吐息长条贴图（纵向 5 帧），按飞行方向旋转。
        int frameHeight = core.Height / SpriteFrameCount;
        if (frameHeight > 0 && core.Height % SpriteFrameCount == 0)
        {
            Rectangle frameRect = new(0, Projectile.frame * frameHeight, core.Width, frameHeight);
            Vector2 frameOrigin = new(core.Width * 0.5f, frameHeight * 0.5f);
            spriteBatch.Draw(core, pos, frameRect, Color.White * pulse,
                Projectile.rotation, frameOrigin,
                SpriteScale * pulse, SpriteEffects.None, 0f);
        }
        else
        {
            spriteBatch.Draw(core, pos, null, Color.White * pulse,
                Projectile.rotation, core.Size() * 0.5f,
                SpriteScale * pulse, SpriteEffects.None, 0f);
        }

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);

        return false;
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

    private const int ArcCount = 9;
    private const float ArcSpacingDegrees = 12f;

    private void Burst(NPC flower)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Player target = Main.player[Player.FindClosest(flower.Center, 1, 1)];
        float aim = target is { active: true }
            ? (target.Center - flower.Center).SafeNormalize(Vector2.UnitX).ToRotation()
            : 0f;

        int damage = NightmaresNucleus.ProjectileDamage;
        for (int i = 0; i < ArcCount; i++)
        {
            // 以瞄准方向为中心的对称扇：9 发 → 偏移 -4..+4
            float offset = i - (ArcCount - 1) * 0.5f;
            float angle = aim + MathHelper.ToRadians(ArcSpacingDegrees * offset);
            var arc = Projectile.NewProjectileDirect(
                Projectile.GetSource_FromAI(),
                flower.Center,
                angle.ToRotationVector2() * 5f,   // 初速很慢，后面由 MandalaArc 逐帧加速到上限
                ModContent.ProjectileType<MandalaArc>(),
                damage,
                0f);
            arc.ai[0] = offset;
            arc.netUpdate = true;
        }
    }
}

