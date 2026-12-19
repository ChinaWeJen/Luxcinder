using System.IO;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

internal sealed partial class FrostBitingGiantWormHead
{
    public override void SendExtraAI(BinaryWriter writer)
    {
        EnsureMotion();
        writer.Write((byte)_state);
        writer.Write(_stateTimer);
        writer.Write((sbyte)_attackSide);
        writer.Write(_segmentsSpawned);
        writer.Write(_comboSequence);
        writer.Write(_passIndex);
        writer.Write(_openingAttackDone);
        writer.Write(_orbitDirection);
        WriteVector2(writer, _frostOrbitCenter);
        WriteVector2(writer, _skyPortalOut);
        WriteVector2(writer, _skyPortalIn);
        WriteVector2(writer, _skyChargeStart);
        WriteVector2(writer, _skyChargeAimTarget);
        WriteVector2(writer, _skyEntryDirection);
        writer.Write(_soloChargeCycles);
        writer.Write(_soloArcDivePending);
        WriteVector2(writer, _frostArcStart);
        WriteVector2(writer, _frostArcDivePoint);
        writer.Write(_frostArcLocked);
        writer.Write(_encounterRetreated);
        writer.Write(_skyZoneSpawned);
        writer.Write(_skyCorridorLength);
        writer.Write(_skyFlyStartTick);
        writer.Write(_profile.Tier);
        writer.Write(_aimLocked);
        writer.Write(_escaping);
        writer.Write(_headContact);
        writer.Write(_chargeLength);
        WriteVector2(writer, _stagingPoint);
        WriteVector2(writer, _chargeAnchor);
        WriteVector2(writer, _chargeOrigin);
        WriteVector2(writer, _chargeDirection);
        WriteVector2(writer, _windupStart);
        WriteVector2(writer, _windupEntryVelocity);
        WriteVector2(writer, _windupNormal);
        WriteVector2(writer, _diveStart);
        WriteVector2(writer, _diveEnd);
        WriteVector2(writer, _diveEntryVelocity);
        WriteVector2(writer, _diveExitVelocity);
        WriteVector2(writer, _contactStart);
        WriteVector2(writer, _steering.Acceleration);
        writer.Write(_turn.Heading);
        writer.Write(_turn.AngularVelocity);
        writer.Write(_swimClock);
        writer.Write(_tailDeflection);
        WriteVector2(writer, _tailSpring.Position);
        WriteVector2(writer, _tailSpring.Velocity);
        writer.Write(_lockedAimTicks);
        writer.Write(_chargeTravel);
        writer.Write(_surfaceY);
        WriteVector2(writer, _pathWave);
        WriteVector2(writer, _pathArch);
        _bodyTrail.WriteSnapshot(writer, maximumDistance: TrailCoverage);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _state = (AttackState)reader.ReadByte();
        _stateTimer = reader.ReadInt32();
        _attackSide = reader.ReadSByte();
        _segmentsSpawned = reader.ReadBoolean();
        _comboSequence = reader.ReadInt32();
        _passIndex = reader.ReadInt32();
        _openingAttackDone = reader.ReadBoolean();
        _orbitDirection = reader.ReadSByte();
        _frostOrbitCenter = ReadVector2(reader);
        _skyPortalOut = ReadVector2(reader);
        _skyPortalIn = ReadVector2(reader);
        _skyChargeStart = ReadVector2(reader);
        _skyChargeAimTarget = ReadVector2(reader);
        _skyEntryDirection = ReadVector2(reader);
        _soloChargeCycles = reader.ReadInt32();
        _soloArcDivePending = reader.ReadBoolean();
        _frostArcStart = ReadVector2(reader);
        _frostArcDivePoint = ReadVector2(reader);
        _frostArcLocked = reader.ReadBoolean();
        _encounterRetreated = reader.ReadBoolean();
        _skyZoneSpawned = reader.ReadInt32();
        _skyCorridorLength = reader.ReadSingle();
        _skyFlyStartTick = reader.ReadInt32();
        _profile = new FrostWormAttackProfile(reader.ReadByte());
        _aimLocked = reader.ReadBoolean();
        _escaping = reader.ReadBoolean();
        _headContact = reader.ReadBoolean();
        _chargeLength = reader.ReadSingle();
        _stagingPoint = ReadVector2(reader);
        _chargeAnchor = ReadVector2(reader);
        _chargeOrigin = ReadVector2(reader);
        _chargeDirection = ReadVector2(reader);
        _windupStart = ReadVector2(reader);
        _windupEntryVelocity = ReadVector2(reader);
        _windupNormal = ReadVector2(reader);
        _diveStart = ReadVector2(reader);
        _diveEnd = ReadVector2(reader);
        _diveEntryVelocity = ReadVector2(reader);
        _diveExitVelocity = ReadVector2(reader);
        _contactStart = ReadVector2(reader);
        EnsureMotion();
        _steering.Reset(ReadVector2(reader));
        _turn.Reset(reader.ReadSingle(), reader.ReadSingle());
        _swimClock = reader.ReadSingle();
        _tailDeflection = reader.ReadSingle();
        _tailSpring.Reset(ReadVector2(reader), ReadVector2(reader));
        _lockedAimTicks = reader.ReadInt32();
        _chargeTravel = reader.ReadSingle();
        _surfaceY = reader.ReadSingle();
        _pathWave = ReadVector2(reader);
        _pathArch = ReadVector2(reader);
        _bodyTrail.ReadSnapshot(reader);
        if (_state == AttackState.FrostArcDive)
            NPC.alpha = _stateTimer > FrostArcDiveFlightTicks ? 255 : 0;
        else if (_state != AttackState.FrostSkyStrike)
            NPC.alpha = 0;
    }

    private void EnsureSegmentsSpawned()
    {
        if (_segmentsSpawned || !IsAuthority) return;
        NPC.realLife = NPC.whoAmI;
        int previous = NPC.whoAmI;
        for (int i = 0; i < BodySegmentCount; i++)
        {
            int segment = SpawnSegment(BodyType, previous, i);
            if (segment < 0) break;
            previous = segment;
        }
        SpawnSegment(TailType, previous, BodySegmentCount);
        _segmentsSpawned = true;
        NPC.netUpdate = true;
    }

    protected override int SpawnSegment(int type, int previous, int segmentOrder)
    {
        int index = Terraria.NPC.NewNPC(NPC.GetSource_FromAI(), (int)NPC.Center.X, (int)NPC.Center.Y, type, NPC.whoAmI);
        if ((uint)index >= Main.maxNPCs) return -1;
        NPC segment = Main.npc[index];
        segment.ai[0] = NPC.whoAmI;
        segment.ai[1] = previous;
        segment.ai[2] = segmentOrder;
        segment.realLife = NPC.whoAmI;
        segment.target = NPC.target;
        segment.netUpdate = true;
        return index;
    }

    private void EnsureMotion()
    {
        _steering ??= new PhysicsSteering2D();
        if (_turn == null)
        {
            _turn = new PhysicsTurn2D();
            float heading = NPC.velocity.LengthSquared() > 0.001f
                ? NPC.velocity.ToRotation() : NPC.rotation - MathHelper.PiOver2;
            _turn.Reset(heading);
        }
        _tailSpring ??= new DampedSpring2D(0.026f, 0.72f, Vector2.Zero);
        if (_bodyTrail == null)
        {
            _bodyTrail = new PhysicsDistanceTrail2D(1024, minimumRecordDistance: 4f);
            _bodyTrail.Reset(NPC.Center, _turn.Heading.ToRotationVector2(), TrailCoverage);
        }
    }

    private void RecordBodyPath()
    {
        Vector2 next = NPC.Center + NPC.velocity;
        if (_state == AttackState.FrostArcDive && _stateTimer > FrostArcDiveFlightTicks)
        {
            // The head has drilled back underground and waits invisibly while the lightning
            // barrage finishes; keep the hidden chain straight below the dive point.
            _bodyTrail.Reset(next, -Vector2.UnitY, TrailCoverage);
            _contactStart = next;
            _headContact = false;
            return;
        }
        if (_state == AttackState.FrostSkyStrike
            && _skyFlyStartTick > 0
            && _stateTimer > CurrentSkyEntryEndTick
            && _stateTimer < CurrentSkyChargeStartTick)
        {
            // Hidden portal travel: keep the invisible chain pre-straightened along the portal ->
            // Destination line so body joints are aligned before the worm bursts out of the portal.
            Vector2 hiddenForward = (_skyChargeAimTarget - _skyChargeStart).SafeNormalize(-Vector2.UnitX);
            _bodyTrail.Reset(next, hiddenForward, TrailCoverage);
            _contactStart = next;
            _headContact = false;
            return;
        }
        if (Vector2.DistanceSquared(_bodyTrail.Sample(0f, out _), next) > 900f * 900f)
        {
            _bodyTrail.Reset(NPC.Center, NPC.velocity.SafeNormalize(Vector2.UnitY), TrailCoverage);
            _contactStart = NPC.Center;
            _headContact = false;
        }
        _bodyTrail.Record(next, _headContact && !IsDying && !_escaping);
    }

    internal Vector2 GetSegmentPosition(float distance, out Vector2 forward)
        => GetSegmentPosition(distance, out forward, out _);

    internal Vector2 GetSegmentPosition(float distance, out Vector2 forward, out bool dangerous)
    {
        EnsureMotion();
        // Spatial decimation may leave a short unrecorded edge; include it so the neck does not stretch.
        Vector2 newest = _bodyTrail.Sample(0f, out _);
        Vector2 pending = NPC.Center - newest;
        float pendingLength = pending.Length();
        if (pendingLength > 0.00001f && pendingLength < 4.001f)
        {
            if (distance <= pendingLength)
            {
                forward = pending / pendingLength;
                dangerous = _headContact && !IsDying && !_escaping;
                return NPC.Center - forward * distance;
            }
            distance -= pendingLength;
        }
        Vector2 position = _bodyTrail.Sample(distance, out forward, out dangerous);
        dangerous &= !IsDying && !_escaping;
        return position;
    }

    private new static void WriteVector2(BinaryWriter writer, Vector2 value) { writer.Write(value.X); writer.Write(value.Y); }
    private new static Vector2 ReadVector2(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle());
    protected override int BodySegmentCount => BodySegmentCountValue;
    protected override int BodyType => ModContent.NPCType<FrostBitingGiantWormBody>();
    protected override int TailType => ModContent.NPCType<FrostBitingGiantWormTail>();
}
