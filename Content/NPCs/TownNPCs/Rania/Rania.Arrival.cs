#nullable enable
using System;
using System.IO;
using Luxcinder.Content.Effects;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania;

public partial class Rania
{
    internal const float PortalEjectionStartScale = 0.90f;
    internal const float PortalEjectionStartRotation = -0.31415927f;
    internal static readonly Vector2 PortalEjectionVelocity = new(-9.2f, -8.4f);

    private RaniaArrivalPhase _arrivalPhase;
    private int _arrivalPhaseTicks;
    private bool _holdingAfterArrival;
    private bool _arrivalImpactPlayed;
    private int _landingStartTick = -1;
    private int _landingDuration;
    private float _landingStartRotation;

    private float ArrivalGroundBlend => _arrivalPhase != RaniaArrivalPhase.Airborne ? 1f
        : _landingStartTick < 0 ? 0f
        : RaniaArrivalTimeline.LandingProgress(_arrivalPhaseTicks - _landingStartTick, _landingDuration);

    // Includes the entire recovery so town movement and interaction cannot interrupt it.
    internal bool IsPortalEjectionActive => RaniaArrivalTimeline.IsActive(_arrivalPhase);
    internal bool IsHoldingAfterArrival => _holdingAfterArrival;
    internal void BeginPostArrivalHold() => _holdingAfterArrival = true;
    internal void EndPostArrivalHold() => _holdingAfterArrival = false;

    internal void BeginPortalEjection(Vector2 velocity)
    {
        _arrivalPhase = RaniaArrivalPhase.Airborne;
        _arrivalPhaseTicks = 0;
        _holdingAfterArrival = false;
        _arrivalImpactPlayed = false;
        _landingStartTick = -1;
        _landingDuration = 0;
        NPC.velocity = velocity;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.dontTakeDamage = true;
        NPC.scale = PortalEjectionStartScale;
        NPC.rotation = PortalEjectionStartRotation;
        NPC.direction = -1;
        NPC.spriteDirection = 1;
        NPC.netUpdate = true;
    }

    public override bool PreAI()
    {
        if (!IsPortalEjectionActive) return true;
        _arrivalPhaseTicks++;
        NPC.noGravity = true;
        NPC.dontTakeDamage = true;
        NPC.direction = -1;
        NPC.spriteDirection = 1;

        if (_arrivalPhase == RaniaArrivalPhase.Airborne)
        {
            NPC.noTileCollide = _arrivalPhaseTicks <= 14;
            NPC.scale = MathHelper.Lerp(PortalEjectionStartScale, 1f, Math.Clamp(_arrivalPhaseTicks / 18f, 0f, 1f));
            NPC.velocity.Y = Math.Min(12.5f, NPC.velocity.Y + 0.34f);
            NPC.rotation = RaniaArrivalTimeline.AirborneRotation(_arrivalPhaseTicks);
            if (Main.netMode != NetmodeID.MultiplayerClient && _landingStartTick < 0 &&
                _arrivalPhaseTicks > 20 && NPC.velocity.Y > 0f)
            {
                int contactTicks = PredictArrivalGroundContact();
                if (contactTicks > 0)
                {
                    _landingStartTick = _arrivalPhaseTicks;
                    _landingDuration = contactTicks;
                    _landingStartRotation = NPC.rotation;
                    NPC.netUpdate = true;
                }
            }
            if (_landingStartTick >= 0)
                NPC.rotation = RaniaArrivalTimeline.LandingRotation(_landingStartRotation,
                    _arrivalPhaseTicks - _landingStartTick, _landingDuration);
            bool grounded = _arrivalPhaseTicks > 20 && NPC.velocity.Y >= 0f &&
                (NPC.collideY || Collision.SolidCollision(new Vector2(NPC.position.X, NPC.Bottom.Y), NPC.width, 4));
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                if (grounded) SetArrivalPhase(RaniaArrivalPhase.Impact);
                else if (_arrivalPhaseTicks >= RaniaArrivalTimeline.FlightTimeout)
                    SetArrivalPhase(RaniaArrivalPhase.Finished); // No fake impact while still falling.
            }
        }
        else
        {
            NPC.noTileCollide = false;
            NPC.scale = 1f;
            NPC.velocity = new Vector2(0f, 0.1f); // Keep normal floor/platform collision active.
            NPC.rotation = RaniaArrivalTimeline.GroundRotation(_arrivalPhase, _arrivalPhaseTicks);
            if (Main.netMode != NetmodeID.MultiplayerClient &&
                _arrivalPhaseTicks >= RaniaArrivalTimeline.Duration(_arrivalPhase))
                SetArrivalPhase(RaniaArrivalTimeline.Next(_arrivalPhase));
        }
        TryPlayArrivalImpact();
        return false;
    }

    private int PredictArrivalGroundContact()
    {
        Vector2 position = NPC.position;
        Vector2 velocity = NPC.velocity;
        for (int tick = 1; tick <= RaniaArrivalTimeline.LandingLookaheadTicks; tick++)
        {
            Vector2 allowed = Collision.TileCollision(position, velocity, NPC.width, NPC.height);
            if (velocity.Y > 0f && allowed.Y < velocity.Y) return tick;
            position += allowed;
            velocity.X = allowed.X;
            velocity.Y = Math.Min(12.5f, velocity.Y + 0.34f);
        }
        return -1;
    }

    private void SetArrivalPhase(RaniaArrivalPhase phase)
    {
        _arrivalPhase = phase;
        _arrivalPhaseTicks = 0;
        if (phase == RaniaArrivalPhase.Impact)
        {
            NPC.velocity = Vector2.Zero;
            NPC.noTileCollide = false;
            NPC.scale = 1f;
            NPC.rotation = RaniaArrivalTimeline.LyingRotation;
        }
        else if (phase == RaniaArrivalPhase.Finished)
        {
            NPC.noGravity = false;
            NPC.noTileCollide = false;
            NPC.dontTakeDamage = false;
            NPC.scale = 1f;
            NPC.rotation = 0f;
            BeginPostArrivalHold();
        }
        NPC.netUpdate = true;
    }

    private void TryPlayArrivalImpact()
    {
        if (Main.dedServ || _arrivalImpactPlayed || _arrivalPhase != RaniaArrivalPhase.Impact) return;
        _arrivalImpactPlayed = true;
        ScreenShakeSystem.ShakeAt(NPC.Bottom, 5.8f, 1050f);
        SoundEngine.PlaySound(SoundID.Item10 with { Volume = 0.65f, Pitch = -0.25f }, NPC.Bottom);
        for (int i = 0; i < 16; i++)
        {
            Dust dust = Dust.NewDustPerfect(NPC.Bottom + new Vector2(Main.rand.NextFloat(-25f, 25f), -2f),
                DustID.Dirt, new Vector2(Main.rand.NextFloat(-3.2f, 3.2f), Main.rand.NextFloat(-2f, -0.5f)), 100);
            dust.scale = Main.rand.NextFloat(0.8f, 1.3f);
        }
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)_arrivalPhase);
        writer.Write((ushort)Math.Clamp(_arrivalPhaseTicks, 0, ushort.MaxValue));
        writer.Write(_holdingAfterArrival);
        writer.Write((short)_landingStartTick);
        writer.Write((byte)_landingDuration);
        writer.Write(_landingStartRotation);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        var phase = (RaniaArrivalPhase)reader.ReadByte();
        if (_arrivalPhase != RaniaArrivalPhase.Airborne && phase == RaniaArrivalPhase.Airborne)
            _arrivalImpactPlayed = false;
        _arrivalPhase = phase <= RaniaArrivalPhase.Finished ? phase : RaniaArrivalPhase.None;
        _arrivalPhaseTicks = reader.ReadUInt16();
        _holdingAfterArrival = reader.ReadBoolean();
        _landingStartTick = reader.ReadInt16();
        _landingDuration = reader.ReadByte();
        _landingStartRotation = reader.ReadSingle();
        if (!IsPortalEjectionActive)
        {
            NPC.noGravity = false;
            NPC.noTileCollide = false;
            NPC.dontTakeDamage = false;
            NPC.rotation = 0f;
            NPC.scale = 1f;
        }
        TryPlayArrivalImpact();
    }
}
