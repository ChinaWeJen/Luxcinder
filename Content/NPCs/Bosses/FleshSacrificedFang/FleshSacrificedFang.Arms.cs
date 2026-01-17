#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    // 手臂长度用腿长做标尺（同一套世界尺度），避免出现“手臂缩到不像能挥到人”的违和感。
    private const float ArmUpperLengthPx = LegUpperLength * 0.85f;
    private const float ArmLowerLengthPx = LegLowerLength * 0.95f;

    private const float ShieldHitThicknessPx = 34f;

    private const float ShoulderOffsetXBodyFactor = 0.18f;
    private const float ShoulderOffsetYBodyFactor = 0.10f;

    private const float ShieldRestOffsetXBodyFactor = 0.18f;
    private const float ShieldRestOffsetYBodyFactor = -0.06f;

    private const float SlashArcDegrees = 220f;
    private const float SlashArcBaseStartDegrees = -90f;
    private const float SlashArcStartOffsetDegrees = 15f;
    private const float SlashWristRadiusFactor = 0.92f;

    private const float ShieldTexAttachX01 = 0.14f;
    private const float ShieldTexAttachY01 = 0.33f; // 连接点靠上：让盾主要向下突
    private const float ShieldVisualRotation = 0f; // 盾素材本身是竖着的右半圆弓形：不旋转，左手仅做水平镜像
    private const float ArmUpperVisualThicknessScale = 0.55f;
    private const float ArmLowerVisualThicknessScale = 0.50f;

    private const float ShieldHeightBodyFactor = 1.25f;
    private const float ShieldWidthScaleFactor = 0.75f;

    private float GetShieldHitReachPx()
    {
        float desiredShieldHeight = BodyHeightPxScaled * ShieldHeightBodyFactor;
        return desiredShieldHeight * MathHelper.Clamp(1f - ShieldTexAttachY01, 0.05f, 0.95f);
    }

    private readonly struct DigArmPose
    {
        public readonly Vector2 Shoulder;
        public readonly Vector2 Elbow;
        public readonly Vector2 Wrist;
        public readonly float ShieldRotation;
        public readonly Vector2 ShieldEdge;
        public readonly bool DrawArm;

        public DigArmPose(Vector2 shoulder, Vector2 elbow, Vector2 wrist, float shieldRotation, Vector2 shieldEdge, bool drawArm)
        {
            Shoulder = shoulder;
            Elbow = elbow;
            Wrist = wrist;
            ShieldRotation = shieldRotation;
            ShieldEdge = shieldEdge;
            DrawArm = drawArm;
        }
    }

    private Vector2 GetArmShoulderWorld(int hand)
    {
        float sideSign = hand == 0 ? -1f : 1f;
        Vector2 body = GetVisualBodyCenterWorld();
        return body + new Vector2(sideSign * (BodyWidthPxScaled * ShoulderOffsetXBodyFactor), -BodyHeightPxScaled * ShoulderOffsetYBodyFactor);
    }

    private Vector2 GetShieldRestWorld(int hand)
    {
        float sideSign = hand == 0 ? -1f : 1f;
        Vector2 body = GetVisualBodyCenterWorld();
        return body + new Vector2(sideSign * (BodyWidthPxScaled * ShieldRestOffsetXBodyFactor), BodyHeightPxScaled * ShieldRestOffsetYBodyFactor);
    }

    private DigArmPose EvaluateDigArmPose(int hand, bool active, AIState state, int stateTimer)
    {
        Vector2 rest = GetShieldRestWorld(hand);
        float restRot = ShieldVisualRotation;

        if (!active)
        {
            float reach = GetShieldHitReachPx();
            Vector2 restEdge = rest + RotVec(restRot + MathHelper.PiOver2) * reach;
            return new DigArmPose(GetArmShoulderWorld(hand), rest, rest, restRot, restEdge, drawArm: false);
        }

        Vector2 shoulder = GetArmShoulderWorld(hand);
        float sideSign = hand == 0 ? -1f : 1f;

        float wristRadius = MathHelper.Clamp((ArmUpperLengthPx + ArmLowerLengthPx) * SlashWristRadiusFactor, 160f, 285f);
        float arcStart = MathHelper.ToRadians(SlashArcBaseStartDegrees + sideSign * SlashArcStartOffsetDegrees);
        float arc = sideSign * MathHelper.ToRadians(SlashArcDegrees);
        float arcEnd = arcStart + arc;
        float sweepRotationOffset = arc < 0f ? MathHelper.Pi : 0f;

        Vector2 ArcWrist(float angle)
        {
            Vector2 dir = RotVec(angle);
            return shoulder + dir * wristRadius;
        }

        Vector2 wrist = rest;
        float rot = restRot;

        switch (state)
        {
            case AIState.SlashWindup:
            {
                int windup = Math.Max(1, _slashWindupTicksCurrent > 0 ? _slashWindupTicksCurrent : SlashWindupTicks);
                float t = MathHelper.Clamp(stateTimer / (float)windup, 0f, 1f);
                float e = EaseOutCubic(t);
                wrist = Vector2.Lerp(rest, ArcWrist(arcStart), e);
                rot = MathHelper.Lerp(restRot, arcStart + sweepRotationOffset, e);
                break;
            }
            case AIState.Slashing:
            {
                float t = MathHelper.Clamp(stateTimer / (float)Math.Max(1, SlashActiveTicks), 0f, 1f);
                float e = SmoothStep(t);
                float angle = arcStart + arc * e;
                wrist = ArcWrist(angle);
                rot = angle + sweepRotationOffset;
                break;
            }
            case AIState.SlashRecover:
            {
                float t = MathHelper.Clamp(stateTimer / (float)Math.Max(1, SlashRecoverTicks), 0f, 1f);
                float e = EaseOutCubic(t);
                wrist = Vector2.Lerp(ArcWrist(arcEnd), rest, e);
                rot = MathHelper.Lerp(arcEnd + sweepRotationOffset, restRot, e);
                break;
            }
            default:
            {
                float reach = GetShieldHitReachPx();
                Vector2 restEdge = rest + RotVec(restRot + MathHelper.PiOver2) * reach;
                return new DigArmPose(shoulder, rest, rest, restRot, restEdge, drawArm: false);
            }
        }

        SolveTwoBoneIKOutward(shoulder, wrist, ArmUpperLengthPx, ArmLowerLengthPx, NPC.Center.X, sideSign, out Vector2 elbow);
        float reachDown = GetShieldHitReachPx();
        Vector2 edge = wrist + RotVec(rot + MathHelper.PiOver2) * reachDown;
        return new DigArmPose(shoulder, elbow, wrist, rot, edge, drawArm: true);
    }

    private void DrawArmsAndShields(SpriteBatch spriteBatch, Texture2D armTex, Texture2D shieldTex, Vector2 screenPos, Color drawColor)
    {
        float desiredShieldHeight = BodyHeightPxScaled * ShieldHeightBodyFactor;
        float shieldScaleY = desiredShieldHeight / MathF.Max(1f, shieldTex.Height);
        Vector2 shieldScale = new Vector2(shieldScaleY * ShieldWidthScaleFactor, shieldScaleY);
        Vector2 attach = new Vector2(shieldTex.Width * ShieldTexAttachX01, shieldTex.Height * ShieldTexAttachY01);

        Vector2 handleTex = new Vector2(0f, armTex.Height);
        Vector2 tipTex = new Vector2(armTex.Width, 0f);

        bool isAttackState =
            CurrentState == AIState.SlashWindup ||
            CurrentState == AIState.Slashing ||
            CurrentState == AIState.SlashRecover;

        for (int hand = 0; hand < 2; hand++)
        {
            bool active = isAttackState && hand == AttackHand;
            DigArmPose pose = EvaluateDigArmPose(hand, active, CurrentState, StateTimer);

            if (pose.DrawArm)
            {
                bool flipX = hand == 0;
                DrawAnchoredSegment(spriteBatch, armTex, screenPos, pose.Shoulder, pose.Elbow, handleTex, tipTex, flipX, drawColor * 0.92f, ArmUpperVisualThicknessScale);
                DrawAnchoredSegment(spriteBatch, armTex, screenPos, pose.Elbow, pose.Wrist, handleTex, tipTex, flipX, drawColor * 0.95f, ArmLowerVisualThicknessScale);
            }

            bool flipShieldX = hand == 0;
            SpriteEffects effects = flipShieldX ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            Vector2 origin = attach;
            if (flipShieldX)
                origin.X = shieldTex.Width - origin.X;
            spriteBatch.Draw(
                shieldTex,
                pose.Wrist - screenPos,
                sourceRectangle: null,
                color: drawColor,
                rotation: pose.ShieldRotation,
                origin: origin,
                scale: shieldScale,
                effects: effects,
                layerDepth: 0f
            );
        }
    }

    private bool TryApplyDigShieldDamage(Player target, int hand, int prevTimer, int curTimer)
    {
        if (target.immune)
            return false;

        DigArmPose prev = EvaluateDigArmPose(hand, active: true, AIState.Slashing, prevTimer);
        DigArmPose cur = EvaluateDigArmPose(hand, active: true, AIState.Slashing, curTimer);

        float collisionPoint = 0f;
        bool hit =
            Collision.CheckAABBvLineCollision(target.position, target.Size, prev.ShieldEdge, cur.ShieldEdge, ShieldHitThicknessPx, ref collisionPoint) ||
            Collision.CheckAABBvLineCollision(target.position, target.Size, cur.Wrist, cur.ShieldEdge, ShieldHitThicknessPx, ref collisionPoint) ||
            Collision.CheckAABBvLineCollision(target.position, target.Size, prev.Wrist, prev.ShieldEdge, ShieldHitThicknessPx, ref collisionPoint);

        if (!hit)
            return false;

        int dir = target.Center.X < NPC.Center.X ? -1 : 1;
        float mult = _slashDamageMultiplierCurrent > 1f ? _slashDamageMultiplierCurrent : 1f;
        int damage = Math.Max(1, (int)MathF.Round(NPC.damage * mult));
        target.Hurt(PlayerDeathReason.ByNPC(NPC.whoAmI), damage, dir);
        return true;
    }
}
