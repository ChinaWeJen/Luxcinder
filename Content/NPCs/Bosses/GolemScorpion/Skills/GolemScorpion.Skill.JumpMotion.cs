using Luxcinder.Content.NPCs.Core.BossPhysics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion;

public partial class GolemScorpion : ModNPC
{
    private enum JumpMotionResult : byte
    {
        InFlight,
        Landed,
        TimedOut
    }

    private void BeginJumpMotion(Vector2 targetCenter, float landingTopY, Vector2 launchVelocity)
    {
        _jumpMotionPhase = 0;
        _jumpMotionTicks = 0;
        _jumpMotionTargetX = targetCenter.X;
        _jumpMotionTargetY = targetCenter.Y;
        _jumpMotionLandingTopY = landingTopY;
        _jumpMotionDiveDirectionX = 0f;
        _jumpMotionDiveDirectionY = 1f;
        NPC.collideY = false;
        NPC.velocity = launchVelocity;
    }

    private JumpMotionResult UpdateJumpMotion(
        float gravity,
        float maxFallSpeed,
        float diveSpeed,
        float diveAcceleration,
        float speedMultiplier,
        float groundMargin = 96f,
        int minimumAscentTicks = 12,
        int timeoutTicks = 180)
    {
        _jumpMotionTicks++;
        float speedScale = System.MathF.Max(0.1f, speedMultiplier);

        if (_jumpMotionPhase == 0)
        {
            NPC.velocity.Y = System.MathF.Min(maxFallSpeed * speedScale, NPC.velocity.Y + gravity * speedScale);
            NPC.velocity.X *= JumpAscentHorizontalDrag;

            // 先让起跳有一段明确的上升，再在接近顶点时切入俯冲。
            if ((_jumpMotionTicks >= minimumAscentTicks && NPC.velocity.Y >= -2.2f) || _jumpMotionTicks >= 48)
                BeginJumpDive(speedScale);
        }
        else
        {
            Vector2 target = new(_jumpMotionTargetX, _jumpMotionTargetY);
            Vector2 toTarget = target - NPC.Center;
            toTarget.Y = System.MathF.Max(128f, toTarget.Y);
            Vector2 diveDirection = new(_jumpMotionDiveDirectionX, _jumpMotionDiveDirectionY);
            if (diveDirection.LengthSquared() < 0.01f)
                diveDirection = toTarget.SafeNormalize(Vector2.UnitY);

            BossMotion.MaintainDash(
                NPC,
                diveDirection,
                diveSpeed * speedScale,
                diveAcceleration * speedScale,
                drag: 0.998f);
            // 轻微重力保留重量感，主要方向由锁定的斜向冲刺控制。
            NPC.velocity.Y = System.MathF.Min(maxFallSpeed * speedScale, NPC.velocity.Y + gravity * 0.22f * speedScale);
            NPC.velocity = ClampMotionSpeed(NPC.velocity, diveSpeed * speedScale * 1.08f);
        }

        float landingBottomY = _jumpMotionLandingTopY + NPC.height;
        bool descending = _jumpMotionPhase == 1 && NPC.velocity.Y >= -0.01f;
        bool closeToLandingHeight = NPC.Bottom.Y >= landingBottomY - groundMargin;
        NPC.noTileCollide = !(descending && closeToLandingHeight);
        if (NPC.noTileCollide)
            NPC.collideY = false;

        // 只认 Terraria 的实体碰撞。缓存高度只负责决定何时恢复碰撞，不能充当“空气地面”。
        if (!NPC.noTileCollide && NPC.collideY)
            return JumpMotionResult.Landed;

        return _jumpMotionTicks >= timeoutTicks
            ? JumpMotionResult.TimedOut
            : JumpMotionResult.InFlight;
    }

    private void BeginJumpDive(float speedScale)
    {
        _jumpMotionPhase = 1;
        float horizontal = _jumpMotionTargetX - NPC.Center.X;
        int fallbackDirection = NPC.velocity.X > 0.1f ? 1 : NPC.velocity.X < -0.1f ? -1 : (NPC.direction == 0 ? 1 : NPC.direction);
        if (System.MathF.Abs(horizontal) < JumpDiveMinimumHorizontalAim)
            horizontal = fallbackDirection * JumpDiveMinimumHorizontalAim;

        Vector2 toTarget = new(horizontal, System.MathF.Max(JumpDiveMinimumVerticalAim, _jumpMotionTargetY - NPC.Center.Y));
        Vector2 direction = toTarget.SafeNormalize(new Vector2(NPC.direction == 0 ? 1f : NPC.direction, 1f));
        _jumpMotionDiveDirectionX = direction.X;
        _jumpMotionDiveDirectionY = direction.Y;
        NPC.collideY = false;
        NPC.velocity += direction * (0.35f * speedScale);
        NPC.netUpdate = true;
    }

    private int GetJumpMotionFacingDirection()
    {
        float horizontal = _jumpMotionPhase == 0 ? NPC.velocity.X : _jumpMotionDiveDirectionX;
        if (horizontal > 0.1f)
            return 1;
        if (horizontal < -0.1f)
            return -1;
        return NPC.spriteDirection == 0 ? 1 : NPC.spriteDirection;
    }

    private float GetJumpMotionRotation(float ascentTilt, float diveScale, float maximumDiveTilt)
    {
        int direction = GetJumpMotionFacingDirection();
        if (_jumpMotionPhase == 0)
            return -ascentTilt * direction;

        float localPitch = System.MathF.Atan2(NPC.velocity.Y, System.MathF.Max(0.001f, System.MathF.Abs(NPC.velocity.X)));
        return MathHelper.Clamp(localPitch * direction * diveScale, -maximumDiveTilt, maximumDiveTilt);
    }

    private void AbortJumpMotion()
    {
        bool embedded = Collision.SolidCollision(NPC.position, NPC.width, NPC.height);
        if (embedded)
            _phaseWallTicks = System.Math.Max(_phaseWallTicks, JumpAbortPhaseWallTicks);

        NPC.noTileCollide = embedded;
        NPC.rotation = 0f;
        NPC.velocity *= 0.25f;
        AttackCooldown = System.Math.Max(AttackCooldown, JumpAbortRecoveryTicks);
        ComboCounter = 0;
        CurrentState = AIState.Retreating;
        StateTimer = 0f;
        NPC.netUpdate = true;
    }

    private static Vector2 ClampMotionSpeed(Vector2 value, float maximum)
    {
        float length = value.Length();
        if (length <= maximum || length <= 0.001f)
            return value;
        return value * (maximum / length);
    }
}
