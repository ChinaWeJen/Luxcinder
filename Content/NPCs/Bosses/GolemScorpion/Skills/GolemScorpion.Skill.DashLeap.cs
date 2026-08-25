using Luxcinder.Content.Effects;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    // 技能：冲刺跳跃（状态执行）。
    public partial class GolemScorpion : ModNPC
    {
        private void AI_DashLeapWindup(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            NPC.noTileCollide = false;
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.12f);

            if (StateTimer == 1f && Main.netMode != NetmodeID.Server)
            {
                Vector2 p = NPC.Bottom;
                SpawnDigDustAt(p, strength01: 0.45f);
                ScreenShakeSystem.ShakeAt(p, strength: 0.7f, radius: 560f);
                SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.30f, Pitch = -0.18f }, p);
            }

            // 小幅蓄力：略微向下压一下，让“起跳”更像发力
            float t = MathHelper.Clamp(StateTimer / DashLeapWindupTicks, 0f, 1f);
            NPC.velocity *= MathHelper.Lerp(0.88f, 0.96f, t);

            if (StateTimer < DashLeapWindupTicks)
                return;

            CurrentState = AIState.DashLeap;
            StateTimer = 0f;

            // 飞行阶段允许穿墙，避免“跳跃技能也被卡墙”
            NPC.noTileCollide = true;
            BeginJumpMotion(
                new Vector2(_dashLeapTargetCenterX, _dashLeapTargetCenterY),
                _dashLeapLandingTopY,
                new Vector2(_dashLeapStartVelX, _dashLeapStartVelY));
            NPC.netUpdate = true;
        }

        private void AI_DashLeap(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            float speedMul = GetSpeedMultiplier();
            int dir = GetJumpMotionFacingDirection();
            NPC.direction = dir;
            NPC.spriteDirection = dir;
            float targetRotation = GetJumpMotionRotation(0.24f, 0.28f, 1.05f);
            NPC.rotation = MathHelper.Lerp(NPC.rotation, targetRotation, 0.16f);

            // 贴近落点时恢复碰撞，避免最后一刻“瞬移修正Y”的闪现观感
            int total = System.Math.Max(1, _dashLeapFlightTotalTicks);
            JumpMotionResult motionResult = UpdateJumpMotion(
                DashLeapGravity,
                DashLeapMaxFallSpeed,
                DashLeapDiveSpeed,
                DashLeapDiveAcceleration,
                speedMul,
                groundMargin: 88f,
                minimumAscentTicks: 12,
                timeoutTicks: total);

            if (motionResult == JumpMotionResult.InFlight)
                return;

            if (motionResult == JumpMotionResult.TimedOut)
            {
                AbortJumpMotion();
                return;
            }

            // 碰撞系统已经给出了真实落点；这里只释放剩余水平惯性，不再吸附到缓存坐标。
            NPC.noTileCollide = false;
            NPC.rotation = 0f;
            NPC.velocity = new Vector2(NPC.velocity.X * 0.35f, 0f);

            if (Main.netMode != NetmodeID.Server)
            {
                Vector2 impact = NPC.Bottom;
                SpawnDigDustAt(impact, strength01: 1.0f);
                ScreenShakeSystem.ShakeAt(impact, strength: 1.6f, radius: 860f);
                SoundEngine.PlaySound(SoundID.Item70 with { Volume = 0.42f, Pitch = -0.12f }, impact);
            }

            // ≤20%：首次环绕弹幕解锁后，每次落地有概率额外生成环绕弹幕（直到吼叫回血事件）
            if (Main.netMode != NetmodeID.MultiplayerClient)
                TrySpawnOrbitShardsOnActionImpact();

            // 回血后最后 5%：二连重击之间的短小跳过渡（落地后立刻接下一次重击）
            if (Main.netMode != NetmodeID.MultiplayerClient &&
                _postHealMode &&
                _postHealComboState == PostHealCombo_PostHealFinalSmash_LinkHop)
            {
                AttackCooldown = 0;
                ComboCounter = 0;
                _postHealComboState = PostHealCombo_None;
                NPC.netUpdate = true;

                if (target != null && target.active && !target.dead &&
                    TryPickHeavySmashTarget(target, frenzy: true, out float sx, out float topY))
                {
                    _heavySmashCooldown = 0;
                    _heavySmashTargetSurfaceX = sx;
                    _heavySmashTargetSurfaceTopY = topY;
                    _heavySmashHoverCenterY = topY - HeavySmashHoverHeight;

                    GetApproxViewHalfExtentsPixels(out _, out float halfH);
                    float viewTop = target.Center.Y - halfH;
                    float minHoverCenterY = viewTop + 96f;
                    float worldMinCenterY = 160f;
                    _heavySmashHoverCenterY = System.MathF.Max(_heavySmashHoverCenterY, System.MathF.Max(minHoverCenterY, worldMinCenterY));

                    _heavySmashWindupMode = HeavySmashWindupMode_LinkHopPause;
                    CurrentState = AIState.HeavySmashWindup;
                    StateTimer = 0f;
                    NPC.velocity *= 0.25f;
                    NPC.netUpdate = true;
                    return;
                }

                StartHeavySmashFrenzyInstant(target);
                return;
            }

            // 回血后固定循环：重击落地后接 1~2 次小跳，然后按概率衔接天降石碎
            if (Main.netMode != NetmodeID.MultiplayerClient &&
                _postHealMode &&
                _postHealComboState == PostHealCombo_AfterSmash_Hops)
            {
                AttackCooldown = 0;
                ComboCounter = 0;

                _postHealHopsRemaining = System.Math.Max(0, _postHealHopsRemaining - 1);
                _dashLeapCooldown = 0;
                NPC.netUpdate = true;

                if (_postHealHopsRemaining > 0)
                {
                    if (!TryStartDashLeapForced(target))
                    {
                        _postHealHopsRemaining = 0;
                        _postHealComboState = PostHealCombo_None;
                        StartSkyShatter(target);
                    }
                    return;
                }

                _postHealComboState = PostHealCombo_None;
                if (Main.rand.NextFloat() < PostHealSkyShatterChance)
                    StartSkyShatter(target);
                else
                    EnterPostHealRest();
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
