using Luxcinder.Content.Effects;
using Luxcinder.Content.Projectiles.Bosses.GolemScorpionProjectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    // 机制：暴走连跳。
    public partial class GolemScorpion : ModNPC
    {
        private void StartRageTripleHop(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            _rageHopRemaining = GetRageHopCountForCurrentLife();
            _rageHopLastTargetX = float.NaN;

            StartRageHop(target);
        }

        private void StartRageHop(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (_rageHopRemaining <= 0)
                _rageHopRemaining = GetRageHopCountForCurrentLife();

            if (!TryPickRageHopTarget(target, out float landingX, out float landingTopY))
            {
                // 选点失败就别硬跳：回到后撤，避免 AI 卡死
                AttackCooldown = 30;
                ComboCounter = 0;
                CurrentState = AIState.Retreating;
                StateTimer = 0f;
                NPC.netUpdate = true;
                return;
            }

            _rageHopTargetCenterX = landingX;
            _rageHopTargetCenterY = landingTopY + NPC.height * 0.5f;
            _rageHopLandingTopY = landingTopY;
            _rageHopLastTargetX = landingX;

            float speedMul = GetSpeedMultiplier();
            float dx = _rageHopTargetCenterX - NPC.Center.X;
            float distanceFactor = MathHelper.Clamp(System.MathF.Abs(dx) / 560f, 0f, 1f);
            int direction = dx >= 0f ? 1 : -1;
            float launchX = MathHelper.Clamp(dx / 34f, -RageHopMaxHorizSpeed, RageHopMaxHorizSpeed);
            if (System.MathF.Abs(launchX) < 4.8f)
                launchX = direction * 4.8f;

            _rageHopFlightTotalTicks = RageHopMaxFlightTicks + 100;
            _rageHopStartVelX = launchX * speedMul;
            _rageHopStartVelY = -MathHelper.Lerp(RageHopMinUpSpeed, RageHopMaxUpSpeed, distanceFactor) * speedMul;

            CurrentState = AIState.RageHopWindup;
            StateTimer = 0f;
            NPC.velocity *= 0.35f;
            NPC.netUpdate = true;
        }

        private bool TryPickRageHopTarget(Player target, out float landingX, out float landingTopY)
        {
            landingX = 0f;
            landingTopY = 0f;

            if (target == null || !target.active)
                return false;

            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(3f, 8f);
            float baseY = target.Bottom.Y;
            float preciseChance = GetDualPeakPreciseChance();
            float errMul = JumpAndSkillErrorMul;
            float forgivingMinOffsetTiles = DualPeakForgivingMinOffsetTiles * errMul;

            float maxDelta = RageHopTargetOffsetMaxTiles * 16f;
            float avoidSame = RageHopAvoidSameTargetXTiles * 16f;

            for (int attempt = 0; attempt < 30; attempt++)
            {
                bool precise = Main.rand.NextFloat() < preciseChance;
                float radius = (precise ? DualPeakPreciseRadiusTiles : DualPeakForgivingRadiusTiles) * errMul;
                float offTiles = Main.rand.NextFloat(-radius, radius);
                if (!precise)
                {
                    if (System.Math.Abs(offTiles) < forgivingMinOffsetTiles)
                    {
                        float sign = offTiles == 0f ? (Main.rand.NextBool() ? 1f : -1f) : System.MathF.Sign(offTiles);
                        offTiles = sign * forgivingMinOffsetTiles;
                    }
                }
                else if (Main.rand.NextBool(6))
                {
                    offTiles += Main.rand.NextFloat(-0.60f, 0.60f) * errMul;
                }

                float x = predictedX + offTiles * 16f;
                x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);

                if (Main.rand.NextFloat() < JumpOvershootChance)
                {
                    float side = NPC.Center.X < target.Center.X ? 1f : -1f;
                    float overshootPx = Main.rand.NextFloat(JumpOvershootMinTiles, JumpOvershootMaxTiles) * 16f;
                    x = target.Center.X + side * overshootPx + Main.rand.NextFloat(-0.75f, 0.75f) * 16f * errMul;
                    x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);
                }

                if (!precise)
                {
                    float minOffsetPx = forgivingMinOffsetTiles * 16f;
                    float dxFromPlayer = x - target.Center.X;
                    if (System.Math.Abs(dxFromPlayer) < minOffsetPx)
                    {
                        x = target.Center.X + (dxFromPlayer >= 0f ? minOffsetPx : -minOffsetPx);
                        x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);
                    }
                }

                if (!float.IsNaN(_rageHopLastTargetX) && System.Math.Abs(x - _rageHopLastTargetX) < avoidSame)
                    x = _rageHopLastTargetX + (x >= _rageHopLastTargetX ? avoidSame : -avoidSame);

                if (!TryFindSurfaceTopY(x, baseY, out float sx, out _, out float safeTopY))
                    continue;

                landingX = sx;
                landingTopY = safeTopY;
                return true;
            }

            return false;
        }

        private void AI_RageHopWindup(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            int windupTicks = _rageHopRemaining < GetRageHopCountForCurrentLife()
                ? RageHopChainWindupTicks
                : RageHopInitialWindupTicks;
            float windupProgress = MathHelper.Clamp(StateTimer / windupTicks, 0f, 1f);

            NPC.noTileCollide = false;
            NPC.rotation = MathHelper.Lerp(NPC.rotation, -0.10f * NPC.spriteDirection * windupProgress, 0.16f);
            NPC.velocity.X *= MathHelper.Lerp(0.88f, 0.72f, windupProgress);
            NPC.velocity.Y *= 0.75f;

            if (StateTimer == 1f && Main.netMode != NetmodeID.Server)
            {
                Vector2 p = NPC.Bottom;
                SpawnDigDustAt(p, strength01: 0.55f);
                ScreenShakeSystem.ShakeAt(p, strength: 0.85f, radius: 650f);
                SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.32f, Pitch = -0.25f }, p);
            }

            if (Main.netMode != NetmodeID.Server && StateTimer > 1f && ((int)StateTimer % 5) == 0)
                SpawnDigDustAt(NPC.Bottom, strength01: MathHelper.Lerp(0.22f, 0.55f, windupProgress));

            if (StateTimer < windupTicks)
                return;

            CurrentState = AIState.RageHop;
            StateTimer = 0f;

            NPC.noTileCollide = true;
            BeginJumpMotion(
                new Vector2(_rageHopTargetCenterX, _rageHopTargetCenterY),
                _rageHopLandingTopY,
                new Vector2(_rageHopStartVelX, _rageHopStartVelY));
            NPC.netUpdate = true;
        }

        private void AI_RageHop(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            float speedMul = GetSpeedMultiplier();
            int dir = GetJumpMotionFacingDirection();
            NPC.direction = dir;
            NPC.spriteDirection = dir;
            float targetRotation = GetJumpMotionRotation(0.28f, 0.32f, 1.10f);
            NPC.rotation = MathHelper.Lerp(NPC.rotation, targetRotation, 0.18f);

            int total = System.Math.Max(1, _rageHopFlightTotalTicks);
            JumpMotionResult motionResult = UpdateJumpMotion(
                RageHopGravity,
                RageHopMaxFallSpeed,
                RageHopDiveSpeed,
                RageHopDiveAcceleration,
                speedMul,
                groundMargin: 84f,
                minimumAscentTicks: 10,
                timeoutTicks: total);

            if (motionResult == JumpMotionResult.InFlight)
                return;

            if (motionResult == JumpMotionResult.TimedOut)
            {
                _rageHopRemaining = 0;
                AbortJumpMotion();
                return;
            }

            NPC.noTileCollide = false;
            NPC.rotation = 0f;
            NPC.velocity = new Vector2(NPC.velocity.X * 0.35f, 0f);

            Vector2 impact = NPC.Bottom;
            if (Main.netMode != NetmodeID.Server)
            {
                SpawnDigDustAt(impact, strength01: 1.0f);
                ScreenShakeSystem.ShakeAt(impact, strength: 1.8f, radius: 900f);
                SoundEngine.PlaySound(SoundID.Item70 with { Volume = 0.46f, Pitch = -0.14f }, impact);
            }

            // 落地弹幕：3~5 个“高但不远”的抛物线碎石
            if (Main.netMode != NetmodeID.MultiplayerClient)
                SpawnRageHopLandingDebris(impact);

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                _rageHopRemaining = System.Math.Max(0, _rageHopRemaining - 1);
                if (_rageHopRemaining > 0)
                {
                    StartRageHop(target);
                    return;
                }
            }

            // ≤10%：五连跳结束后进入短歇息，然后接重击（循环）
            if (Main.netMode != NetmodeID.MultiplayerClient && IsFrenzy10Active())
            {
                AttackCooldown = 0;
                ComboCounter = 0;
                CurrentState = AIState.FrenzyRest;
                StateTimer = 0f;
                _frenzyRestTotalTicks = Main.rand.Next(60, 180 + 1);
                NPC.velocity *= 0.25f;
                NPC.netUpdate = true;
                return;
            }

            AttackCooldown = ChargeCooldownTicks;
            ComboCounter = 0;
            CurrentState = AIState.Retreating;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }

        private void SpawnRageHopLandingDebris(Vector2 impactPos)
        {
            int count = Main.rand.Next(3, 6);
            int damage = System.Math.Max(1, (int)System.MathF.Round(NPC.defDamage * RageHopLandingDebrisDamageFactor * StoneDebrisDamageMul));
            float kb = 1.2f;

            int p1 = ModContent.ProjectileType<StoneDebisBarrage1>();
            int p2 = ModContent.ProjectileType<StoneDebisBarrage2>();
            int p3 = ModContent.ProjectileType<StoneDebisBarrage3>();

            for (int i = 0; i < count; i++)
            {
                int type = Main.rand.Next(3) switch
                {
                    0 => p1,
                    1 => p2,
                    _ => p3
                };

                Vector2 pos = impactPos + new Vector2(Main.rand.NextFloat(-8f, 8f), Main.rand.NextFloat(-10f, -2f));
                Vector2 vel = new Vector2(Main.rand.NextFloat(-1.8f, 1.8f), Main.rand.NextFloat(-16.5f, -11.0f));
                Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, type, damage, kb, Main.myPlayer, 0.95f);
            }

            NPC.netUpdate = true;
        }

    }
}
