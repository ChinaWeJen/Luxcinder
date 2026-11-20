using System.IO;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot;

public sealed partial class SolarChariot
{
    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_motionClock);
        writer.Write(_ramLocked);
        writer.Write(_ramAimPoint.X);
        writer.Write(_ramAimPoint.Y);
        _flight.WriteSnapshot(writer);
        writer.Write(_initialized);
        writer.Write(_introStartX);
        writer.Write(_introStartY);
        writer.Write(_introTargetX);
        writer.Write(_introTargetY);
        writer.Write(_approachSide);
        writer.Write(_hoverSide);
        writer.Write(_ramDirectionX);
        writer.Write(_ramDirectionY);
        writer.Write((byte)Math.Clamp(_phase, 1, 3));
        writer.Write((byte)Math.Clamp(_escortPhaseSpawned, 0, 3));
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _motionClock = reader.ReadSingle();
        _ramLocked = reader.ReadBoolean();
        _ramAimPoint = new(reader.ReadSingle(), reader.ReadSingle());
        _flight.ReadSnapshot(reader);
        _contactStart = NPC.Center;
        _contactEnabled = false;
        _initialized = reader.ReadBoolean();
        _introStartX = reader.ReadSingle();
        _introStartY = reader.ReadSingle();
        _introTargetX = reader.ReadSingle();
        _introTargetY = reader.ReadSingle();
        _approachSide = reader.ReadSingle() < 0f ? -1f : 1f;
        _hoverSide = reader.ReadSingle() < 0f ? -1f : 1f;
        _ramDirectionX = reader.ReadSingle();
        _ramDirectionY = reader.ReadSingle();
        _phase = Math.Clamp((int)reader.ReadByte(), 1, 3);
        _escortPhaseSpawned = Math.Clamp((int)reader.ReadByte(), 0, 3);
        if (State != ChariotState.Arrival || (!_presentationInitialized && StateTimer >= ArrivalImpactTick))
            _arrivalImpactPlayed = true;
    }
}
