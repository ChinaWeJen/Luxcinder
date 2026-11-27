using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

/// <summary>2-3 曼陀罗：引导弹，命中「花」后让花发射 5 发弧形弹幕。</summary>
public sealed class MandalaSeed : ModProjectile
{
    public override string Texture => "Luxcinder/Assets/Textures/Particles/Particle_ShinyOrb";

    /// <summary>追踪速度（px/t）。原来 ~3.2 太慢，场地大时 280t 的攻击窗口内根本飞不到花。</summary>
    private const float HomingSpeed = 10f;

    /// <summary>转向柔度：越大越快贴住花的方向。</summary>
    private const float Steering = 0.12f;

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

        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;

        Lighting.AddLight(Projectile.Center, 0.35f, 0.06f, 0.45f);
        if (Main.rand.NextBool(3))
        {
            Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.PurpleTorch,
                -Projectile.velocity * 0.2f + Main.rand.NextVector2Circular(0.5f, 0.5f), 120, default, 1.0f);
            dust.noGravity = true;
        }
    }

    private void Burst(NPC flower)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Player target = Main.player[Player.FindClosest(flower.Center, 1, 1)];
        float aim = target is { active: true }
            ? (target.Center - flower.Center).SafeNormalize(Vector2.UnitX).ToRotation()
            : 0f;

        int damage = NPCUtils.DifficultyValue(30, 45, 60);
        for (int i = -2; i <= 2; i++)
        {
            float angle = aim + MathHelper.ToRadians(12f * i);
            var arc = Projectile.NewProjectileDirect(
                Projectile.GetSource_FromAI(),
                flower.Center,
                angle.ToRotationVector2() * 5f,   // 初速很慢，后面由 MandalaArc 逐帧加速到上限
                ModContent.ProjectileType<MandalaArc>(),
                damage,
                0f);
            arc.ai[0] = i;
            arc.netUpdate = true;
        }
    }
}
