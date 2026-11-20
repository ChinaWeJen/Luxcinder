using System.IO;
using Microsoft.Xna.Framework;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.NPCs.Bosses.LightEclipseEye
{
    public partial class LightEclipseEye
    {
        public override void SendExtraAI(BinaryWriter writer)
        {
            writer.Write(initialized);
            writer.Write((byte)state);
            writer.Write((byte)phase);
            writer.Write((byte)attack);
            writer.Write(stateTimer);
            writer.Write(attackTimer);
            writer.Write(attackSequence);
            writer.Write(laserProjectileId);
            writer.Write(attackDirection);
            writer.WriteVector2(attackStart);
            writer.WriteVector2(attackTarget);
            writer.WriteVector2(dashEntryVelocity);
            writer.WriteVector2(flight?.Acceleration ?? Vector2.Zero);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            bool wasInitialized = initialized;
            initialized = reader.ReadBoolean();
            state = (EncounterState)reader.ReadByte();
            phase = (EclipsePhase)reader.ReadByte();
            attack = (AttackType)reader.ReadByte();
            stateTimer = reader.ReadInt32();
            attackTimer = reader.ReadInt32();
            attackSequence = reader.ReadInt32();
            laserProjectileId = reader.ReadInt32();
            attackDirection = reader.ReadSingle();
            attackStart = reader.ReadVector2();
            attackTarget = reader.ReadVector2();
            dashEntryVelocity = reader.ReadVector2();
            Vector2 acceleration = reader.ReadVector2();
            if (!wasInitialized || flight == null || bodyPose == null)
                ResetMotion();
            flight.Reset(acceleration);
        }
    }
}
