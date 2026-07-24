using Luxcinder.Content.Effects;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    // 技能：伏地突击（状态执行）。
    public partial class GolemScorpion : ModNPC
    {
        private void AI_BurrowStrikeEnter(Player target)
        {
            StateTimer++;

            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.noGravity = true;
            NPC.noTileCollide = true;

            float speedMul = GetSpeedMultiplier();

            if (StateTimer == 1f)
            {
                // 先“蹦”一下，再斜着钻地：更有攻击前摇感
                NPC.velocity = new Vector2(NPC.spriteDirection * 2.2f * speedMul, -6.8f * speedMul);
            }

            if (StateTimer <= BurrowStrikeEnterHopTicks)
            {
                float hopT = MathHelper.Clamp(StateTimer / BurrowStrikeEnterHopTicks, 0f, 1f);
                NPC.rotation = MathHelper.Lerp(0f, BurrowStrikeTiltRadians * NPC.spriteDirection * 0.35f, hopT);
                NPC.alpha = 0;

                // 模拟一个短促抛物线（NPC 无重力，所以这里手动“补重力”）
                NPC.velocity.X *= 0.98f;
                NPC.velocity.Y = System.Math.Min(5.2f * speedMul, NPC.velocity.Y + 0.42f * speedMul);

                if (Main.netMode != NetmodeID.Server && StateTimer % 4f == 0f)
                    SpawnDigDustAt(NPC.Bottom, strength01: 0.18f);

                return;
            }

            float digT = MathHelper.Clamp((StateTimer - BurrowStrikeEnterHopTicks) / BurrowStrikeEnterDigTicks, 0f, 1f);
            NPC.rotation = MathHelper.Lerp(BurrowStrikeTiltRadians * NPC.spriteDirection * 0.35f, BurrowStrikeTiltRadians * NPC.spriteDirection, digT);
            NPC.alpha = (int)MathHelper.Lerp(0f, 255f, digT);

            Vector2 burrowDir = new Vector2(NPC.spriteDirection, 1f).SafeNormalize(Vector2.UnitY);
            NPC.velocity = burrowDir * (BurrowStrikeEnterSpeed * speedMul);

            if (Main.netMode != NetmodeID.Server && StateTimer % 3f == 0f)
                SpawnDigDustAt(NPC.Bottom, strength01: 0.35f + 0.35f * digT);

            if (digT < 1f)
                return;

            NPC.velocity = Vector2.Zero;
            NPC.position.X = _burrowStrikeSurfaceX - NPC.width * 0.5f;
            NPC.position.Y = _burrowStrikeEmergeStartY;
            NPC.alpha = 255;

            CurrentState = _burrowRelocateMode ? AIState.BurrowStrikeEmerge : AIState.BurrowStrikeWarning;
            StateTimer = 0;
            NPC.netUpdate = true;
        }

        private void AI_BurrowStrikeWarning(Player target)
        {
            StateTimer++;

            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.alpha = 255;

            if (_burrowRelocateMode)
            {
                // 追击钻地：不做预警，直接破土回到战场
                CurrentState = AIState.BurrowStrikeEmerge;
                StateTimer = 0;
                NPC.netUpdate = true;
                return;
            }

            int total = System.Math.Max(1, _burrowStrikeWarningTotalTicks);
            float p = MathHelper.Clamp(StateTimer / total, 0f, 1f);

            if (Main.netMode != NetmodeID.Server)
            {
                float spreadX = _burrowStrikeWarningSpreadX > 0.01f ? _burrowStrikeWarningSpreadX : BurrowStrikeWarningSpreadX;
                float spreadY = _burrowStrikeWarningSpreadY > 0.01f ? _burrowStrikeWarningSpreadY : BurrowStrikeWarningSpreadY;
                // 三个预警圈必须是“固定世界坐标”，不能随着玩家/镜头跑。
                // 之前为了“强行显示在屏幕内”对 X 做了每帧 clamp，导致预警圈跟着镜头移动，看起来像追着玩家跑。
                // 这里改为：只在进入预警的第一帧，把点重新贴到地面（防止极端情况 Y 偏移），之后全程使用固定坐标。
                if (StateTimer == 1f && _burrowStrikeWarningRingCount > 0 && target != null)
                {
                    static void FixRing(ref float x, ref float y, GolemScorpion self)
                    {
                        if (self.TryFindSurfaceTopY(x, y, out float sx, out float topY, out _))
                        {
                            x = sx;
                            y = topY;
                        }
                    }

                    FixRing(ref _burrowStrikeWarningRingSurfaceX1, ref _burrowStrikeWarningRingSurfaceTopY1, this);
                    FixRing(ref _burrowStrikeWarningRingSurfaceX2, ref _burrowStrikeWarningRingSurfaceTopY2, this);
                    FixRing(ref _burrowStrikeWarningRingSurfaceX3, ref _burrowStrikeWarningRingSurfaceTopY3, this);
                    if (_burrowStrikeWarningRingCount >= 4)
                        FixRing(ref _burrowStrikeWarningRingSurfaceX4, ref _burrowStrikeWarningRingSurfaceTopY4, this);
                }

                int rings = _burrowStrikeWarningRingCount > 0 ? _burrowStrikeWarningRingCount : BurrowStrikeWarningRingCount;
                int dustCount = 5 + (int)(10f * p);

                for (int ringIndex = 0; ringIndex < rings; ringIndex++)
                {
                    Vector2 rawSurface =
                        ringIndex == 0 ? new Vector2(_burrowStrikeWarningRingSurfaceX1, _burrowStrikeWarningRingSurfaceTopY1) :
                        ringIndex == 1 ? new Vector2(_burrowStrikeWarningRingSurfaceX2, _burrowStrikeWarningRingSurfaceTopY2) :
                        ringIndex == 2 ? new Vector2(_burrowStrikeWarningRingSurfaceX3, _burrowStrikeWarningRingSurfaceTopY3) :
                        new Vector2(_burrowStrikeWarningRingSurfaceX4, _burrowStrikeWarningRingSurfaceTopY4);

                    Vector2 surface = rawSurface;
                    for (int i = 0; i < dustCount; i++)
                    {
                        Vector2 spawnPos = surface + new Vector2(Main.rand.NextFloat(-spreadX, spreadX), Main.rand.NextFloat(-spreadY, spreadY));
                        Vector2 vel = new Vector2(Main.rand.NextFloat(-1.4f, 1.4f), Main.rand.NextFloat(-2.4f, -0.6f)) * (0.5f + 0.8f * p);
                        int d = Dust.NewDust(spawnPos, 6, 6, DustID.Stone, vel.X, vel.Y, Alpha: 130, newColor: default, Scale: 1.05f + 0.75f * p);
                        Main.dust[d].noGravity = true;
                    }

                    if (StateTimer % 20f == 0f)
                        SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.18f, Pitch = -0.35f }, surface);
                }

                // 震动不绑定到“真实破土点”，避免预警泄露答案
                float shake = MathHelper.Lerp(0.35f, 0.95f, p);
                ScreenShakeSystem.ShakeAt(target.Center, strength: shake, radius: 700f);
            }

            if (StateTimer < total)
                return;

            CurrentState = AIState.BurrowStrikeEmerge;
            StateTimer = 0;
            NPC.position.X = _burrowStrikeSurfaceX - NPC.width * 0.5f;
            NPC.position.Y = _burrowStrikeEmergeStartY;
            NPC.velocity = Vector2.Zero;
            NPC.alpha = 255;
            NPC.rotation = BurrowStrikeTiltRadians * NPC.spriteDirection;
            NPC.netUpdate = true;
        }

        private void AI_BurrowStrikeEmerge(Player target)
        {
            StateTimer++;

            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.noGravity = true;
            NPC.noTileCollide = true;

            float t = MathHelper.Clamp(StateTimer / BurrowStrikeEmergeTicks, 0f, 1f);
            float smooth = 1f - (1f - t) * (1f - t);

            NPC.position.Y = MathHelper.Lerp(_burrowStrikeEmergeStartY, _burrowStrikeEmergeTargetY, smooth);
            NPC.alpha = (int)MathHelper.Lerp(255f, 0f, smooth);
            NPC.rotation = MathHelper.Lerp(BurrowStrikeTiltRadians * NPC.spriteDirection, 0f, smooth);

            // 40% 以下：刚“露头”就能造成接触伤害（更有威胁）。
            // 但仍保持演出期间无敌（dontTakeDamage=true），避免被玩家在地表提示阶段白打。
            if (IsLowLifeBoostActive() && smooth >= 0.25f)
                NPC.damage = GetContactDamage();

            if (Main.netMode != NetmodeID.Server)
            {
                Vector2 surface = new Vector2(_burrowStrikeSurfaceX, _burrowStrikeSurfaceTopY);
                SpawnDigDustAt(surface, strength01: 0.9f);
            }

            if (t < 1f)
                return;

            NPC.noTileCollide = false;
            NPC.dontTakeDamage = false;
            NPC.damage = GetContactDamage();
            NPC.noGravity = true;
            NPC.alpha = 0;
            NPC.rotation = 0f;

            if (_burrowRelocateMode)
            {
                _burrowRelocateMode = false;

                // 追击钻地：破土后不做抛物线砸地，只是回到战场并接一个“后撤”让衔接更柔和
                NPC.velocity = Vector2.Zero;

                if (Main.netMode != NetmodeID.Server)
                {
                    Vector2 emergePos = NPC.Bottom;
                    SpawnDigDustAt(emergePos, strength01: 0.85f);
                    ScreenShakeSystem.ShakeAt(emergePos, strength: 1.2f, radius: 780f);
                    SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.28f, Pitch = -0.25f }, emergePos);
                }

                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    // 避免刚追击钻地结束就立刻再次触发伏地突击（看起来像抽搐）
                    _burrowStrikeCooldown = System.Math.Max(_burrowStrikeCooldown, 180);
                    NPC.netUpdate = true;
                }

                AttackCooldown = ChargeCooldownTicks;
                ComboCounter = 0;
                CurrentState = AIState.Retreating;
                StateTimer = 0;
                NPC.netUpdate = true;
                return;
            }

            // 让落点更贴玩家位置：按“预计落地时间”解算水平速度（尾巴砸点不再飘在周围）
            float speedMul = GetSpeedMultiplier();
            float leapUp = BurrowStrikeLeapUpSpeed * speedMul;
            float gravity = BurrowStrikeGravity * speedMul;
            float timeToLand = System.Math.Max(16f, (2f * leapUp) / System.Math.Max(0.01f, gravity));
            float predictX = target.Center.X + target.velocity.X * timeToLand * 0.80f;
            float vx = (predictX - _burrowStrikeSurfaceX) / timeToLand;
            float vxClamp = BurrowStrikeLeapHorizontalSpeed * speedMul;
            vx = MathHelper.Clamp(vx, -vxClamp, vxClamp);
            NPC.velocity = new Vector2(vx, -leapUp);

            CurrentState = AIState.BurrowStrikeLeap;
            StateTimer = 0;
            NPC.netUpdate = true;
        }

        private void AI_BurrowStrikeLeap(Player target)
        {
            StateTimer++;

            NPC.dontTakeDamage = false;
            NPC.damage = GetContactDamage();
            NPC.noGravity = true;
            NPC.noTileCollide = false;
            float speedMul = GetSpeedMultiplier();

            float leapUp = BurrowStrikeLeapUpSpeed * speedMul;
            float gravity = BurrowStrikeGravity * speedMul;
            float timeToLand = System.Math.Max(16f, (2f * leapUp) / System.Math.Max(0.01f, gravity));
            float rotT = MathHelper.Clamp(StateTimer / timeToLand, 0f, 1f);
            int dir =
                NPC.velocity.X > 0.10f ? 1 :
                NPC.velocity.X < -0.10f ? -1 :
                (NPC.spriteDirection == 0 ? 1 : NPC.spriteDirection);
            NPC.direction = dir;
            NPC.spriteDirection = dir;
            NPC.rotation = MathHelper.Lerp(BurrowStrikeTiltRadians * dir, 0f, rotT);

            NPC.velocity.Y = System.Math.Min(BurrowStrikeMaxFallSpeed * speedMul, NPC.velocity.Y + BurrowStrikeGravity * speedMul);

            if (!NPC.collideY || NPC.velocity.Y < 0f)
                return;

            if (Main.netMode != NetmodeID.Server)
            {
                Vector2 impactPos = NPC.Bottom;
                for (int i = 0; i < 24; i++)
                {
                    Vector2 v = new Vector2(Main.rand.NextFloat(-4.2f, 4.2f), Main.rand.NextFloat(-5.6f, -1.2f));
                    int d = Dust.NewDust(impactPos + new Vector2(-8, -8), 16, 16, DustID.Stone, v.X, v.Y, Alpha: 120, newColor: default, Scale: 1.2f);
                    Main.dust[d].noGravity = true;
                }

                SoundEngine.PlaySound(SoundID.Item70 with { Volume = 0.55f, Pitch = -0.10f }, impactPos);
                ScreenShakeSystem.ShakeAt(impactPos, strength: 4.2f, radius: 900f);
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                _burrowStrikeCooldown = RollBurrowStrikeCooldownTicks();
                NPC.netUpdate = true;
            }

            NPC.velocity = new Vector2(NPC.velocity.X * 0.35f, 0f);
            NPC.rotation = 0f;

            CurrentState = AIState.BurrowStrikeRecover;
            StateTimer = 0;
        }

        private void AI_BurrowStrikeRecover(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            Vector2 desiredVel = new Vector2(0f, -2.6f);
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVel, 0.08f);
            NPC.velocity *= 0.985f;

            if (StateTimer < BurrowStrikeRecoverTicks)
                return;

            AttackCooldown = Main.rand.Next(AttackRecoveryMinTicks, AttackRecoveryMaxTicks + 1);
            ComboCounter = 0;
            CurrentState = AIState.Retreating;
            StateTimer = 0;
            NPC.netUpdate = true;
        }

    }
}
