using System;
using System.IO;
using Luxcinder.Content.NPCs.Core.BossPhysics;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight;

public sealed partial class GoddessDimLight
{
    private PhysicsSteering2D motion;
    private PhysicsPose2D bodyPose;
    private float hoverClock;
    private int slashSpriteDirection;
    private int previousPoseState = -1;

    private void PrepareMotion()
    {
        if (motion == null)
            motion = new PhysicsSteering2D();
        if (bodyPose == null)
        {
            // This is a humanoid carrying a rigid blade: no whole-body squash/stretch.
            bodyPose = new PhysicsPose2D(0.035f, 0.85f, maximumOffset: 2.5f, maximumStretch: 0f);
            bodyPose.Reset(NPC.rotation, NPC.velocity);
        }
        hoverClock++;
    }

    private void MoveSmoothly(Vector2 destination, Vector2 targetVelocity, in BossFlightProfile profile)
    {
        Vector2 offset = destination + targetVelocity * profile.TargetLeadTicks - NPC.Center;
        float distance = offset.Length();
        float arrival = MathHelper.Clamp(distance / profile.ArrivalRadius, 0f, 1f);
        arrival = arrival * arrival * (3f - 2f * arrival);
        Vector2 desired = offset.SafeNormalize(Vector2.Zero) * (profile.MaxSpeed * arrival);
        bool reversing = Vector2.Dot(NPC.velocity, desired) < 0f;
        float acceleration = reversing ? profile.TurningAcceleration
            : desired.LengthSquared() < NPC.velocity.LengthSquared() ? profile.Braking : profile.Acceleration;
        NPC.velocity = motion.UpdateVelocity(NPC.velocity, desired, 0.12f, acceleration,
            maximumJerk: IsFrostMoonSlashWindup ? 0.18f : 0.12f);
    }

    private void UpdateBodyPose()
    {
        float facing = NPC.spriteDirection == 1 ? -1f : 1f;
        float bank = MathHelper.Clamp(NPC.velocity.X * 0.006f, -0.10f, 0.10f);
        float lean = bank;
        if (IsFrostMoonSlashWindup)
            lean = -facing * 0.22f * SmoothProgress(StateTimer / FrostMoonSlashWindupDuration) + bank * 0.3f;
        else if (IsFrostMoonSlashDash)
            lean = facing * MathHelper.Lerp(-0.22f, 0.34f, SmoothProgress(StateTimer / FrostMoonSlashDashDuration));
        else if (IsFrostMoonSlashRecover)
            lean = facing * 0.34f * MathF.Exp(-StateTimer / 18f) + bank * 0.4f;

        if (previousPoseState != (int)State)
        {
            if (IsFrostMoonSlashDash)
                bodyPose.AddImpulse(-LockedSlashAngle.ToRotationVector2() * 0.65f, facing * 0.018f);
            else if (IsFrostMoonSlashRecover)
                bodyPose.AddImpulse(-LockedSlashAngle.ToRotationVector2() * 0.45f, -facing * 0.012f);
            previousPoseState = (int)State;
        }
        bodyPose.Update(lean, NPC.velocity, bankWeight: 0.25f);
        NPC.rotation = bodyPose.Rotation;
    }

    // Points are measured relative to the center of the existing 192 x 178 sprite.
    // Drawing, weapon effects and weapon collision all consume the same rigid transform.
    internal void GetBladeSegment(out Vector2 hand, out Vector2 tip)
    {
        float facing = NPC.spriteDirection == 1 ? -1f : 1f;
        Vector2 center = NPC.Center + (bodyPose?.Offset ?? Vector2.Zero);
        hand = center + (new Vector2(-8f * facing, -4f) * NPC.scale).RotatedBy(NPC.rotation);
        tip = center + (new Vector2(91f * facing, 85f) * NPC.scale).RotatedBy(NPC.rotation);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture = TextureAssets.Npc[Type].Value;
        Rectangle frame = NPC.frame.Width > 0 && NPC.frame.Height > 0
            ? NPC.frame : new Rectangle(0, 0, texture.Width, texture.Height);
        Vector2 position = NPC.Center + (bodyPose?.Offset ?? Vector2.Zero) - screenPos;
        SpriteEffects effects = NPC.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Main.EntitySpriteDraw(texture, position, frame, NPC.GetAlpha(drawColor), NPC.rotation,
            frame.Size() * 0.5f, NPC.scale, effects);
        return false;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.WriteVector2(motion?.Acceleration ?? Vector2.Zero);
        writer.Write(hoverClock);
        writer.Write((sbyte)slashSpriteDirection);
        writer.Write(previousPoseState);
        writer.Write(bodyPose != null);
        bodyPose?.WriteSnapshot(writer);
        writer.Write((byte)encounterPhase);
        writer.Write((byte)retreatedCombatant);
        writer.Write(encounterWormIndex);
        writer.Write(encounterWormSpawnAttempted);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        motion ??= new PhysicsSteering2D();
        motion.Reset(reader.ReadVector2());
        hoverClock = reader.ReadSingle();
        slashSpriteDirection = reader.ReadSByte();
        previousPoseState = reader.ReadInt32();
        if (reader.ReadBoolean())
        {
            bodyPose ??= new PhysicsPose2D(0.035f, 0.85f, maximumOffset: 2.5f, maximumStretch: 0f);
            bodyPose.ReadSnapshot(reader);
        }
        encounterPhase = (EncounterPhase)reader.ReadByte();
        retreatedCombatant = (EncounterCombatant)reader.ReadByte();
        encounterWormIndex = reader.ReadInt32();
        encounterWormSpawnAttempted = reader.ReadBoolean();
    }

    private static float SmoothProgress(float progress)
    {
        float t = MathHelper.Clamp(progress, 0f, 1f);
        return t * t * t * (10f - 15f * t + 6f * t * t);
    }
}
