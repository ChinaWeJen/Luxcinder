using System;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.LightEclipseEye
{
    public partial class LightEclipseEye
    {
        private PhysicsSteering2D flight;
        private PhysicsPose2D bodyPose;
        private Vector2 dashEntryVelocity;
        private float facingTarget;
        private float poseStretch;
        private bool lockPoseRotation;
        private int recoilLaserIdentity = -1;
        private Vector2[] trailPositions;
        private float[] trailRotations;
        private Vector2[] trailScales;
        private int trailCount;

        private void ResetMotion()
        {
            flight = new PhysicsSteering2D();
            bodyPose = new PhysicsPose2D(maximumOffset: 5f, maximumStretch: 0.10f);
            bodyPose.Reset(NPC.rotation, NPC.velocity);
            facingTarget = NPC.rotation;
            trailPositions = new Vector2[6];
            trailRotations = new float[6];
            trailScales = new Vector2[6];
            trailCount = 0;
            recoilLaserIdentity = -1;
        }

        private void PrepareMotion()
        {
            if (flight == null || bodyPose == null)
                ResetMotion();
            facingTarget = NPC.rotation;
            poseStretch = 0f;
            lockPoseRotation = false;
        }

        private void SteerVelocity(Vector2 desiredVelocity, float referenceSpeed, float response)
        {
            float maximumAcceleration = Math.Max(0.6f, referenceSpeed * response * 1.8f);
            NPC.velocity = flight.UpdateVelocity(NPC.velocity, desiredVelocity, response,
                maximumAcceleration, maximumJerk: 0.14f);
        }

        private void BrakeMotion(float response)
            => SteerVelocity(Vector2.Zero, 14f, response);

        private void BeginMotionPath()
        {
            // Capture the actual post-windup pose, not the position before braking began.
            attackStart = NPC.Center;
            dashEntryVelocity = NPC.velocity;
            flight.Reset();
            NPC.netUpdate = true;
        }

        private void FollowMotionPath(float elapsedTicks, float duration)
        {
            var path = new PhysicsPath2D(attackStart, attackTarget, dashEntryVelocity, Vector2.Zero, duration);
            // Terraria advances the body once after AI. Aim at the next path sample without writing Center.
            Vector2 expected = path.GetPosition(elapsedTicks);
            Vector2 next = path.GetPosition(elapsedTicks + 1f);
            Vector2 correction = PhysicsMotion2D.ClampMagnitude(expected - NPC.Center, 3f);
            NPC.velocity = next - expected + correction;
            poseStretch = 0.075f;
            Vector2 direction = attackTarget - attackStart;
            if (direction.LengthSquared() > 1f)
                facingTarget = direction.ToRotation();
        }

        private void FaceMotionTarget()
        {
            Vector2 direction = attackTarget - NPC.Center;
            if (direction.LengthSquared() > 1f)
                facingTarget = direction.ToRotation();
        }

        private void TriggerAttackRecoil(float strength)
        {
            if (bodyPose == null || Main.netMode == NetmodeID.Server)
                return;
            Vector2 direction = facingTarget.ToRotationVector2();
            bodyPose.AddImpulse(-direction * strength,
                attackDirection * strength * 0.008f, -strength * 0.018f);
        }

        private void UpdateMotionPose()
        {
            bodyPose.Update(facingTarget, NPC.velocity, poseStretch, lockRotation: lockPoseRotation);
            NPC.rotation = bodyPose.Rotation;
            if (Main.netMode == NetmodeID.Server)
                return;

            // A network teleport must not leave a trail stretching across the arena.
            if (trailCount > 0 && Vector2.DistanceSquared(trailPositions[0], NPC.Center) > 600f * 600f)
                trailCount = 0;
            for (int i = Math.Min(trailCount, trailPositions.Length - 1); i > 0; i--)
            {
                trailPositions[i] = trailPositions[i - 1];
                trailRotations[i] = trailRotations[i - 1];
                trailScales[i] = trailScales[i - 1];
            }
            trailPositions[0] = NPC.Center + bodyPose.Offset;
            trailRotations[0] = NPC.rotation;
            trailScales[0] = bodyPose.Scale;
            trailCount = Math.Min(trailCount + 1, trailPositions.Length);
        }

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            Texture2D texture = TextureAssets.Npc[Type].Value;
            Rectangle frame = NPC.frame;
            Vector2 origin = frame.Size() * 0.5f;
            Vector2 scale = (bodyPose?.Scale ?? Vector2.One) * NPC.scale;
            Vector2 position = NPC.Center + (bodyPose?.Offset ?? Vector2.Zero) - screenPos;
            Color color = NPC.GetAlpha(drawColor);

            if (trailCount > 1 && NPC.velocity.LengthSquared() > 14f * 14f)
            {
                for (int i = trailCount - 1; i > 0; i--)
                {
                    float opacity = (1f - i / (float)trailCount) * 0.20f;
                    Main.EntitySpriteDraw(texture, trailPositions[i] - screenPos, frame, color * opacity,
                        trailRotations[i], origin, trailScales[i] * NPC.scale, SpriteEffects.None);
                }
            }
            Main.EntitySpriteDraw(texture, position, frame, color, NPC.rotation, origin, scale, SpriteEffects.None);
            return false;
        }
    }
}
