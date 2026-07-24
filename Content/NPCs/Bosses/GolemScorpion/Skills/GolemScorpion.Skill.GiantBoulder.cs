using Luxcinder.Content.Projectiles.Bosses.GolemScorpionProjectiles;
using Luxcinder.Content.Effects;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion;

public partial class GolemScorpion : ModNPC
{
    internal const int GiantBoulderImpactStateValue = (int)AIState.GiantBoulderImpact;

    private void StartGiantBoulderImpact(Player target)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || target == null || !target.active || target.dead)
            return;

        CurrentState = AIState.GiantBoulderImpact;
        StateTimer = 0f;
        _giantBoulderCooldown = Main.rand.Next(GiantBoulderCooldownMinTicks, GiantBoulderCooldownMaxTicks + 1);
        _giantBoulderSpawnAttempts = 1;
        _giantBoulderLaunched = false;
        AttackCooldown = 0f;
        ComboCounter = 0;
        NPC.velocity *= 0.20f;
        NPC.damage = 0;

        int damage = System.Math.Max(1, (int)System.MathF.Round(NPC.defDamage * GiantBoulderDamageFactor * StoneDebrisDamageMul));
        TrySpawnGiantBoulder(damage);

        NPC.netUpdate = true;
    }

    private void AI_GiantBoulderImpact(Player target)
    {
        EnsureNormalCombatPhysics();
        StateTimer++;
        NPC.damage = 0;
        NPC.velocity *= 0.82f;
        NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.16f);

        if (target == null || !target.active || target.dead)
        {
            CurrentState = AIState.Retreating;
            StateTimer = 0f;
            NPC.netUpdate = true;
            return;
        }

        int faceDirection = target.Center.X >= NPC.Center.X ? 1 : -1;
        NPC.direction = faceDirection;
        NPC.spriteDirection = faceDirection;

        if (StateTimer == 1f && Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.52f, Pitch = -0.42f }, NPC.Top);
            ScreenShakeSystem.ShakeAt(NPC.Center, strength: 1.25f, radius: 720f);
        }

        Projectile boulder = FindGiantBoulder();
        if (!_giantBoulderLaunched && boulder == null && StateTimer < GiantBoulderLaunchTick && Main.netMode != NetmodeID.MultiplayerClient)
        {
            // 投射物可能因弹幕上限或外部清理而丢失；只做有限重试，不能重置技能计时。
            if (_giantBoulderSpawnAttempts < GiantBoulderMaxSpawnAttempts &&
                StateTimer >= GiantBoulderRetryIntervalTicks * _giantBoulderSpawnAttempts)
            {
                _giantBoulderSpawnAttempts++;
                TrySpawnGiantBoulder(System.Math.Max(1, (int)System.MathF.Round(NPC.defDamage * GiantBoulderDamageFactor * StoneDebrisDamageMul)));
            }
        }

        if (StateTimer == GiantBoulderLaunchTick && Main.netMode != NetmodeID.MultiplayerClient && boulder != null)
        {
            Vector2 aim = target.Center + target.velocity * GiantBoulderTargetLeadTicks;
            Vector2 direction = (aim - boulder.Center).SafeNormalize(new Vector2(faceDirection, 0f));
            boulder.ai[1] = GiantBoulderImpact.LaunchedPhase;
            boulder.velocity = direction * GiantBoulderLaunchSpeed * GetSpeedMultiplier();
            boulder.tileCollide = true;
            boulder.netUpdate = true;
            _giantBoulderLaunched = true;
            NPC.netUpdate = true;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient && !_giantBoulderLaunched && StateTimer >= GiantBoulderLaunchTick && boulder == null)
        {
            // 没有可发射的核心就安全收招，避免 Boss 永久停在聚石状态。
            CurrentState = AIState.Retreating;
            StateTimer = 0f;
            AttackCooldown = Main.rand.Next(AttackRecoveryMinTicks, AttackRecoveryMaxTicks + 1);
            NPC.netUpdate = true;
            return;
        }

        if (Main.netMode != NetmodeID.Server && StateTimer % 4f == 0f)
        {
            Vector2 p = NPC.Top + Main.rand.NextVector2Circular(24f, 14f);
            Dust dust = Dust.NewDustPerfect(
                p,
                Main.rand.NextBool(4) ? DustID.Smoke : DustID.Stone,
                new Vector2(Main.rand.NextFloat(-1.4f, 1.4f), Main.rand.NextFloat(-3.0f, -0.6f)),
                165,
                default,
                Main.rand.NextFloat(1.0f, 1.45f));
            dust.noGravity = true;
        }

        if (StateTimer < GiantBoulderRecoveryTick)
            return;

        CurrentState = AIState.Retreating;
        StateTimer = 0f;
        AttackCooldown = Main.rand.Next(AttackRecoveryMinTicks, AttackRecoveryMaxTicks + 1);
        NPC.netUpdate = true;
    }

    private bool TrySpawnGiantBoulder(int damage)
    {
        int projectileIndex = Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            NPC.Center,
            Vector2.Zero,
            ModContent.ProjectileType<GiantBoulderImpact>(),
            damage,
            5f,
            Main.myPlayer,
            NPC.whoAmI + 1f,
            GiantBoulderImpact.GatheringPhase);

        bool spawned = projectileIndex >= 0 && projectileIndex < Main.maxProjectiles && Main.projectile[projectileIndex].active;
        if (spawned)
            NPC.netUpdate = true;
        return spawned;
    }

    private Projectile FindGiantBoulder()
    {
        int type = ModContent.ProjectileType<GiantBoulderImpact>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile projectile = Main.projectile[i];
            if (!projectile.active || projectile.type != type)
                continue;

            if ((int)projectile.ai[0] == NPC.whoAmI + 1)
                return projectile;
        }

        return null;
    }
}
