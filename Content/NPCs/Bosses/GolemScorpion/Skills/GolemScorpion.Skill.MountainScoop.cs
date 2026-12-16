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
    private int _mountainScoopVisualWaveIndex;

    private void StartMountainScoop(Player target)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient ||
            target == null || !target.active || target.dead ||
            _mountainScoopCooldown > 0)
        {
            return;
        }

        int awayDirection = NPC.Center.X >= target.Center.X ? 1 : -1;
        bool hasRetreatTarget = TryPickMountainScoopRetreatTarget(
            target,
            awayDirection,
            out float landingX,
            out float surfaceY,
            out float landingTopY);
        if (!hasRetreatTarget)
        {
            if (!TryFindSurfaceTopY(NPC.Center.X, NPC.Bottom.Y, out landingX, out surfaceY, out landingTopY))
            {
                _mountainScoopCooldown = MountainScoopTargetRetryCooldownTicks;
                NPC.netUpdate = true;
                return;
            }
        }

        _mountainScoopCooldown = Main.rand.Next(MountainScoopCooldownMinTicks, MountainScoopCooldownMaxTicks + 1);
        _mountainScoopDirection = target.Center.X >= NPC.Center.X ? 1 : -1;
        _mountainScoopWaveIndex = 0;
        _mountainScoopAnchorX = landingX;
        _mountainScoopSurfaceY = surfaceY;
        _mountainScoopTargetHeadX = target.Center.X;
        _mountainScoopTargetHeadY = target.Top.Y - MountainScoopTargetHeight;
        _mountainScoopVisualWaveIndex = 0;

        if (!hasRetreatTarget)
        {
            NPC.damage = 0;
            NPC.velocity *= 0.2f;
            TransitionTo(AIState.MountainScoopWindup);
            return;
        }

        float dx = landingX - NPC.Center.X;
        float launchX = MathHelper.Clamp(
            dx / MountainScoopRetreatHorizontalTimeDivisor,
            -MountainScoopRetreatMaxHorizontalSpeed,
            MountainScoopRetreatMaxHorizontalSpeed);
        if (System.MathF.Abs(launchX) < MountainScoopRetreatMinHorizontalSpeed)
            launchX = awayDirection * MountainScoopRetreatMinHorizontalSpeed;

        NPC.damage = 0;
        NPC.noTileCollide = true;
        BeginJumpMotion(
            new Vector2(landingX, landingTopY + NPC.height * 0.5f),
            landingTopY,
            new Vector2(launchX, -MountainScoopRetreatInitialUpSpeed));
        TransitionTo(AIState.MountainScoopRetreatJump);
    }

    private bool TryPickMountainScoopRetreatTarget(
        Player target,
        int awayDirection,
        out float landingX,
        out float surfaceY,
        out float landingTopY)
    {
        landingX = 0f;
        surfaceY = 0f;
        landingTopY = 0f;

        float distance = Main.rand.NextFloat(MountainScoopRetreatMinTiles, MountainScoopRetreatMaxTiles) * 16f;
        float preferredX = NPC.Center.X + awayDirection * distance;
        for (int attempt = 0; attempt < MountainScoopRetreatTargetAttempts; attempt++)
        {
            float searchX = preferredX + Main.rand.NextFloat(
                -MountainScoopRetreatTargetJitterTiles,
                MountainScoopRetreatTargetJitterTiles) * 16f;
            if (!TryFindSurfaceTopY(searchX, target.Bottom.Y, out float foundX, out float foundSurfaceY, out float foundLandingTopY))
                continue;

            float minimumRetreatDistance = MountainScoopRetreatMinTiles * 16f * MountainScoopRetreatMinDistanceRatio;
            if ((foundX - NPC.Center.X) * awayDirection < minimumRetreatDistance)
                continue;

            landingX = foundX;
            surfaceY = foundSurfaceY;
            landingTopY = foundLandingTopY;
            return true;
        }

        return false;
    }

    private void AI_MountainScoopRetreatJump(Player target)
    {
        EnsureNormalCombatPhysics();
        StateTimer++;
        NPC.damage = 0;
        NPC.noTileCollide = true;

        int facing = target != null && target.active && target.Center.X >= NPC.Center.X ? 1 : -1;
        NPC.direction = facing;
        NPC.spriteDirection = facing;
        NPC.rotation = MathHelper.Lerp(NPC.rotation, -0.16f * _mountainScoopDirection, 0.14f);

        JumpMotionResult result = UpdateJumpMotion(
            MountainScoopRetreatGravity,
            MountainScoopRetreatMaxFallSpeed,
            diveSpeed: MountainScoopRetreatDiveSpeed,
            diveAcceleration: MountainScoopRetreatDiveAcceleration,
            speedMultiplier: 1f,
            groundMargin: MountainScoopRetreatGroundMargin,
            minimumAscentTicks: MountainScoopRetreatMinimumAscentTicks,
            timeoutTicks: MountainScoopRetreatMaxFlightTicks);

        if (result == JumpMotionResult.InFlight)
            return;

        if (result == JumpMotionResult.TimedOut)
        {
            AbortJumpMotion();
            return;
        }

        NPC.noTileCollide = false;
        NPC.velocity = Vector2.Zero;
        NPC.rotation = 0f;
        if (TryFindSurfaceTopY(_mountainScoopAnchorX, NPC.Bottom.Y, out float surfaceX, out float surfaceY, out _))
        {
            _mountainScoopAnchorX = surfaceX;
            _mountainScoopSurfaceY = surfaceY;
        }

        if (Main.netMode != NetmodeID.Server)
        {
            SpawnDigDustAt(NPC.Bottom, 0.68f);
            SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.30f, Pitch = -0.28f }, NPC.Bottom);
        }

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        TransitionTo(AIState.MountainScoopWindup);
    }

    private void AI_MountainScoopWindup(Player target)
    {
        EnsureNormalCombatPhysics();
        StateTimer++;

        float progress = MathHelper.Clamp(StateTimer / MountainScoopWindupTicks, 0f, 1f);
        float eased = progress * progress * (3f - 2f * progress);
        Vector2 insertionCenter = new(_mountainScoopAnchorX, _mountainScoopSurfaceY - NPC.height * 0.5f + 20f);

        NPC.damage = 0;
        NPC.noTileCollide = true;
        NPC.Center = Vector2.Lerp(NPC.Center, insertionCenter, MathHelper.Lerp(0.08f, 0.22f, eased));
        NPC.velocity *= 0.65f;
        NPC.rotation = MathHelper.Lerp(NPC.rotation, MountainScoopTiltRadians * _mountainScoopDirection, 0.10f + eased * 0.10f);

        if (Main.netMode != NetmodeID.Server && ((int)StateTimer % 6) == 0)
            SpawnDigDustAt(NPC.Bottom + new Vector2(_mountainScoopDirection * 18f, -4f), MathHelper.Lerp(0.20f, 0.72f, eased));

        if (StateTimer < MountainScoopWindupTicks || Main.netMode == NetmodeID.MultiplayerClient)
            return;

        NPC.velocity = Vector2.Zero;
        TransitionTo(AIState.MountainScoopDig);
    }

    private void AI_MountainScoopDig(Player target)
    {
        EnsureNormalCombatPhysics();
        StateTimer++;

        NPC.damage = GetContactDamage(RecoveryContactDamageMul);
        NPC.noTileCollide = true;
        Vector2 holdCenter = new(_mountainScoopAnchorX, _mountainScoopSurfaceY - NPC.height * 0.5f + 20f);
        NPC.Center = Vector2.Lerp(NPC.Center, holdCenter, 0.24f);
        NPC.velocity *= 0.55f;
        NPC.rotation = MathHelper.Lerp(NPC.rotation, MountainScoopTiltRadians * _mountainScoopDirection, 0.25f);

        int expectedWaveCount = System.Math.Min(
            MountainScoopWaveCount,
            ((int)StateTimer + MountainScoopWaveIntervalTicks - 1) / MountainScoopWaveIntervalTicks);

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            while (_mountainScoopWaveIndex < expectedWaveCount)
            {
                SpawnMountainScoopWave(target, _mountainScoopWaveIndex);
                _mountainScoopWaveIndex++;
                NPC.Center -= new Vector2(_mountainScoopDirection * 7f, 2f);
                NPC.netUpdate = true;
            }
        }

        if (Main.netMode != NetmodeID.Server && _mountainScoopVisualWaveIndex < _mountainScoopWaveIndex)
        {
            while (_mountainScoopVisualWaveIndex < _mountainScoopWaveIndex)
            {
                PlayMountainScoopWaveEffects(_mountainScoopVisualWaveIndex);
                _mountainScoopVisualWaveIndex++;
            }
        }

        int totalDigTicks = MountainScoopWaveCount * MountainScoopWaveIntervalTicks;
        if (StateTimer < totalDigTicks || Main.netMode == NetmodeID.MultiplayerClient)
            return;

        NPC.velocity = new Vector2(-_mountainScoopDirection * 2.2f, -2.5f);
        TransitionTo(AIState.MountainScoopRecover);
    }

    private void AI_MountainScoopRecover(Player target)
    {
        EnsureNormalCombatPhysics();
        StateTimer++;

        float progress = MathHelper.Clamp(StateTimer / MountainScoopRecoverTicks, 0f, 1f);
        Vector2 recoveredCenter = new(_mountainScoopAnchorX, _mountainScoopSurfaceY - NPC.height * 0.5f - 8f);
        NPC.noTileCollide = progress < 0.72f;
        NPC.Center = Vector2.Lerp(NPC.Center, recoveredCenter, 0.10f);
        NPC.velocity *= 0.82f;
        NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.08f + progress * 0.16f);

        if (StateTimer < MountainScoopRecoverTicks || Main.netMode == NetmodeID.MultiplayerClient)
            return;

        NPC.noTileCollide = false;
        NPC.rotation = 0f;
        _mountainScoopVisualWaveIndex = 0;
        AttackCooldown = MountainScoopAttackRecoveryTicks;
        TransitionTo(AIState.Retreating);
    }

    private void SpawnMountainScoopWave(Player target, int waveIndex)
    {
        if (target != null && target.active && !target.dead)
        {
            _mountainScoopTargetHeadX = target.Center.X + target.velocity.X * 3f;
            _mountainScoopTargetHeadY = target.Top.Y - MountainScoopTargetHeight;
        }

        int[] projectileTypes =
        {
            ModContent.ProjectileType<StoneDebisBarrage1>(),
            ModContent.ProjectileType<StoneDebisBarrage2>(),
            ModContent.ProjectileType<StoneDebisBarrage3>(),
        };

        int count = Main.rand.Next(3, 6);
        int damage = GetStoneDebrisDamage(MountainScoopDamageFactor);
        float forward = 24f + waveIndex * 34f;

        for (int i = 0; i < count; i++)
        {
            Vector2 spawn = new(
                _mountainScoopAnchorX + _mountainScoopDirection * (forward + i * 7f),
                _mountainScoopSurfaceY - Main.rand.NextFloat(5f, 15f));
            Vector2 destination = new(
                _mountainScoopTargetHeadX + Main.rand.NextFloat(-55f, 55f),
                _mountainScoopTargetHeadY + Main.rand.NextFloat(-30f, 35f));
            Vector2 velocity = (destination - spawn).SafeNormalize(new Vector2(_mountainScoopDirection, -1f));
            velocity *= Main.rand.NextFloat(9.5f, 12.5f);
            velocity.Y -= Main.rand.NextFloat(0.5f, 2.0f);

            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                spawn,
                velocity,
                projectileTypes[Main.rand.Next(projectileTypes.Length)],
                damage,
                1.5f,
                Main.myPlayer,
                0.48f);
        }
    }

    private void PlayMountainScoopWaveEffects(int waveIndex)
    {
        Vector2 origin = new(
            _mountainScoopAnchorX + _mountainScoopDirection * (24f + waveIndex * 34f),
            _mountainScoopSurfaceY - 8f);
        SpawnDigDustAt(origin, 0.85f);
        ScreenShakeSystem.ShakeAt(origin, 1.1f + waveIndex * 0.12f, 850f);
        SoundEngine.PlaySound(SoundID.Dig with
        {
            Volume = 0.48f,
            Pitch = -0.25f + waveIndex * 0.08f,
        }, origin);
    }

}
