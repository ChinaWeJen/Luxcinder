using Luxcinder.Content.Effects;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    // 技能：超远浮空撞击（状态执行）。
    public partial class GolemScorpion : ModNPC
    {
        private void AI_LongArcDashWindup(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            // “轻轻慢慢浮空”：蓄力期允许穿墙，避免卡墙导致观感糟糕
            NPC.noTileCollide = true;
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.12f);

            float t = MathHelper.Clamp(StateTimer / LongArcDashWindupTicks, 0f, 1f);
            float ease = t * t * (3f - 2f * t);
            NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, 0f, 0.08f);
            float hoverVy = MathHelper.Lerp(-0.55f, -1.35f, ease);
            NPC.velocity.Y = MathHelper.Lerp(NPC.velocity.Y, hoverVy, 0.08f);
            NPC.velocity *= MathHelper.Lerp(0.90f, 0.96f, ease);
            NPC.velocity *= GeneralDamping;

            if (Main.netMode != NetmodeID.Server)
            {
                if (StateTimer == 1f)
                {
                    ScreenShakeSystem.ShakeAt(NPC.Center, strength: 1.0f, radius: 820f);
                    SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.38f, Pitch = -0.20f }, NPC.Center);
                }

                SpawnLongArcChargeRingDust(NPC.Center, ease);
            }

            if (StateTimer < LongArcDashWindupTicks)
                return;

            // 蓄力结束那一刻，按“当前底部高度”重新计算冲刺弹道，确保浮空不会导致偏移
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                float speedMul = GetSpeedMultiplier();
                float g = LongArcDashGravity * speedMul;

                Vector2 start = NPC.Bottom;
                Vector2 end = new Vector2(_longArcDashAimSurfaceX, _longArcDashTargetSurfaceTopY);
                float dx = end.X - start.X;
                float dy = end.Y - start.Y;
                float distX = System.MathF.Abs(dx);

                float maxVx = LongArcDashMaxHorizSpeed * speedMul;
                int minTicksByHoriz = (int)System.MathF.Ceiling(distX / System.Math.Max(0.01f, maxVx));

                float desiredTicks = MathHelper.Lerp(LongArcDashMinFlightTicks, LongArcDashMaxFlightTicks, MathHelper.Clamp(distX / 1600f, 0f, 1f));
                int totalTicks = (int)System.MathF.Round(MathHelper.Clamp(desiredTicks, LongArcDashMinFlightTicks, LongArcDashMaxFlightTicks));
                if (totalTicks < minTicksByHoriz)
                    totalTicks = minTicksByHoriz;
                totalTicks = System.Math.Clamp(totalTicks, LongArcDashMinFlightTicks, LongArcDashMaxFlightTicks);

                float vx = dx / System.Math.Max(1f, totalTicks);
                float vy = (dy - 0.5f * g * totalTicks * totalTicks) / System.Math.Max(1f, totalTicks);

                // 这是“撞击/俯冲”而非“纯跳跃”：允许初速度略向下（但也限制上抛过猛）
                float minVy = -LongArcDashMaxUpSpeed * speedMul;
                float maxVy = LongArcDashMaxDownSpeed * speedMul;
                vy = MathHelper.Clamp(vy, minVy, maxVy);

                _longArcDashFlightTotalTicks = totalTicks;
                _longArcDashStartVelX = vx;
                _longArcDashStartVelY = vy;

                int dir = vx >= 0f ? 1 : -1;
                NPC.direction = dir;
                NPC.spriteDirection = dir;
            }

            CurrentState = AIState.LongArcDash;
            StateTimer = 0f;

            // 起手：倾斜 45° 用贴图底部冲出去
            NPC.noTileCollide = true;
            NPC.rotation = BurrowStrikeTiltRadians * NPC.spriteDirection;
            NPC.velocity = new Vector2(_longArcDashStartVelX, _longArcDashStartVelY);
            NPC.netUpdate = true;
        }

        private void SpawnLongArcChargeRingDust(Vector2 center, float strength01)
        {
            strength01 = MathHelper.Clamp(strength01, 0f, 1f);
            if (StateTimer % 2f != 0f)
                return;

            int count = 6 + (int)(10f * strength01);
            float radius = MathHelper.Lerp(18f, 44f, strength01);
            float phase = StateTimer * 0.22f;
            float tangential = MathHelper.Lerp(1.0f, 2.4f, strength01);

            for (int i = 0; i < count; i++)
            {
                float a = phase + MathHelper.TwoPi * i / System.Math.Max(1, count);
                Vector2 dir = new Vector2(System.MathF.Cos(a), System.MathF.Sin(a));
                Vector2 pos = center + dir * radius + Main.rand.NextVector2Circular(1.6f, 1.6f);
                Vector2 vel = new Vector2(-dir.Y, dir.X) * tangential + Main.rand.NextVector2Circular(0.35f, 0.35f);

                int d = Dust.NewDust(pos, 2, 2, DustID.Stone, vel.X, vel.Y, Alpha: 160, newColor: default, Scale: 1.05f + 0.45f * strength01);
                Main.dust[d].noGravity = true;
                Main.dust[d].fadeIn = 1.15f;

                if (Main.rand.NextBool(5))
                {
                    int s = Dust.NewDust(pos, 2, 2, DustID.Smoke, vel.X * 0.55f, vel.Y * 0.55f, Alpha: 210, newColor: default, Scale: 0.95f + 0.55f * strength01);
                    Main.dust[s].noGravity = true;
                }
            }
        }

        private void AI_LongArcDash(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            float speedMul = GetSpeedMultiplier();
            float g = LongArcDashGravity * speedMul;

            // 伤害更高：克眼时期的“危险技能”手感
            NPC.damage = System.Math.Max(1, (int)System.MathF.Round(NPC.defDamage * LongArcDashDamageMul * ContactDamageMul));

            int dashDir = _longArcDashStartVelX >= 0f ? 1 : -1;
            if (StateTimer == 1f)
            {
                // 飞行期间不再“面朝玩家”翻转：锁定冲刺方向，避免穿过玩家后突然转身
                NPC.direction = dashDir;
                NPC.spriteDirection = dashDir;
                NPC.rotation = BurrowStrikeTiltRadians * dashDir;
            }

            float surfaceTopY = _longArcDashTargetSurfaceTopY;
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
                _longArcDashTargetSurfaceTopY = surfaceTopY;
            }
            else
            {
                surfaceTopY = MathHelper.Clamp(surfaceTopY, 160f, maxValidY);
                _longArcDashTargetSurfaceTopY = surfaceTopY;
            }

            surfaceTopY = _longArcDashTargetSurfaceTopY;
            // 全程穿墙：这是“超远弹射冲刺”的卖点；落地用“Y 达到地表”判定收招
            NPC.noTileCollide = true;

            NPC.velocity.Y = System.Math.Min(LongArcDashMaxFallSpeed * speedMul, NPC.velocity.Y + g);
            NPC.velocity.X *= 0.999f;

            int total = System.Math.Max(1, _longArcDashFlightTotalTicks);
            float rotT = MathHelper.Clamp(StateTimer / total, 0f, 1f);
            NPC.rotation = MathHelper.Lerp(BurrowStrikeTiltRadians * dashDir, 0f, rotT);
            bool landed =
                (NPC.velocity.Y >= 0f && NPC.Bottom.Y >= surfaceTopY - 2f);

            if (!landed)
            {
                if (StateTimer < total + 150)
                    return;

                landed = true;
            }

            NPC.noTileCollide = false;
            NPC.rotation = 0f;
            float desiredTopY = _longArcDashTargetSurfaceTopY - NPC.height;
            if (NPC.position.Y > desiredTopY || StateTimer >= total + 150)
                NPC.position.Y = desiredTopY;
            NPC.velocity = new Vector2(NPC.velocity.X * 0.25f, 0f);

            if (Main.netMode != NetmodeID.Server)
            {
                Vector2 impact = NPC.Bottom;
                SpawnDigDustAt(impact, strength01: 1.0f);
                ScreenShakeSystem.ShakeAt(impact, strength: 2.6f, radius: 1150f);
                SoundEngine.PlaySound(SoundID.Item70 with { Volume = 0.55f, Pitch = -0.18f }, impact);
            }

            AttackCooldown = ChargeCooldownTicks;
            ComboCounter = 0;
            CurrentState = AIState.Retreating;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }

    }
}
