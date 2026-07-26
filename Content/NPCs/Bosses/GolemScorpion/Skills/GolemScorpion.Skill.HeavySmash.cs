using Luxcinder.Content.Effects;
using Luxcinder.Content.Projectiles.Bosses.GolemScorpionProjectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    // 技能：重击（含暴走歇息）。
    public partial class GolemScorpion : ModNPC
    {
        private void AI_HeavySmashWindup(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            NPC.damage = 0;

            int faceDir = target != null && target.active ? (target.Center.X >= NPC.Center.X ? 1 : -1) : NPC.spriteDirection;
            if (faceDir == 0) faceDir = 1;
            NPC.direction = faceDir;
            NPC.spriteDirection = faceDir;

            if (_heavySmashWindupMode == HeavySmashWindupMode_BackHopLandingPause)
            {
                NPC.noTileCollide = _phaseWallTicks > 0;
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.16f);
                NPC.velocity *= 0.80f;

                if (StateTimer < HeavySmashBackHopLandingPauseTicks)
                    return;

                if (Main.netMode != NetmodeID.MultiplayerClient)
                    BeginHeavySmashJumpToQueuedTarget();
                return;
            }

            if (_heavySmashWindupMode == HeavySmashWindupMode_LinkHopPause)
            {
                NPC.noTileCollide = _phaseWallTicks > 0;
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.16f);
                NPC.velocity *= 0.82f;

                if (StateTimer < HeavySmashLinkHopBufferTicks)
                    return;

                if (Main.netMode != NetmodeID.MultiplayerClient)
                    BeginHeavySmashJumpToQueuedTarget();
                return;
            }

            if (StateTimer == 1f && Main.netMode != NetmodeID.Server)
            {
                Vector2 p = NPC.Bottom;
                SpawnDigDustAt(p, strength01: 0.65f);
                ScreenShakeSystem.ShakeAt(p, strength: 0.8f, radius: 650f);
                SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.30f, Pitch = -0.30f }, p);
            }

            // 0=原地前摇；1=后撤跳前摇
            if (_heavySmashWindupMode != HeavySmashWindupMode_BackHop)
            {
                NPC.noTileCollide = _phaseWallTicks > 0;
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.18f);
                NPC.velocity *= 0.86f;

                if (Main.netMode != NetmodeID.Server && StateTimer % 3f == 0f)
                    SpawnDigDustAt(NPC.Bottom, strength01: 0.45f);

                if (StateTimer < HeavySmashWindupTicks)
                    return;

                if (Main.netMode != NetmodeID.MultiplayerClient)
                    BeginHeavySmashJumpToQueuedTarget();
                return;
            }

            // 后撤跳（面对玩家不转身）
            float speedMul = GetSpeedMultiplier();
            float g = DashLeapGravity * speedMul;

            // 同步兜底：刚进入状态但还没收到 ExtraAI 时，先原地等待一帧
            if (_heavySmashWindupHopTotalTicks <= 0)
            {
                NPC.velocity *= 0.90f;
                return;
            }

            float surfaceTopY = _heavySmashWindupHopTargetSurfaceTopY;
            float maxValidY = (Main.maxTilesY - 10) * 16f;
            surfaceTopY = MathHelper.Clamp(surfaceTopY, 160f, maxValidY);
            _heavySmashWindupHopTargetSurfaceTopY = surfaceTopY;

            if (StateTimer == 1f)
            {
                NPC.noTileCollide = true;
                NPC.velocity = new Vector2(_heavySmashWindupHopStartVelX, _heavySmashWindupHopStartVelY);
                NPC.netUpdate = true;
            }

            int tiltDir = NPC.velocity.X > 0.15f ? 1 : (NPC.velocity.X < -0.15f ? -1 : -faceDir);
            NPC.rotation = MathHelper.Lerp(NPC.rotation, BurrowStrikeTiltRadians * tiltDir, 0.12f);

            bool closeToGround = NPC.Bottom.Y >= surfaceTopY - 80f;
            bool enableCollide = closeToGround && NPC.velocity.Y > 0f;
            NPC.noTileCollide = _phaseWallTicks > 0 || !enableCollide;

            float previousVelocityY = NPC.velocity.Y;
            NPC.velocity.Y = System.Math.Min(HeavySmashBackHopMaxFallSpeed * speedMul, NPC.velocity.Y + g);
            NPC.velocity.X *= 0.996f;

            if (!_heavySmashBackHopDebrisFired && previousVelocityY < 0f && NPC.velocity.Y >= 0f)
            {
                _heavySmashBackHopDebrisFired = true;
                SpawnHeavySmashBackHopDebris(target);
                NPC.netUpdate = true;
            }

            bool landed =
                (!NPC.noTileCollide && NPC.collideY) ||
                (NPC.velocity.Y >= 0f && NPC.Bottom.Y >= surfaceTopY - 2f);

            if (!landed)
            {
                if (StateTimer < _heavySmashWindupHopTotalTicks + 120)
                    return;
                landed = true;
            }

            // 以“当前位置”重新取一次地表，避免目标点与实际落点地形高度差导致的闪跳
            if (TryFindSurfaceTopY(NPC.Center.X, NPC.Bottom.Y, out _, out float snapTopY, out _))
            {
                float maxY = (Main.maxTilesY - 10) * 16f;
                surfaceTopY = MathHelper.Clamp(snapTopY, 160f, maxY);
            }

            NPC.noTileCollide = false;
            NPC.rotation = 0f;
            NPC.position.Y = surfaceTopY - NPC.height;
            NPC.velocity = new Vector2(NPC.velocity.X * 0.25f, 0f);

            if (Main.netMode != NetmodeID.Server)
            {
                Vector2 impact = NPC.Bottom;
                SpawnDigDustAt(impact, strength01: 0.85f);
                ScreenShakeSystem.ShakeAt(impact, strength: 1.1f, radius: 760f);
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                _heavySmashWindupMode = HeavySmashWindupMode_BackHopLandingPause;
                StateTimer = 0f;
                NPC.netUpdate = true;
            }
        }

        private void SpawnHeavySmashBackHopDebris(Player target)
        {
            int faceDir = target != null && target.active && target.Center.X < NPC.Center.X ? -1 : 1;
            float horizontalSpeed = HeavySmashBackHopDebrisBaseHorizontalSpeed * HeavySmashBackHopDebrisRangeMultiplier;
            float upwardSpeed = HeavySmashBackHopDebrisBaseUpSpeed * System.MathF.Sqrt(HeavySmashBackHopDebrisHeightMultiplier);
            Vector2 muzzle = NPC.Center + new Vector2(faceDir * NPC.width * 0.38f, -NPC.height * 0.18f);

            if (Main.netMode != NetmodeID.Server)
            {
                SoundEngine.PlaySound(SoundID.Item69 with { Volume = 0.42f, Pitch = -0.18f }, muzzle);
                ScreenShakeSystem.ShakeAt(muzzle, strength: 0.65f, radius: 620f);
                SpawnDigDustAt(muzzle, strength01: 0.55f);
            }

            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int damage = System.Math.Max(1, (int)System.MathF.Round(NPC.defDamage * RageHopLandingDebrisDamageFactor * StoneDebrisDamageMul));
            int p1 = ModContent.ProjectileType<StoneDebisBarrage1>();
            int p2 = ModContent.ProjectileType<StoneDebisBarrage2>();
            int p3 = ModContent.ProjectileType<StoneDebisBarrage3>();

            for (int i = 0; i < HeavySmashBackHopDebrisCount; i++)
            {
                float spread01 = HeavySmashBackHopDebrisCount <= 1
                    ? 0f
                    : i / (float)(HeavySmashBackHopDebrisCount - 1) - 0.5f;
                Vector2 velocity = new Vector2(faceDir * horizontalSpeed, -upwardSpeed)
                    .RotatedBy(spread01 * HeavySmashBackHopDebrisSpreadRadians * 2f);
                velocity *= Main.rand.NextFloat(0.94f, 1.06f);

                int type = i % 3 switch
                {
                    0 => p1,
                    1 => p2,
                    _ => p3,
                };
                Vector2 spawn = muzzle + Main.rand.NextVector2Circular(4f, 4f);
                Projectile.NewProjectile(NPC.GetSource_FromAI(), spawn, velocity, type, damage, 1.2f, Main.myPlayer, 0.95f);
            }
        }

        private void AI_HeavySmashJump(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            NPC.damage = 0; // 起跳/对齐阶段不靠“贴脸”伤害杀人
            NPC.noTileCollide = true;

            float speedMul = GetSpeedMultiplier();
            float g = HeavySmashGravity * speedMul;

            // 防御式：如果联机同步/热重载导致初速丢失，就在第一帧补算一次
            if (StateTimer == 1f && (_heavySmashStartVelX == 0f && _heavySmashStartVelY == 0f))
            {
                Vector2 start = NPC.Center;
                Vector2 end = new Vector2(_heavySmashTargetSurfaceX, _heavySmashHoverCenterY);
                float dx = end.X - start.X;
                float dy = end.Y - start.Y;

                int totalTicks = System.Math.Max(28, _heavySmashJumpTotalTicks);
                float maxVx = HeavySmashMaxHorizSpeed * speedMul;
                int minTicksByHoriz = (int)System.MathF.Ceiling(System.MathF.Abs(dx) / System.Math.Max(0.01f, maxVx));
                if (totalTicks < minTicksByHoriz)
                    totalTicks = minTicksByHoriz;
                totalTicks = System.Math.Clamp(totalTicks, 28, 90);

                float vx = dx / System.Math.Max(1f, totalTicks);
                float vy = (dy - 0.5f * g * totalTicks * totalTicks) / System.Math.Max(1f, totalTicks);
                float minUp = -HeavySmashBaseUpSpeed * speedMul;
                float maxUp = -HeavySmashMaxUpSpeed * speedMul;
                if (vy > minUp)
                    vy = minUp;
                vy = System.Math.Max(vy, maxUp);

                _heavySmashJumpTotalTicks = totalTicks;
                _heavySmashStartVelX = vx;
                _heavySmashStartVelY = vy;
                NPC.velocity = new Vector2(vx, vy);
                NPC.netUpdate = true;
            }

            // 始终面朝玩家（不转头体系），但旋转倾斜按速度方向，让跳跃更“物理”
            int faceDir = target != null && target.active ? (target.Center.X >= NPC.Center.X ? 1 : -1) : NPC.spriteDirection;
            if (faceDir == 0) faceDir = 1;
            NPC.direction = faceDir;
            NPC.spriteDirection = faceDir;

            int tiltDir = NPC.velocity.X > 0.15f ? 1 : (NPC.velocity.X < -0.15f ? -1 : faceDir);
            float total = System.Math.Max(1, _heavySmashJumpTotalTicks);
            float rotT = MathHelper.Clamp(StateTimer / total, 0f, 1f);
            float rotEase = rotT * rotT * (3f - 2f * rotT);
            NPC.rotation = MathHelper.Lerp(BurrowStrikeTiltRadians * tiltDir, 0f, rotEase);

            // “跳”出来：手动重力 + 限速（noGravity=true 的体系）
            NPC.velocity.Y = System.Math.Min(HeavySmashMaxFallSpeed * speedMul, NPC.velocity.Y + g);
            NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X, -HeavySmashMaxHorizSpeed * speedMul, HeavySmashMaxHorizSpeed * speedMul);

            if (StateTimer < total)
                return;

            CurrentState = AIState.HeavySmashCharge;
            StateTimer = 0f;
            NPC.velocity *= 0.10f;
            NPC.netUpdate = true;
        }

        private void AI_HeavySmashCharge(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            NPC.damage = 0;
            NPC.noTileCollide = true;
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.14f);

            // 悬停对齐到目标点（不瞬移）
            Vector2 desired = new Vector2(_heavySmashTargetSurfaceX, _heavySmashHoverCenterY);
            Vector2 to = desired - NPC.Center;
            float maxSpeed = 10.5f * GetSpeedMultiplier();
            Vector2 desiredVel = to * 0.10f;
            if (desiredVel.Length() > maxSpeed)
                desiredVel = desiredVel.SafeNormalize(Vector2.Zero) * maxSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, 0.18f);
            NPC.velocity *= 0.92f;

            float t = MathHelper.Clamp(StateTimer / HeavySmashChargeTicks, 0f, 1f);
            float ease = t * t * (3f - 2f * t);

            if (Main.netMode != NetmodeID.Server)
            {
                // 地表大圈预警 + “聚集”感（别太吃性能：每帧少量）
                Vector2 ground = new Vector2(_heavySmashTargetSurfaceX, _heavySmashTargetSurfaceTopY);
                SpawnHeavySmashWarnRingDust(ground, ease);

                if (StateTimer == 1f)
                {
                    ScreenShakeSystem.ShakeAt(ground, strength: 0.9f, radius: 700f);
                    SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.35f, Pitch = -0.25f }, ground);
                }
            }

            if (StateTimer < HeavySmashChargeTicks)
                return;

            CurrentState = AIState.HeavySmashSlam;
            StateTimer = 0f;
            NPC.velocity = new Vector2(NPC.velocity.X * 0.15f, 0f);
            NPC.netUpdate = true;
        }

        private void AI_HeavySmashSlam(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            float speedMul = GetSpeedMultiplier();
            float g = HeavySmashSlamGravity * speedMul;

            // 目标地表兜底：地形被炸/挖后，重新取一次地表，避免“砸空气卡死”
            float surfaceTopY = _heavySmashTargetSurfaceTopY;
            float maxValidY = (Main.maxTilesY - 10) * 16f;
            if (surfaceTopY < 160f || surfaceTopY > maxValidY)
            {
                if (TryFindSurfaceTopY(_heavySmashTargetSurfaceX, NPC.Bottom.Y, out _, out float topY, out _))
                    surfaceTopY = topY;
                else if (target != null && target.active && TryFindSurfaceTopY(target.Center.X, target.Bottom.Y, out _, out float topY2, out _))
                    surfaceTopY = topY2;
                else if (TryFindSurfaceTopY(NPC.Center.X, NPC.Bottom.Y, out _, out float topY3, out _))
                    surfaceTopY = topY3;

                surfaceTopY = MathHelper.Clamp(surfaceTopY, 160f, maxValidY);
                _heavySmashTargetSurfaceTopY = surfaceTopY;
            }
            else
            {
                surfaceTopY = MathHelper.Clamp(surfaceTopY, 160f, maxValidY);
                _heavySmashTargetSurfaceTopY = surfaceTopY;
            }

            // 下坠只保留很弱的轨迹修正；落点已经在起跳前锁定，不能继续追着玩家吸附。
            float toX = _heavySmashTargetSurfaceX - NPC.Center.X;
            float desiredVx = MathHelper.Clamp(toX * 0.035f, -HeavySmashMaxHorizSpeed * 0.55f * speedMul, HeavySmashMaxHorizSpeed * 0.55f * speedMul);
            NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, desiredVx, 0.045f);

            int faceDir = target != null && target.active ? (target.Center.X >= NPC.Center.X ? 1 : -1) : NPC.spriteDirection;
            if (faceDir == 0) faceDir = 1;
            NPC.direction = faceDir;
            NPC.spriteDirection = faceDir;

            int tiltDir = NPC.velocity.X > 0.15f ? 1 : (NPC.velocity.X < -0.15f ? -1 : faceDir);
            NPC.rotation = MathHelper.Lerp(NPC.rotation, BurrowStrikeTiltRadians * tiltDir, 0.12f);

            bool closeToGround = NPC.Bottom.Y >= surfaceTopY - 120f;
            NPC.noTileCollide = !(closeToGround && NPC.velocity.Y > 0f);
            NPC.velocity.Y = System.Math.Min(HeavySmashSlamMaxFallSpeed * speedMul, NPC.velocity.Y + g);

            bool landed =
                (!NPC.noTileCollide && NPC.collideY) ||
                (NPC.velocity.Y >= 0f && NPC.Bottom.Y >= surfaceTopY - 2f);

            if (!landed)
            {
                if (StateTimer < HeavySmashSlamMaxTicks)
                    return;
                landed = true;
            }

            NPC.noTileCollide = false;
            NPC.rotation = 0f;
            float desiredTopY = surfaceTopY - NPC.height;
            NPC.position.Y = desiredTopY;
            NPC.velocity = new Vector2(NPC.velocity.X * 0.18f, 0f);

            Vector2 impact = NPC.Bottom;

            if (Main.netMode != NetmodeID.Server)
            {
                SpawnDigDustAt(impact, strength01: 1.0f);
                ScreenShakeSystem.ShakeAt(impact, strength: 4.8f, radius: 1350f);
                // “猛炸”的低沉冲击：不要复用 Item70（其它技能已用过太多次）
                SoundEngine.PlaySound(SoundID.Item74 with { Volume = 0.70f, Pitch = -0.40f }, impact);
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                int shardCount =
                    _postHealMode
                        ? Main.rand.Next(HeavySmashPostHealShardMinCount, HeavySmashPostHealShardMaxCount + 1)
                        : Main.rand.Next(HeavySmashShardMinCount, HeavySmashShardMaxCount + 1);
                SpawnHeavySmashShards(impact, shardCount);
                NPC.netUpdate = true;
            }

            // ≤20%：首次环绕弹幕解锁后，每次重击落地有概率额外生成环绕弹幕（直到吼叫回血事件）
            if (Main.netMode != NetmodeID.MultiplayerClient)
                TrySpawnOrbitShardsOnActionImpact();

            // ≤10%：重击落地后立刻进入下一轮五连跳（循环）
            if (Main.netMode != NetmodeID.MultiplayerClient && IsFrenzy10Active())
            {
                AttackCooldown = 0;
                ComboCounter = 0;
                _frenzyRestTotalTicks = 0;
                StartRageTripleHop(target);
                NPC.netUpdate = true;
                return;
            }

            // 回血后最后 5%：一次性“快速 3 连重击”（不接小跳/天降石碎/歇息）
            if (Main.netMode != NetmodeID.MultiplayerClient && _postHealMode && _postHealFinalSmashRemaining > 0)
            {
                _postHealFinalSmashRemaining = System.Math.Max(0, _postHealFinalSmashRemaining - 1);
                _postHealComboState = PostHealCombo_None;
                _postHealHopsRemaining = 0;

                AttackCooldown = 0;
                ComboCounter = 0;
                _frenzyRestTotalTicks = 0;

                if (_postHealFinalSmashRemaining > 0)
                {
                    _postHealComboState = PostHealCombo_PostHealFinalSmash_LinkHop;
                    NPC.netUpdate = true;

                    // 先小跳过渡，再接下一次重击（更柔和，但保持节奏快）
                     if (!TryStartPostHealFinalSmashLinkHop(target))
                     {
                         _postHealComboState = PostHealCombo_None;
                        StartHeavySmashFrenzyInstant(target);
                     }
                     return;
                 }
             }

            // 回血后固定循环：重击落地后接 1~3 次小跳，再接 1 次天降石碎，最后固定歇息 3 秒
            if (Main.netMode != NetmodeID.MultiplayerClient && _postHealMode)
            {
                AttackCooldown = 0;
                ComboCounter = 0;

                _postHealComboState = PostHealCombo_AfterSmash_Hops;
                _postHealHopsRemaining = Main.rand.Next(PostHealHopChainMinCount, PostHealHopChainMaxCount + 1);
                if (_postHealHopsRemaining < 1)
                    _postHealHopsRemaining = 1;

                // 这段是连招的一部分：不受冷却影响
                _dashLeapCooldown = 0;
                NPC.netUpdate = true;

                bool started = TryStartDashLeapForced(target);
                if (!started)
                {
                    _postHealComboState = PostHealCombo_None;
                    _postHealHopsRemaining = 0;
                    if (Main.rand.NextFloat() < PostHealSkyShatterChance)
                        StartSkyShatter(target);
                    else
                        EnterPostHealRest();
                }

                return;
            }

            AttackCooldown = ChargeCooldownTicks;
            ComboCounter = 0;
            CurrentState = AIState.Retreating;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }

        private void SpawnHeavySmashWarnRingDust(Vector2 groundCenter, float strength01)
        {
            strength01 = MathHelper.Clamp(strength01, 0f, 1f);
            float radius = HeavySmashWarnRingRadius;
            float thick = HeavySmashWarnRingThickness;

            int count = 10 + (int)(18f * strength01);
            for (int i = 0; i < count; i++)
            {
                float ang = Main.rand.NextFloat(0f, MathHelper.TwoPi);
                float r = radius + Main.rand.NextFloat(-thick * 0.5f, thick * 0.5f);
                Vector2 pos = groundCenter + new Vector2(System.MathF.Cos(ang), System.MathF.Sin(ang)) * r;

                // 轻微向 Boss 聚集（看起来像“蓄力吸入”），同时保留一点乱流
                Vector2 vel = (NPC.Center - pos).SafeNormalize(Vector2.UnitY) * Main.rand.NextFloat(0.6f, 2.4f) * (0.65f + 0.70f * strength01);
                vel += Main.rand.NextVector2Circular(0.35f, 0.35f);

                int d = Dust.NewDust(pos - new Vector2(3, 3), 6, 6, DustID.Stone, vel.X, vel.Y, Alpha: 150, newColor: default, Scale: Main.rand.NextFloat(1.05f, 1.55f) + 0.55f * strength01);
                Main.dust[d].noGravity = true;
                Main.dust[d].fadeIn = 1.05f;
                if (Main.rand.NextBool(6))
                {
                    int s = Dust.NewDust(pos - new Vector2(3, 3), 6, 6, DustID.Smoke, vel.X * 0.35f, vel.Y * 0.25f, Alpha: 200, newColor: default, Scale: Main.rand.NextFloat(0.9f, 1.25f));
                    Main.dust[s].noGravity = true;
                }
            }
        }

        private void SpawnHeavySmashShards(Vector2 impact, int count)
        {
            if (count <= 0)
                return;

            int damage = System.Math.Max(1, (int)System.MathF.Round(NPC.defDamage * HeavySmashShardDamageFactor * StoneDebrisDamageMul)); // “跟尾杀一样”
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

                float side = Main.rand.NextBool() ? 1f : -1f;
                float vx = side * Main.rand.NextFloat(HeavySmashShardMinHorizSpeed, HeavySmashShardMaxHorizSpeed);
                float vy = -Main.rand.NextFloat(HeavySmashShardMinUpSpeed, HeavySmashShardMaxUpSpeed);
                Vector2 vel = new Vector2(vx, vy);

                // 起点分布在 Boss 体表附近，避免“都从一个像素点喷出来”
                Vector2 pos = impact + new Vector2(Main.rand.NextFloat(-NPC.width * 0.45f, NPC.width * 0.45f), Main.rand.NextFloat(-NPC.height * 0.35f, -NPC.height * 0.05f));
                Projectile.NewProjectile(NPC.GetSource_FromAI(), pos, vel, type, damage, kb, Main.myPlayer, DyingDebrisRainFallSpeedMul);
            }
        }

        private void AI_FrenzyRest(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            // 如果不再处于“强制重击循环”（暴走 / 回血后），回到正常循环
            if (!IsFrenzy10Active() && !_postHealMode)
            {
                _frenzyRestTotalTicks = 0;
                CurrentState = AIState.Idle;
                StateTimer = 0f;
                NPC.netUpdate = true;
                return;
            }

            // 歇息阶段：不放技能，不冲刺；轻微拉开+减速，给玩家一个“喘气窗口”
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.14f);
            NPC.velocity *= 0.94f;

            if (target != null && target.active && !target.dead)
            {
                Vector2 away = NPC.Center - target.Center;
                if (away.LengthSquared() < 0.001f)
                    away = new Vector2(NPC.Center.X >= target.Center.X ? 1f : -1f, 0f);

                float desiredDist = 360f;
                float dist = away.Length();
                Vector2 dir = away.SafeNormalize(Vector2.UnitX);
                float strength = MathHelper.Clamp((desiredDist - dist) / desiredDist, 0f, 1f);
                // 离得太近就轻轻后撤；离得远就不追（因为马上要重击）
                if (strength > 0.02f)
                {
                    Vector2 desiredVel = dir * (MaxSpeed * 0.50f * strength * GetSpeedMultiplier());
                    NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, 0.08f);
                }
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                if (_postHealMode && IsPostHealFinalSmashReady())
                {
                    BeginPostHealFinalSmash();
                    StartHeavySmashFrenzy(target);
                    return;
                }

                if (_frenzyRestTotalTicks <= 0)
                    _frenzyRestTotalTicks = _postHealMode ? PostHealRestTicks : Main.rand.Next(60, 180 + 1); // 回血后固定 3 秒

                if (StateTimer >= _frenzyRestTotalTicks)
                {
                    _frenzyRestTotalTicks = 0;
                    StartHeavySmashFrenzy(target);
                    return;
                }
            }
        }

    }
}
