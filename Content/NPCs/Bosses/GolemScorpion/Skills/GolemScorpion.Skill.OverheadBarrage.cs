using Luxcinder.Content.Effects;
using Luxcinder.Content.Projectiles.Bosses.GolemScorpionProjectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion;

public partial class GolemScorpion : ModNPC
{
    private bool IsOverheadBarrageState()
        => CurrentState == AIState.OverheadBarrageWindup ||
           CurrentState == AIState.OverheadBarrageFire ||
           CurrentState == AIState.OverheadBarrageRecover;

    private bool UpdateOverheadPressureAndTryStart(Player target)
    {
        if (IsOverheadBarrageState())
            return false;

        if (target == null || !target.active || target.dead ||
            CurrentState == AIState.Spawning ||
            CurrentState == AIState.Dying ||
            CurrentState == AIState.RageHeal)
        {
            _overheadPressureTicks = 0;
            return false;
        }

        float above = NPC.Center.Y - target.Center.Y;
        float horizontalDistance = System.MathF.Abs(target.Center.X - NPC.Center.X);
        bool occupyingOverhead =
            above >= OverheadPressureHeightPixels &&
            horizontalDistance <= OverheadPressureMaxHorizontalPixels;

        if (occupyingOverhead && _overheadBarrageCooldown <= 0)
        {
            _overheadPressureTicks = System.Math.Min(OverheadPressureTriggerTicks, _overheadPressureTicks + 1);
        }
        else
        {
            _overheadPressureTicks = System.Math.Max(0, _overheadPressureTicks - OverheadPressureDecayPerTick);
        }

        if (_overheadPressureTicks < OverheadPressureTriggerTicks || !CanStartOverheadBarrage())
            return false;

        StartOverheadBarrage(target);
        return true;
    }

    private bool CanStartOverheadBarrage()
    {
        float lifeRatio = GetLifeRatio();
        if ((!_rageHealUsed && lifeRatio <= RageHealTriggerLifeRatio) ||
            (!_rage10Triggered && !_postHealMode && lifeRatio <= RageHopFrenzyTriggerLifeRatio))
        {
            return false;
        }

        return CurrentState == AIState.Idle ||
               CurrentState == AIState.Retreating ||
               CurrentState == AIState.Charging ||
               CurrentState == AIState.ChargeWindup ||
               CurrentState == AIState.FrenzyRest;
    }

    private void StartOverheadBarrage(Player target)
    {
        _overheadPressureTicks = 0;
        _overheadBarrageShotIndex = 0;
        CurrentState = AIState.OverheadBarrageWindup;
        StateTimer = 0f;
        AttackCooldown = System.Math.Max(AttackCooldown, OverheadBarrageWindupTicks);
        ComboCounter = 0;
        NPC.velocity *= 0.25f;
        NPC.damage = 0;
        NPC.netUpdate = true;
    }

    private void AI_OverheadBarrageWindup(Player target)
    {
        EnsureNormalCombatPhysics();
        StateTimer++;
        NPC.damage = 0;
        NPC.velocity *= 0.88f;
        FaceOverheadTarget(target);

        float progress = MathHelper.Clamp(StateTimer / OverheadBarrageWindupTicks, 0f, 1f);
        NPC.rotation = MathHelper.Lerp(NPC.rotation, -0.12f * NPC.spriteDirection * progress, 0.14f);

        if (Main.netMode != NetmodeID.Server)
        {
            if (StateTimer == 1f)
            {
                SoundEngine.PlaySound(SoundID.Item15 with { Volume = 0.38f, Pitch = -0.28f }, NPC.Center);
                ScreenShakeSystem.ShakeAt(NPC.Center, strength: 0.7f, radius: 720f);
            }

            if (((int)StateTimer % 3) == 0)
            {
                Vector2 position = NPC.Center + Main.rand.NextVector2Circular(NPC.width * 0.48f, NPC.height * 0.38f);
                Vector2 velocity = (NPC.Center - position).SafeNormalize(Vector2.UnitY) * Main.rand.NextFloat(0.8f, 2.2f);
                Dust dust = Dust.NewDustPerfect(position, DustID.Stone, velocity, 150, default, Main.rand.NextFloat(1.0f, 1.35f));
                dust.noGravity = true;
            }
        }

        if (StateTimer < OverheadBarrageWindupTicks)
            return;

        CurrentState = AIState.OverheadBarrageFire;
        StateTimer = 0f;
        NPC.velocity *= 0.15f;
        NPC.netUpdate = true;
    }

    private void AI_OverheadBarrageFire(Player target)
    {
        EnsureNormalCombatPhysics();
        StateTimer++;
        NPC.damage = 0;
        NPC.velocity *= 0.92f;
        FaceOverheadTarget(target);
        NPC.rotation = MathHelper.Lerp(NPC.rotation, -0.08f * NPC.spriteDirection, 0.18f);

        bool fireTick = ((int)StateTimer - 1) % OverheadBarrageShotIntervalTicks == 0;
        if (fireTick && _overheadBarrageShotIndex < OverheadBarrageVolleyCount)
        {
            SpawnOverheadBarrageVolley(target);
            _overheadBarrageShotIndex++;
            NPC.netUpdate = true;
        }

        if (_overheadBarrageShotIndex < OverheadBarrageVolleyCount)
            return;

        CurrentState = AIState.OverheadBarrageRecover;
        StateTimer = 0f;
        NPC.velocity *= 0.35f;
        NPC.netUpdate = true;
    }

    private void AI_OverheadBarrageRecover(Player target)
    {
        EnsureNormalCombatPhysics();
        StateTimer++;
        NPC.damage = 0;
        NPC.velocity *= 0.90f;
        NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.16f);
        FaceOverheadTarget(target);

        if (StateTimer < OverheadBarrageRecoverTicks)
            return;

        _overheadBarrageCooldown = OverheadBarrageCooldownTicks;
        _overheadBarrageShotIndex = 0;
        AttackCooldown = System.Math.Max(AttackCooldown, 30f);
        CurrentState = AIState.Idle;
        StateTimer = 0f;
        NPC.netUpdate = true;
    }

    private void FaceOverheadTarget(Player target)
    {
        if (target == null || !target.active)
            return;

        int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
        NPC.direction = faceDir;
        NPC.spriteDirection = faceDir;
    }

    private void SpawnOverheadBarrageVolley(Player target)
    {
        Vector2 muzzle = NPC.Center + new Vector2(NPC.spriteDirection * NPC.width * 0.42f, -NPC.height * 0.24f);

        if (Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(SoundID.Item69 with { Volume = 0.24f, Pitch = Main.rand.NextFloat(-0.05f, 0.16f) }, muzzle);
            for (int i = 0; i < 4; i++)
            {
                Dust dust = Dust.NewDustPerfect(muzzle, DustID.Stone, Main.rand.NextVector2Circular(2.8f, 2.8f), 160, default, Main.rand.NextFloat(0.9f, 1.2f));
                dust.noGravity = true;
            }
        }

        if (Main.netMode == NetmodeID.MultiplayerClient || target == null || !target.active)
            return;

        Vector2 predictedTarget = target.Center + target.velocity * 10f;
        Vector2 baseDirection = (predictedTarget - muzzle).SafeNormalize(new Vector2(NPC.spriteDirection, -0.2f));
        int damage = System.Math.Max(1, (int)System.MathF.Round(NPC.defDamage * OverheadBarrageDamageFactor * StoneDebrisDamageMul));
        int p1 = ModContent.ProjectileType<StoneDebisBarrage1>();
        int p2 = ModContent.ProjectileType<StoneDebisBarrage2>();
        int p3 = ModContent.ProjectileType<StoneDebisBarrage3>();

        for (int i = 0; i < OverheadBarrageProjectilesPerVolley; i++)
        {
            float side = OverheadBarrageProjectilesPerVolley <= 1
                ? 0f
                : i / (float)(OverheadBarrageProjectilesPerVolley - 1) - 0.5f;
            float spread = side * OverheadBarrageSpreadRadians * 2f + Main.rand.NextFloat(-0.035f, 0.035f);
            Vector2 velocity = baseDirection.RotatedBy(spread) * OverheadBarrageProjectileSpeed * Main.rand.NextFloat(0.94f, 1.06f);
            int type = Main.rand.Next(3) switch
            {
                0 => p1,
                1 => p2,
                _ => p3,
            };
            Projectile.NewProjectile(NPC.GetSource_FromAI(), muzzle, velocity, type, damage, 1.0f, Main.myPlayer, OverheadBarrageGravityMultiplier);
        }
    }
}
