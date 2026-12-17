using Luxcinder.Content.Effects;
using Luxcinder.Content.NPCs.Bosses.GolemScorpion;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.GolemScorpionProjectiles;

public sealed class GiantBoulderImpact : ModProjectile
{
    public const float GatheringPhase = 0f;
    public const float LaunchedPhase = 1f;

    private const int GatherDurationTicks = 72;
    private const int GatherShardCount = 16;
    private const float CollisionRadius = 58f;
    // 巨石命中后的二次伤害仍低于本体，避免一次预警清晰的攻击造成多段满额伤害。
    private const float ExplosionDamageFactor = 0.68f;
    private const float ShardDamageFactor = 0.30f;

    public override string Texture
        => "Luxcinder/Content/Projectiles/Bosses/GolemScorpionProjectiles/StoneDebisBarrage3";

    private int OwnerNpcIndex => (int)Projectile.ai[0] - 1;
    private bool IsLaunched => Projectile.ai[1] >= LaunchedPhase;

    public override void SetDefaults()
    {
        Projectile.width = (int)(CollisionRadius * 2f);
        Projectile.height = (int)(CollisionRadius * 2f);
        Projectile.aiStyle = -1;
        Projectile.friendly = false;
        Projectile.hostile = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 360;
    }

    public override bool ShouldUpdatePosition() => IsLaunched;

    public override bool? CanDamage() => IsLaunched ? null : false;

    public override void AI()
    {
        if (!IsLaunched)
        {
            if (!TryGetControllingBoss(out NPC boss) ||
                (int)boss.ai[0] != GolemScorpion.GiantBoulderImpactStateValue)
            {
                Projectile.Kill();
                return;
            }

            Projectile.Center = boss.Top + new Vector2(0f, -82f);
            Projectile.velocity = Vector2.Zero;
            Projectile.tileCollide = false;
            Projectile.rotation += 0.025f;
            Projectile.localAI[0]++;

            float gatherProgress = GetGatherProgress();
            Lighting.AddLight(Projectile.Center, new Vector3(0.32f, 0.26f, 0.18f) * gatherProgress);

            if (Main.netMode != NetmodeID.Server && Main.rand.NextFloat() < 0.55f)
            {
                float radius = MathHelper.Lerp(116f, 28f, gatherProgress);
                Vector2 direction = Main.rand.NextVector2Unit();
                Vector2 position = Projectile.Center + direction * radius;
                Dust dust = Dust.NewDustPerfect(
                    position,
                    Main.rand.NextBool(4) ? DustID.Smoke : DustID.Stone,
                    -direction * Main.rand.NextFloat(1.4f, 3.2f),
                    170,
                    default,
                    Main.rand.NextFloat(1.0f, 1.5f));
                dust.noGravity = true;
            }

            return;
        }

        Projectile.tileCollide = true;
        Projectile.rotation += Projectile.velocity.X * 0.012f;
        Lighting.AddLight(Projectile.Center, new Vector3(0.34f, 0.28f, 0.20f));

        if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(2))
        {
            Vector2 trailVelocity = -Projectile.velocity * Main.rand.NextFloat(0.08f, 0.18f);
            Dust dust = Dust.NewDustDirect(
                Projectile.position,
                Projectile.width,
                Projectile.height,
                Main.rand.NextBool(5) ? DustID.Smoke : DustID.Stone,
                trailVelocity.X,
                trailVelocity.Y,
                170,
                default,
                Main.rand.NextFloat(1.2f, 1.8f));
            dust.noGravity = true;
        }
    }

    public override bool? Colliding(Rectangle projectileHitbox, Rectangle targetHitbox)
    {
        Vector2 closest = new(
            MathHelper.Clamp(Projectile.Center.X, targetHitbox.Left, targetHitbox.Right),
            MathHelper.Clamp(Projectile.Center.Y, targetHitbox.Top, targetHitbox.Bottom));
        return Vector2.DistanceSquared(Projectile.Center, closest) <= CollisionRadius * CollisionRadius;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.Kill();
        return false;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        if (Projectile.active)
            Projectile.Kill();
    }

    public override void OnKill(int timeLeft)
    {
        if (!IsLaunched)
            return;

        SpawnExplosionVisuals();

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int explosionDamage = System.Math.Max(1, (int)System.MathF.Round(Projectile.damage * ExplosionDamageFactor));
        Projectile.NewProjectile(
            Projectile.GetSource_Death(),
            Projectile.Center,
            Vector2.Zero,
            ModContent.ProjectileType<GiantBoulderExplosion>(),
            explosionDamage,
            4f,
            Main.myPlayer);

        int[] shardTypes =
        {
            ModContent.ProjectileType<StoneDebisBarrage1>(),
            ModContent.ProjectileType<StoneDebisBarrage2>(),
            ModContent.ProjectileType<StoneDebisBarrage3>()
        };

        int shardDamage = System.Math.Max(1, (int)System.MathF.Round(Projectile.damage * ShardDamageFactor));
        for (int i = 0; i < 12; i++)
        {
            float angle = MathHelper.TwoPi * i / 12f + Main.rand.NextFloat(-0.10f, 0.10f);
            Vector2 velocity = angle.ToRotationVector2() * Main.rand.NextFloat(5.5f, 9.0f);
            Projectile.NewProjectile(
                Projectile.GetSource_Death(),
                Projectile.Center,
                velocity,
                shardTypes[Main.rand.Next(shardTypes.Length)],
                shardDamage,
                2f,
                Main.myPlayer,
                0.62f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Vector2 origin = texture.Size() * 0.5f;
        Vector2 drawCenter = Projectile.Center - Main.screenPosition;

        if (!IsLaunched)
        {
            float progress = GetGatherProgress();
            float eased = progress * progress * (3f - 2f * progress);
            float orbitRadius = MathHelper.Lerp(120f, 24f, eased);
            float orbitScale = MathHelper.Lerp(0.60f, 1.05f, eased);

            for (int i = 0; i < GatherShardCount; i++)
            {
                float angle = MathHelper.TwoPi * i / GatherShardCount + Projectile.localAI[0] * (0.032f + i % 3 * 0.004f);
                Vector2 offset = angle.ToRotationVector2() * orbitRadius * MathHelper.Lerp(0.74f, 1f, (i % 4) / 3f);
                Color shardColor = Color.Lerp(lightColor, Color.White, 0.18f) * MathHelper.Lerp(0.45f, 1f, progress);
                Main.EntitySpriteDraw(texture, drawCenter + offset, null, shardColor, -angle, origin, orbitScale, SpriteEffects.None, 0);
            }

            float coreScale = MathHelper.Lerp(0.35f, 3.45f, eased);
            Main.EntitySpriteDraw(texture, drawCenter, null, lightColor, Projectile.rotation, origin, coreScale, SpriteEffects.None, 0);
            return false;
        }

        for (int i = 0; i < 3; i++)
        {
            float scale = 3.2f - i * 0.52f;
            float rotation = Projectile.rotation + i * 1.83f;
            Color color = Color.Lerp(lightColor, Color.White, 0.10f * i);
            Main.EntitySpriteDraw(texture, drawCenter, null, color, rotation, origin, scale, SpriteEffects.None, 0);
        }

        return false;
    }

    private float GetGatherProgress()
        => MathHelper.Clamp(Projectile.localAI[0] / GatherDurationTicks, 0f, 1f);

    private bool TryGetControllingBoss(out NPC boss)
    {
        int index = OwnerNpcIndex;
        if (index >= 0 && index < Main.maxNPCs)
        {
            boss = Main.npc[index];
            return boss.active && boss.type == ModContent.NPCType<GolemScorpion>();
        }

        boss = null!;
        return false;
    }

    private void SpawnExplosionVisuals()
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.70f, Pitch = -0.35f }, Projectile.Center);
        ScreenShakeSystem.ShakeAt(Projectile.Center, strength: 5.5f, radius: 1200f);

        for (int i = 0; i < 72; i++)
        {
            Vector2 velocity = Main.rand.NextVector2Unit() * Main.rand.NextFloat(3.2f, 11f);
            Dust dust = Dust.NewDustPerfect(
                Projectile.Center + Main.rand.NextVector2Circular(24f, 24f),
                i % 5 == 0 ? DustID.Smoke : DustID.Stone,
                velocity,
                150,
                default,
                Main.rand.NextFloat(1.2f, 2.1f));
            dust.noGravity = true;
        }
    }
}

public sealed class GiantBoulderExplosion : ModProjectile
{
    public override string Texture => "Terraria/Images/Projectile_0";

    public override void SetDefaults()
    {
        Projectile.width = 220;
        Projectile.height = 220;
        Projectile.aiStyle = -1;
        Projectile.friendly = false;
        Projectile.hostile = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 2;
        Projectile.alpha = 255;
    }

    public override bool? Colliding(Rectangle projectileHitbox, Rectangle targetHitbox)
    {
        const float radius = 110f;
        Vector2 closest = new(
            MathHelper.Clamp(Projectile.Center.X, targetHitbox.Left, targetHitbox.Right),
            MathHelper.Clamp(Projectile.Center.Y, targetHitbox.Top, targetHitbox.Bottom));
        return Vector2.DistanceSquared(Projectile.Center, closest) <= radius * radius;
    }
}
