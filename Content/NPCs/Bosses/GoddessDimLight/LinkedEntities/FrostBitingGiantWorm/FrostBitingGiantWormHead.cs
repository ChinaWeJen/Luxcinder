using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.LinkedEntities;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

[AutoloadBossHead]
internal sealed class FrostBitingGiantWormHead : BaseWormHead<FrostBitingGiantWormBody, FrostBitingGiantWormTail>
{
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FrostBitingGiantWorm;

    public override string Texture =>
        "Luxcinder/Content/NPCs/Bosses/GoddessDimLight/LinkedEntities/FrostBitingGiantWorm/FrostBitingGiantWormHead";

    public static int Life => Main.masterMode ? 6000 : Main.expertMode ? 6000 : 8000;

    private const int Damage = 36;
    private const int Defense = 5;
    private const int BodySegmentCountValue = 24;

    private const int BurrowDuration = 180;
    private const float BurrowDepth = 360f;
    private const float BurrowHorizontalRadius = 320f;
    private const float BurrowSpeed = 12f;
    private const float BurrowSteering = 0.065f;

    private const float CornerOffsetX = 700f;
    private const float CornerOffsetY = 380f;
    private const float PositioningSpeed = 18f;
    private const float PositioningSteering = 0.12f;
    private const float PositioningArrivalDistance = 56f;
    private const int PositioningTimeout = 180;

    private const int SpikeWindupDuration = 20;
    private const int SpikeWindupTimeout = 90;
    private const float SpikeChargeSpeed = 32f;
    private const int SpikeChargeTimeout = 90;

    private const int DiveDuration = 70;
    private const float DiveForwardDistance = 360f;
    private const float DiveHorizontalOffset = 280f;
    private const float DiveDepth = 440f;
    private const int DeathDuration = 180;

    private enum AttackState : byte
    {
        Burrowing,
        SpikePositioning,
        SpikeWindup,
        SpikeCharging,
        SpikeDiving,
        Dying,
    }

    private AttackState _state = AttackState.Burrowing;
    private int _stateTimer;
    private int _attackSide = 1;
    private bool _segmentsSpawned;
    private Vector2 _chargeAnchor;
    private Vector2 _chargeEnd;
    private Vector2 _diveStart;
    private Vector2 _diveControl;
    private Vector2 _diveEnd;

    internal bool IsDying => _state == AttackState.Dying;
    internal bool CanSegmentsHitPlayer => _state == AttackState.SpikeCharging;

    protected override bool IsAuthority => Main.netMode != NetmodeID.MultiplayerClient;

    public override void SetDefaults()
    {
        NPC.aiStyle = -1;
        NPC.width = 16;
        NPC.height = 15;
        NPC.scale = 1f;
        NPC.lifeMax = Life;
        NPC.defense = Defense;
        NPC.damage = Damage;
        NPC.knockBackResist = 0f;
        NPC.lavaImmune = true;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.npcSlots = 6f;
        NPC.boss = true;
        NPC.netAlways = true;
        NPC.DeathSound = SoundID.NPCDeath7;
        NPC.value = Item.buyPrice(gold: 4, silver: 50);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)_state);
        writer.Write(_stateTimer);
        writer.Write((sbyte)_attackSide);
        writer.Write(_segmentsSpawned);
        WriteVector2(writer, _chargeAnchor);
        WriteVector2(writer, _chargeEnd);
        WriteVector2(writer, _diveStart);
        WriteVector2(writer, _diveControl);
        WriteVector2(writer, _diveEnd);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _state = (AttackState)reader.ReadByte();
        _stateTimer = reader.ReadInt32();
        _attackSide = reader.ReadSByte();
        _segmentsSpawned = reader.ReadBoolean();
        _chargeAnchor = ReadVector2(reader);
        _chargeEnd = ReadVector2(reader);
        _diveStart = ReadVector2(reader);
        _diveControl = ReadVector2(reader);
        _diveEnd = ReadVector2(reader);
    }

    public override void AI()
    {
        EnsureSegmentsSpawned();

        if (_state == AttackState.Dying)
        {
            _stateTimer++;
            UpdateDying();
            UpdateRotation();
            return;
        }

        if (!TryGetTarget(out Player target))
        {
            NPC.velocity = Vector2.Lerp(NPC.velocity, Vector2.UnitY * 12f, 0.04f);
            NPC.timeLeft = Math.Min(NPC.timeLeft, 120);
            UpdateRotation();
            return;
        }

        NPC.timeLeft = 1800;
        _stateTimer++;

        switch (_state)
        {
            case AttackState.Burrowing:
                UpdateBurrowing(target);
                break;
            case AttackState.SpikePositioning:
                UpdateSpikePositioning(target);
                break;
            case AttackState.SpikeWindup:
                UpdateSpikeWindup();
                break;
            case AttackState.SpikeCharging:
                UpdateSpikeCharging(target);
                break;
            case AttackState.SpikeDiving:
                UpdateSpikeDiving();
                break;
        }

        UpdateRotation();
    }

    private void UpdateBurrowing(Player target)
    {
        float wave = MathF.Sin((_stateTimer + NPC.whoAmI * 13) * 0.035f);
        Vector2 destination = target.Center + new Vector2(wave * BurrowHorizontalRadius, BurrowDepth);
        SteerTowards(destination, BurrowSpeed, BurrowSteering);

        if (_stateTimer >= BurrowDuration && IsAuthority)
            BeginSpikePositioning(target);
    }

    private void BeginSpikePositioning(Player target)
    {
        _attackSide = Main.rand.NextBool() ? -1 : 1;
        _chargeAnchor = target.Center;
        SetState(AttackState.SpikePositioning);
    }

    private void UpdateSpikePositioning(Player target)
    {
        Vector2 destination = target.Center + new Vector2(_attackSide * CornerOffsetX, CornerOffsetY);
        SteerTowards(destination, PositioningSpeed, PositioningSteering);

        if ((Vector2.DistanceSquared(NPC.Center, destination) <= PositioningArrivalDistance * PositioningArrivalDistance ||
             _stateTimer >= PositioningTimeout) && IsAuthority)
        {
            _chargeAnchor = target.Center;
            SetState(AttackState.SpikeWindup);
        }
    }

    private void UpdateSpikeWindup()
    {
        Vector2 stagingPoint = _chargeAnchor + new Vector2(_attackSide * CornerOffsetX, CornerOffsetY);
        SteerTowards(stagingPoint, 8f, 0.16f);

        bool reachedStagingPoint = Vector2.DistanceSquared(NPC.Center, stagingPoint) <=
                                   PositioningArrivalDistance * PositioningArrivalDistance;
        if (_stateTimer >= SpikeWindupDuration &&
            (reachedStagingPoint || _stateTimer >= SpikeWindupTimeout) &&
            IsAuthority)
        {
            BeginSpikeCharge();
        }
    }

    private void BeginSpikeCharge()
    {
        Vector2 startOffset = NPC.Center - _chargeAnchor;
        _chargeEnd = _chargeAnchor - startOffset;
        NPC.velocity = (_chargeEnd - NPC.Center).SafeNormalize(-Vector2.UnitY) * SpikeChargeSpeed;
        SetState(AttackState.SpikeCharging);
    }

    private void UpdateSpikeCharging(Player target)
    {
        Vector2 toEnd = _chargeEnd - NPC.Center;
        float distance = toEnd.Length();

        if (distance <= SpikeChargeSpeed || _stateTimer >= SpikeChargeTimeout)
        {
            Vector2 forward = NPC.velocity.SafeNormalize(new Vector2(-_attackSide, -1f));
            NPC.Center = _chargeEnd;
            NPC.velocity = Vector2.Zero;

            if (IsAuthority)
                BeginSpikeDive(target, forward);
            return;
        }

        NPC.velocity = toEnd / distance * SpikeChargeSpeed;
    }

    private void BeginSpikeDive(Player target, Vector2 forward)
    {
        _diveStart = NPC.Center;
        _diveControl = _diveStart + forward * DiveForwardDistance;
        _diveEnd = target.Center + new Vector2(-_attackSide * DiveHorizontalOffset, DiveDepth);
        SetState(AttackState.SpikeDiving);
    }

    private void UpdateSpikeDiving()
    {
        float progress = MathHelper.Clamp(_stateTimer / (float)DiveDuration, 0f, 1f);
        Vector2 nextPosition = QuadraticBezier(_diveStart, _diveControl, _diveEnd, progress);
        NPC.velocity = nextPosition - NPC.Center;

        if (_stateTimer >= DiveDuration && IsAuthority)
            SetState(AttackState.Burrowing);
    }

    private void SteerTowards(Vector2 destination, float maximumSpeed, float steering)
    {
        Vector2 offset = destination - NPC.Center;
        float distance = offset.Length();
        if (distance <= 0.001f)
        {
            NPC.velocity *= 0.9f;
            return;
        }

        float speed = Math.Min(maximumSpeed, 2f + distance * 0.08f);
        Vector2 desiredVelocity = offset / distance * speed;
        NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, steering);
    }

    private void EnsureSegmentsSpawned()
    {
        if (_segmentsSpawned || !IsAuthority)
            return;

        NPC.realLife = NPC.whoAmI;
        int previous = NPC.whoAmI;

        for (int i = 0; i < BodySegmentCount; i++)
        {
            int segment = SpawnSegment(ModContent.NPCType<FrostBitingGiantWormBody>(), previous);
            if (segment < 0)
                break;
            previous = segment;
        }

        SpawnSegment(ModContent.NPCType<FrostBitingGiantWormTail>(), previous);
        _segmentsSpawned = true;
        NPC.netUpdate = true;
    }

    private int SpawnSegment(int type, int previous)
    {
        int segmentIndex = NPC.NewNPC(
            NPC.GetSource_FromAI(),
            (int)NPC.Center.X,
            (int)NPC.Center.Y,
            type,
            NPC.whoAmI);

        if (segmentIndex < 0 || segmentIndex >= Main.maxNPCs)
            return -1;

        NPC segment = Main.npc[segmentIndex];
        segment.ai[0] = NPC.whoAmI;
        segment.ai[1] = previous;
        segment.realLife = NPC.whoAmI;
        segment.target = NPC.target;
        segment.netUpdate = true;
        return segmentIndex;
    }

    private bool TryGetTarget(out Player target)
    {
        if (!NPC.HasValidTarget || Main.player[NPC.target].dead)
            NPC.TargetClosest(false);

        if (!NPC.HasValidTarget)
        {
            target = null;
            return false;
        }

        target = Main.player[NPC.target];
        return target != null && target.active && !target.dead;
    }

    private void SetState(AttackState state)
    {
        _state = state;
        _stateTimer = 0;
        NPC.netUpdate = true;
    }

    private void UpdateRotation()
    {
        if (NPC.velocity.LengthSquared() > 0.001f)
            NPC.rotation = NPC.velocity.ToRotation() + MathHelper.PiOver2;
    }

    private void UpdateDying()
    {
        NPC.dontTakeDamage = true;
        NPC.velocity = Vector2.Lerp(NPC.velocity, Vector2.UnitY * 6f, 0.025f);

        if (_stateTimer < DeathDuration)
            return;

        if (IsAuthority)
        {
            NPC.life = 0;
            NPC.checkDead();
        }
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        return _state == AttackState.SpikeCharging;
    }

    public override bool CheckDead()
    {
        if (_state == AttackState.Dying)
            return _stateTimer >= DeathDuration;

        _state = AttackState.Dying;
        _stateTimer = 0;
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        NPC.netUpdate = true;
        return false;
    }

    private static Vector2 QuadraticBezier(Vector2 start, Vector2 control, Vector2 end, float progress)
    {
        float inverse = 1f - progress;
        return inverse * inverse * start + 2f * inverse * progress * control + progress * progress * end;
    }

    private new static void WriteVector2(BinaryWriter writer, Vector2 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
    }

    private new static Vector2 ReadVector2(BinaryReader reader)
    {
        return new Vector2(reader.ReadSingle(), reader.ReadSingle());
    }

    protected override int BodySegmentCount => BodySegmentCountValue;
    protected override int BodyType => ModContent.NPCType<FrostBitingGiantWormBody>();
    protected override int TailType => ModContent.NPCType<FrostBitingGiantWormTail>();
}
