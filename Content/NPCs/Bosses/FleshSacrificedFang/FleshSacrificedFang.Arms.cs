#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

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

    private const float SlashArcDegrees = 180f;
    private const float SlashArcEndBaseDegrees = 90f; // 铅垂向下
    private const float SlashArcEndOffsetDegrees = 30f; // 口径：到底相对铅垂偏移 30°（严格左右镜像）
    // 保持“手臂轨迹/肘关节观感”基本不变（避免像镐击），优先通过盾自身旋转来做“像刀一样横扫”。
    private const float SlashWristRadiusFactor = 0.92f;
    // 盾姿态口径（用户）：用“肩->腕”的半径方向定义盾刃轴的夹角，并严格左右镜像。
    // - AlignBlend 越大，越接近“纯半径驱动”，扫掠面积更稳定；太大可能显得僵。
    // - EdgeRadiusOffset 越大，“盾刃轴（ShieldEdge）”越接近半径反向（注意会翻转贴图姿态）。
    private const float ShieldRadiusAlignBlend = 0.90f;
    private const float ShieldEdgeRadiusOffsetDegrees = 0f;

    private const float ShieldTexAttachX01 = 0.14f;
    private const float ShieldTexAttachY01 = 0.33f; // 连接点靠上：让盾主要向下突
    private const float ShieldVisualRotation = 0f; // 盾素材本身是竖着的右半圆弓形：不旋转，左手仅做水平镜像
    private const float ArmUpperVisualThicknessScale = 0.55f;
    private const float ArmLowerVisualThicknessScale = 0.50f;

    private const float ShieldHeightBodyFactor = 1.25f;
    private const float ShieldWidthScaleFactor = 0.75f;

    // 盾命中区域（贴图空间裁剪）：
    // 需求口径：宽 2/3，高与原贴图一致；并向“盾刃一侧”偏置裁剪，去掉贴图右侧的空白 1/3。
    private const float ShieldHitRectWidth01 = 2f / 3f;
    private const float ShieldHitRectX01 = 0f;
    private const float ShieldHitRectHeight01 = 1f;
    private const float ShieldHitRectY01 = 0f;

    private float GetShieldHitReachPx()
    {
        float desiredShieldHeight = BodyHeightPxScaled * ShieldHeightBodyFactor;
        return desiredShieldHeight * MathHelper.Clamp(1f - ShieldTexAttachY01, 0.05f, 0.95f);
    }

    private readonly record struct ShieldHitObb(Vector2 Center, Vector2 AxisU, Vector2 AxisV, float HalfU, float HalfV);

    private ShieldHitObb EvaluateShieldHitObb(int hand, AIState state, int stateTimer)
    {
        DigArmPose pose = EvaluateDigArmPose(hand, active: true, state, stateTimer);

        Texture2D shieldTex = ModContent.Request<Texture2D>("Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/BloodiedBoneBow").Value;
        float texW = MathF.Max(1f, shieldTex.Width);
        float texH = MathF.Max(1f, shieldTex.Height);

        float desiredShieldHeight = BodyHeightPxScaled * ShieldHeightBodyFactor;
        float shieldScaleY = desiredShieldHeight / texH;
        Vector2 scale = new Vector2(shieldScaleY * ShieldWidthScaleFactor, shieldScaleY);

        Vector2 attach = new Vector2(texW * ShieldTexAttachX01, texH * ShieldTexAttachY01);

        float rectW = texW * ShieldHitRectWidth01;
        float rectH = texH * ShieldHitRectHeight01;
        float rectX = texW * ShieldHitRectX01;
        float rectY = texH * ShieldHitRectY01;

        Vector2 rectCenterTex = new Vector2(rectX + rectW * 0.5f, rectY + rectH * 0.5f);
        Vector2 centerFromAttachTex = rectCenterTex - attach;

        float flipSign = hand == 0 ? -1f : 1f;
        Vector2 axisU = RotVec(pose.ShieldRotation) * flipSign;
        Vector2 axisV = RotVec(pose.ShieldRotation + MathHelper.PiOver2);

        Vector2 centerOffsetWorld =
            axisU * (centerFromAttachTex.X * scale.X) +
            axisV * (centerFromAttachTex.Y * scale.Y);

        Vector2 center = pose.Wrist + centerOffsetWorld;
        float halfU = MathF.Abs(rectW * 0.5f * scale.X);
        float halfV = MathF.Abs(rectH * 0.5f * scale.Y);
        return new ShieldHitObb(center, axisU, axisV, halfU, halfV);
    }

    private static bool IntersectsShieldHitObbAabb(ShieldHitObb obb, Vector2 aabbPos, Vector2 aabbSize)
    {
        Vector2 aabbCenter = aabbPos + aabbSize * 0.5f;
        float hx = MathF.Abs(aabbSize.X) * 0.5f;
        float hy = MathF.Abs(aabbSize.Y) * 0.5f;

        Vector2 rel = aabbCenter - obb.Center;
        Vector2 u = obb.AxisU;
        Vector2 v = obb.AxisV;

        // SAT: AABB axes (X,Y)
        float rX = hx + obb.HalfU * MathF.Abs(u.X) + obb.HalfV * MathF.Abs(v.X);
        if (MathF.Abs(rel.X) > rX)
            return false;

        float rY = hy + obb.HalfU * MathF.Abs(u.Y) + obb.HalfV * MathF.Abs(v.Y);
        if (MathF.Abs(rel.Y) > rY)
            return false;

        // SAT: OBB axes (U,V)
        float relU = rel.X * u.X + rel.Y * u.Y;
        float rU = obb.HalfU + hx * MathF.Abs(u.X) + hy * MathF.Abs(u.Y);
        if (MathF.Abs(relU) > rU)
            return false;

        float relV = rel.X * v.X + rel.Y * v.Y;
        float rV = obb.HalfV + hx * MathF.Abs(v.X) + hy * MathF.Abs(v.Y);
        if (MathF.Abs(relV) > rV)
            return false;

        return true;
    }

    private ShieldHitObb EvaluateShieldHitObbForDamage(int hand, int timer)
    {
        int t = Math.Clamp(timer, 0, SlashActiveTicks);
        return EvaluateShieldHitObb(hand, AIState.Slashing, t);
    }

    private void GetShieldHitObbCorners(ShieldHitObb obb, out Vector2 p0, out Vector2 p1, out Vector2 p2, out Vector2 p3)
    {
        Vector2 du = obb.AxisU * obb.HalfU;
        Vector2 dv = obb.AxisV * obb.HalfV;
        p0 = obb.Center - du - dv;
        p1 = obb.Center + du - dv;
        p2 = obb.Center + du + dv;
        p3 = obb.Center - du + dv;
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
        float arc = sideSign * MathHelper.ToRadians(SlashArcDegrees);
        float arcEnd = MathHelper.ToRadians(SlashArcEndBaseDegrees + sideSign * SlashArcEndOffsetDegrees);
        float arcStart = arcEnd - arc;

        Vector2 ArcWrist(float angle)
        {
            Vector2 dir = RotVec(angle);
            return shoulder + dir * wristRadius;
        }

        Vector2 wrist = rest;
        float alignWeight = 0f;

        switch (state)
        {
            case AIState.SlashWindup:
            {
                int windup = Math.Max(1, _slashWindupTicksCurrent > 0 ? _slashWindupTicksCurrent : SlashWindupTicks);
                float t = MathHelper.Clamp(stateTimer / (float)windup, 0f, 1f);
                float e = EaseOutCubic(t);
                wrist = Vector2.Lerp(rest, ArcWrist(arcStart), e);
                alignWeight = e;
                break;
            }
            case AIState.Slashing:
            {
                int denom = Math.Max(1, SlashActiveTicks - 1);
                float t = MathHelper.Clamp((stateTimer - 1) / (float)denom, 0f, 1f);
                float e = SmoothStep(t);
                float angle = arcStart + arc * e;
                wrist = ArcWrist(angle);
                alignWeight = 1f;
                break;
            }
            case AIState.SlashRecover:
            {
                float t = MathHelper.Clamp(stateTimer / (float)Math.Max(1, SlashRecoverTicks), 0f, 1f);
                // 口径：到底不要立刻“刹车式回拉”，Recover 起步要慢，速度自然起来。
                float e = EaseInCubic(t);
                wrist = Vector2.Lerp(ArcWrist(arcEnd), rest, e);
                alignWeight = 1f - e;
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
        float radiusAngle = (wrist - shoulder).ToRotation();
        float edgeRadiusOffset = sideSign * MathHelper.ToRadians(ShieldEdgeRadiusOffsetDegrees);
        float targetEdgeAngle = radiusAngle + edgeRadiusOffset;
        float targetRot = targetEdgeAngle - MathHelper.PiOver2;
        float alignT = MathHelper.Clamp(ShieldRadiusAlignBlend * alignWeight, 0f, 1f);
        float rot = LerpAngleShortest(restRot, targetRot, alignT);
        float reachDown = GetShieldHitReachPx();
        Vector2 edge = wrist + RotVec(rot + MathHelper.PiOver2) * reachDown;
        return new DigArmPose(shoulder, elbow, wrist, rot, edge, drawArm: true);
    }

    private static float LerpAngleShortest(float from, float to, float t)
    {
        t = MathHelper.Clamp(t, 0f, 1f);
        float delta = MathHelper.WrapAngle(to - from);
        return from + delta * t;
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

        // 新口径：命中盒覆盖贴图（去掉右侧空白 1/3），而不是“盾段粗线带”。
        // 仍然做 tick 内扫掠采样，避免高速旋转/位移漏判。
        int start = Math.Min(prevTimer, curTimer);
        int end = Math.Max(prevTimer, curTimer);
        const int timeSamples = 3;

        bool hit = false;
        for (int i = 0; i <= timeSamples; i++)
        {
            float a = i / (float)timeSamples;
            int t = (int)MathF.Round(MathHelper.Lerp(start, end, a));
            ShieldHitObb obb = EvaluateShieldHitObbForDamage(hand, t);
            if (IntersectsShieldHitObbAabb(obb, target.position, target.Size))
            {
                hit = true;
                break;
            }
        }

        if (!hit)
            return false;

        int dir = target.Center.X < NPC.Center.X ? -1 : 1;
        float mult = _slashDamageMultiplierCurrent > 1f ? _slashDamageMultiplierCurrent : 1f;
        int damage = Math.Max(1, (int)MathF.Round(NPC.damage * mult));
        target.Hurt(PlayerDeathReason.ByNPC(NPC.whoAmI), damage, dir);
        return true;
    }
}
