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
            NPC.velocity = new Vector2(_dashLeapStartVelX, _dashLeapStartVelY);
            NPC.netUpdate = true;
        }

        private void AI_DashLeap(Player target)
        {
            EnsureNormalCombatPhysics();
            StateTimer++;

            float speedMul = GetSpeedMultiplier();
            float g = DashLeapGravity * speedMul;

            int dir = _dashLeapStartVelX >= 0f ? 1 : -1;
            NPC.direction = dir;
            NPC.spriteDirection = dir;
            int totalTilt = System.Math.Max(1, _dashLeapFlightTotalTicks);
            float rotT = MathHelper.Clamp(StateTimer / totalTilt, 0f, 1f);
            NPC.rotation = MathHelper.Lerp(BurrowStrikeTiltRadians * dir, 0f, rotT);

            // 贴近落点时恢复碰撞，避免最后一刻“瞬移修正Y”的闪现观感
            float surfaceTopY = _dashLeapTargetSurfaceTopY;
            bool closeToGround = NPC.Bottom.Y >= surfaceTopY - 80f;
            NPC.noTileCollide = !(closeToGround && NPC.velocity.Y > 0f);

            NPC.velocity.Y = System.Math.Min(DashLeapMaxFallSpeed * speedMul, NPC.velocity.Y + g);
            NPC.velocity.X *= 0.995f;

            int total = System.Math.Max(1, _dashLeapFlightTotalTicks);
            bool landed =
                (!NPC.noTileCollide && NPC.collideY) ||
                (NPC.velocity.Y >= 0f && NPC.Bottom.Y >= surfaceTopY - 2f);

            if (!landed)
            {
                // 不允许“时间到就强制结束”：会导致砸在半空然后永远飞着
                if (StateTimer < total + 120)
                    return;

                landed = true;
            }

            // 落地：只修正 Y 到地表上方，避免“横向没到位 -> 结尾瞬移到玩家身边”的观感
            NPC.noTileCollide = false;
            NPC.rotation = 0f;
            float desiredTopY = _dashLeapTargetSurfaceTopY - NPC.height;
            if (NPC.position.Y > desiredTopY || StateTimer >= total + 120)
                NPC.position.Y = desiredTopY;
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

            // 回血后最后 5%：“三连重击”之间的短小跳过渡（落地后立刻接下一次重击）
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

            // 回血后固定循环：重击落地后接 1~3 次小跳，然后天降石碎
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

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                _dashLeapCooldown = RollDashLeapCooldownTicks();
                NPC.netUpdate = true;
            }

            AttackCooldown = ChargeCooldownTicks;
            ComboCounter = 0;
            CurrentState = AIState.Retreating;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }

    }
}
