using Luxcinder.Content.Projectiles.Bosses.GolemScorpionProjectiles;
using Luxcinder.Content.Effects;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    // 技能：天降石碎（含大跳砸地）。
    public partial class GolemScorpion : ModNPC
    {
        private int RollSkyShatterCooldownTicks()
            => Main.rand.Next(SkyShatterCooldownMinTicks, SkyShatterCooldownMaxTicks + 1);

        private void StartSkyShatter(Player target)
        {
            CurrentState = AIState.SkyShatter;
            StateTimer = 0f;
            _skyShatterFired = false;

            if (Main.netMode != NetmodeID.MultiplayerClient)
                _skyShatterCooldown = RollSkyShatterCooldownTicks();

            NPC.velocity *= 0.35f;
            NPC.netUpdate = true;
        }

        private void AI_SkyShatter(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            if (StateTimer == 1f)
                _skyShatterFired = false;

            NPC.noTileCollide = false;
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.12f);
            NPC.velocity *= 0.94f;

            int globalFrame = SkyShatterFrameStart + (int)(StateTimer / SkyShatterAnimSpeed);
            if (!_skyShatterFired && globalFrame >= SkyShatterProjectileFireGlobalFrame)
            {
                _skyShatterFired = true;

                if (Main.netMode != NetmodeID.MultiplayerClient)
                    SpawnSkyShatterDebris();

                if (Main.netMode != NetmodeID.Server)
                {
                    SoundEngine.PlaySound(SoundID.Item69 with { Volume = 0.45f, Pitch = -0.25f }, NPC.Top);
                    for (int i = 0; i < 18; i++)
                    {
                        Vector2 p = NPC.Top + Main.rand.NextVector2Circular(20f, 12f);
                        Vector2 v = new Vector2(Main.rand.NextFloat(-2.6f, 2.6f), Main.rand.NextFloat(-5.0f, -1.2f));
                        int d = Dust.NewDust(p, 4, 4, DustID.Stone, v.X, v.Y, Alpha: 150, newColor: default, Scale: Main.rand.NextFloat(0.9f, 1.3f));
                        Main.dust[d].noGravity = true;
                    }
                }
            }

            int duration = SkyShatterFrameCount * SkyShatterAnimSpeed;
            if (StateTimer < duration)
                return;

            StartSkyShatterSlam(target);
        }

        private void SpawnSkyShatterDebris()
        {
            int count = Main.rand.Next(SkyShatterDebrisMinCount, SkyShatterDebrisMaxCount + 1);
            int damage = System.Math.Max(1, (int)System.MathF.Round(NPC.defDamage * SkyShatterDebrisDamageFactor * StoneDebrisDamageMul));
            float kb = 1.4f;

            int p1 = ModContent.ProjectileType<StoneDebisBarrage1>();
            int p2 = ModContent.ProjectileType<StoneDebisBarrage2>();
            int p3 = ModContent.ProjectileType<StoneDebisBarrage3>();

            Vector2 basePos = NPC.Top + new Vector2(0f, -8f);
            Player target = NPC.HasValidTarget ? Main.player[NPC.target] : null;
            bool hasTarget = target != null && target.active && !target.dead;
            float dirToPlayer = hasTarget ? (target.Center.X >= NPC.Center.X ? 1f : -1f) : 0f;

            // 需求回调：
            // - “玩家头顶直接降落”的那一批：掉落速度 -40%，数量 -40%，分散度 +30%
            int overheadCount = 0;
            if (hasTarget && count > 0)
            {
                overheadCount = (int)System.MathF.Round(count * 0.72f * 0.60f);
                overheadCount = System.Math.Clamp(overheadCount, 0, count);
                if (count >= 4)
                    overheadCount = System.Math.Max(1, overheadCount);
            }
            int otherCount = System.Math.Max(0, count - overheadCount);

            float overheadFallMul = SkyShatterDebrisFallSpeedMul * 0.60f;
            float overheadTightXTiles = 5.5f * 1.30f;
            float overheadLooseXTiles = 12.0f * 1.30f;

            for (int i = 0; i < overheadCount; i++)
            {
                int type = Main.rand.Next(3) switch
                {
                    0 => p1,
                    1 => p2,
                    _ => p3
                };

                // 需求：天降碎石更偏“从玩家头顶附近落下”，但其他地方也要来一点
                Vector2 pos;
                Vector2 vel;

                if (hasTarget)
                {
                    float baseX = target.Center.X + target.velocity.X * Main.rand.NextFloat(10f, 22f);

                    // 70% 的“头顶附近”更紧凑，30% 略微分散（仍在屏幕附近）
                    float offXTiles = Main.rand.NextFloat() < 0.70f
                        ? Main.rand.NextFloat(-overheadTightXTiles, overheadTightXTiles)
                        : Main.rand.NextFloat(-overheadLooseXTiles, overheadLooseXTiles);

                    float x = baseX + offXTiles * 16f;
                    x = MathHelper.Clamp(x, 16f, (Main.maxTilesX - 2) * 16f);

                    float y = target.Center.Y - Main.rand.NextFloat(520f, 980f);
                    y = MathHelper.Clamp(y, 16f, (Main.maxTilesY - 20) * 16f);

                    pos = new Vector2(x, y);

                    // 主要是下落，带一点横向漂移（看起来更像“落石雨”而不是抛射散弹）
                    vel = new Vector2(Main.rand.NextFloat(-0.75f, 0.75f), Main.rand.NextFloat(0.20f, 1.10f));
                }
                else
                {
                    pos = basePos;
                    vel = Vector2.Zero;
                }

                Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, type, damage, kb, Main.myPlayer, overheadFallMul);
            }

            for (int i = 0; i < otherCount; i++)
            {
                int type = Main.rand.Next(3) switch
                {
                    0 => p1,
                    1 => p2,
                    _ => p3
                };

                Vector2 pos = basePos + Main.rand.NextVector2Circular(14f, 10f);

                // 少量维持“从Boss头顶抛射”的味道，增加变化
                Vector2 vel = new Vector2(
                    Main.rand.NextFloat(-SkyShatterDebrisHorizSpeed, SkyShatterDebrisHorizSpeed),
                    -Main.rand.NextFloat(SkyShatterDebrisMinUpSpeed, SkyShatterDebrisMaxUpSpeed)
                );

                if (hasTarget)
                    vel.X += dirToPlayer * Main.rand.NextFloat(0.4f, 1.6f);

                Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, type, damage, kb, Main.myPlayer, SkyShatterDebrisFallSpeedMul);
            }

            NPC.netUpdate = true;
        }

        private void StartSkyShatterSlam(Player target)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                if (!TryPickSkyShatterSlamTarget(target, out float surfaceWorldX, out float surfaceTopY))
                {
                    CurrentState = AIState.Retreating;
                    StateTimer = 0f;
                    AttackCooldown = ChargeCooldownTicks;
                    NPC.netUpdate = true;
                    return;
                }

                _skySlamTargetSurfaceTopY = surfaceTopY;

                float speedMul = GetSpeedMultiplier();
                float g = SkyShatterSlamGravity * speedMul;

                Vector2 start = NPC.Center;
                Vector2 targetCenter = new Vector2(surfaceWorldX, surfaceTopY - NPC.height * 0.5f);
                float dx = targetCenter.X - start.X;
                float dy = targetCenter.Y - start.Y;
                float distX = System.MathF.Abs(dx);

                float maxVx = SkyShatterSlamMaxHorizSpeed * speedMul;
                int minTicksByHoriz = (int)System.MathF.Ceiling(distX / System.Math.Max(0.01f, maxVx));

                float desiredTicks = MathHelper.Lerp(SkyShatterSlamMinFlightTicks, SkyShatterSlamMaxFlightTicks, MathHelper.Clamp(distX / 960f, 0f, 1f));
                int totalTicks = (int)System.MathF.Round(MathHelper.Clamp(desiredTicks, SkyShatterSlamMinFlightTicks, SkyShatterSlamMaxFlightTicks));
                if (totalTicks < minTicksByHoriz)
                    totalTicks = minTicksByHoriz;
                totalTicks = System.Math.Clamp(totalTicks, SkyShatterSlamMinFlightTicks, SkyShatterSlamMaxFlightTicks);

                float vx = dx / System.Math.Max(1f, totalTicks);
                float vy = (dy - 0.5f * g * totalTicks * totalTicks) / System.Math.Max(1f, totalTicks);

                float minUp = -SkyShatterSlamMinUpSpeed * speedMul;
                float maxUp = -SkyShatterSlamMaxUpSpeed * speedMul;
                if (vy > minUp)
                    vy = minUp;
                vy = System.Math.Max(vy, maxUp);

                _skySlamFlightTotalTicks = totalTicks;
                _skySlamStartVelX = vx;
                _skySlamStartVelY = vy;
            }

            CurrentState = AIState.SkyShatterSlamWindup;
            StateTimer = 0f;
            NPC.velocity *= 0.35f;
            NPC.netUpdate = true;
        }

        private bool TryPickSkyShatterSlamTarget(Player target, out float surfaceWorldX, out float surfaceTopY)
        {
            surfaceWorldX = 0f;
            surfaceTopY = 0f;
            if (target == null || !target.active)
                return false;

            // 大跳落点不追求“砸头顶必中”：玩家附近随机落脚点为主，容错更高
            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(6f, 12f);
            float baseY = target.Bottom.Y;
            float maxDelta = (BurrowStrikeTargetOffsetMaxTiles + 10f) * 16f;
            float preciseChance = GetDualPeakPreciseChance();
            float errMul = JumpAndSkillErrorMul;
            float forgivingMinOffsetTiles = DualPeakForgivingMinOffsetTiles * errMul;

            for (int attempt = 0; attempt < 20; attempt++)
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

                // 大跳也允许少量“越过玩家”落点（但仍保持在玩家附近）
                if (Main.rand.NextFloat() < JumpOvershootChance * 0.70f)
                {
                    float side = NPC.Center.X < target.Center.X ? 1f : -1f;
                    float overshootPx = Main.rand.NextFloat(JumpOvershootMinTiles, JumpOvershootMaxTiles) * 16f;
                    x = target.Center.X + side * overshootPx + Main.rand.NextFloat(-0.75f, 0.75f) * 16f * errMul;
                    x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);
                }

                if (!precise)
                {
                    float minOffsetPx = forgivingMinOffsetTiles * 16f;
                    float dx = x - target.Center.X;
                    if (System.Math.Abs(dx) < minOffsetPx)
                    {
                        x = target.Center.X + (dx >= 0f ? minOffsetPx : -minOffsetPx);
                        x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);
                    }
                }

                if (!TryFindSurfaceTopY(x, baseY, out float sx, out float topY, out _))
                    continue;

                surfaceWorldX = sx;
                surfaceTopY = topY;
                return true;
            }

            return false;
        }

        private float GetDualPeakPreciseChance()
        {
            float baseChance;
            if (IsLegendaryLikeDifficulty())
                baseChance = DualPeakPreciseChanceLegendary;
            else if (Main.masterMode)
                baseChance = DualPeakPreciseChanceMaster;
            else if (Main.expertMode)
                baseChance = DualPeakPreciseChanceExpert;
            else
                baseChance = DualPeakPreciseChanceClassic;

            // 精准度 +30%：提高“偏精准”的出现频率（仍做上限，避免变成“次次必中”）
            return MathHelper.Clamp(baseChance * JumpAndSkillAccuracyMul, 0f, 0.75f);
        }

        private void AI_SkyShatterSlamWindup(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            NPC.noTileCollide = false;
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.14f);
            NPC.velocity *= 0.92f;

            if (StateTimer == 1f && Main.netMode != NetmodeID.Server)
            {
                Vector2 p = NPC.Bottom;
                SpawnDigDustAt(p, strength01: 0.75f);
                ScreenShakeSystem.ShakeAt(p, strength: 1.0f, radius: 780f);
                SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.35f, Pitch = -0.20f }, p);
            }

            if (StateTimer < SkyShatterSlamWindupTicks)
                return;

            CurrentState = AIState.SkyShatterSlam;
            StateTimer = 0f;

            NPC.noTileCollide = true;
            NPC.velocity = new Vector2(_skySlamStartVelX, _skySlamStartVelY);
            NPC.netUpdate = true;
        }

        private void AI_SkyShatterSlam(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            float speedMul = GetSpeedMultiplier();
            float g = SkyShatterSlamGravity * speedMul;

            int dir = _skySlamStartVelX >= 0f ? 1 : -1;
            NPC.direction = dir;
            NPC.spriteDirection = dir;
            int totalTilt = System.Math.Max(1, _skySlamFlightTotalTicks);
            float rotT = MathHelper.Clamp(StateTimer / totalTilt, 0f, 1f);
            NPC.rotation = MathHelper.Lerp(BurrowStrikeTiltRadians * dir, 0f, rotT);

            float surfaceTopY = _skySlamTargetSurfaceTopY;
            float maxValidY = (Main.maxTilesY - 10) * 16f;
            if (surfaceTopY < 160f || surfaceTopY > maxValidY)
            {
                if (target != null && target.active &&
                    TryFindSurfaceTopY(target.Center.X, target.Bottom.Y, out _, out float topY, out _))
                {
                    surfaceTopY = topY;
                }
                else if (TryFindSurfaceTopY(NPC.Center.X, NPC.Bottom.Y, out _, out float topY2, out _))
                {
                    surfaceTopY = topY2;
                }

                surfaceTopY = MathHelper.Clamp(surfaceTopY, 160f, maxValidY);
                _skySlamTargetSurfaceTopY = surfaceTopY;
            }
            else
            {
                surfaceTopY = MathHelper.Clamp(surfaceTopY, 160f, maxValidY);
                _skySlamTargetSurfaceTopY = surfaceTopY;
            }

            surfaceTopY = _skySlamTargetSurfaceTopY;
            bool closeToGround = NPC.Bottom.Y >= surfaceTopY - 96f;
            NPC.noTileCollide = !(closeToGround && NPC.velocity.Y > 0f);
            NPC.velocity.Y = System.Math.Min(SkyShatterSlamMaxFallSpeed * speedMul, NPC.velocity.Y + g);
            NPC.velocity.X *= 0.996f;

            int total = System.Math.Max(1, _skySlamFlightTotalTicks);
            bool landed =
                (!NPC.noTileCollide && NPC.collideY) ||
                (NPC.velocity.Y >= 0f && NPC.Bottom.Y >= surfaceTopY - 2f);

            if (!landed)
            {
                if (StateTimer < total + 150)
                    return;

                landed = true;
            }

            NPC.noTileCollide = false;
            NPC.rotation = 0f;
            float desiredTopY = _skySlamTargetSurfaceTopY - NPC.height;
            if (NPC.position.Y > desiredTopY || StateTimer >= total + 150)
                NPC.position.Y = desiredTopY;
            NPC.velocity = new Vector2(NPC.velocity.X * 0.30f, 0f);

            if (Main.netMode != NetmodeID.Server)
            {
                Vector2 impact = NPC.Bottom;
                SpawnDigDustAt(impact, strength01: 1.0f);
                ScreenShakeSystem.ShakeAt(impact, strength: 4.4f, radius: 1100f);
                SoundEngine.PlaySound(SoundID.Item70 with { Volume = 0.55f, Pitch = -0.20f }, impact);

                for (int i = 0; i < 72; i++)
                {
                    Vector2 v = Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / 72f) * Main.rand.NextFloat(7.5f, 10.5f);
                    Dust.NewDustPerfect(impact, DustID.Stone, v, 160, default, Main.rand.NextFloat(1.2f, 1.8f)).noGravity = true;
                }
            }

            // ≤20%：首次环绕弹幕解锁后，每次“大跳砸地”有概率额外生成环绕弹幕（直到吼叫回血事件）
            if (Main.netMode != NetmodeID.MultiplayerClient)
                TrySpawnOrbitShardsOnActionImpact();

            // 10% 暴走：10% 以下每次“大跳砸地”后都接三连小跳（技能期间不做其他攻击）
            if (Main.netMode != NetmodeID.MultiplayerClient && !_postHealMode && IsRageTripleHopEnabled())
            {
                StartRageTripleHop(target);
                return;
            }

            // 回血后固定循环：天降石碎收尾后进入固定歇息 3 秒，再开始下一轮重击
            if (Main.netMode != NetmodeID.MultiplayerClient && _postHealMode)
            {
                if (IsPostHealFinalSmashReady())
                {
                    BeginPostHealFinalSmash();
                    StartHeavySmashFrenzy(target);
                    return;
                }

                AttackCooldown = 0;
                ComboCounter = 0;
                CurrentState = AIState.FrenzyRest;
                StateTimer = 0f;
                _frenzyRestTotalTicks = PostHealRestTicks;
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

    }
}
