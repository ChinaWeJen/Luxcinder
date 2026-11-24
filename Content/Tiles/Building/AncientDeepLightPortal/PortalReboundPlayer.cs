#nullable enable
using System;
using System.IO;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

public sealed class PortalReboundPlayer : ModPlayer
{
    private uint _session;
    private ulong _startTick;
    private int _initialAge;
    private bool _active, _launched, _sweepReady, _driveFlight;
    private bool _needsRetreat;
    private Vector2 _start, _previous, _flightVelocity;
    private bool _posed;
    private float _oldRotation;
    private Vector2 _oldOrigin;
    internal Point Portal { get; private set; }
    internal Vector2 Anchor { get; private set; }
    internal Vector2 Contact { get; private set; }
    internal int Age => _initialAge + (int)(Main.GameUpdateCount - _startTick);
    internal int ReleaseAge => Age - PortalReboundRules.HoldTicks;
    internal bool Active => _active;
    internal bool Holding => _active && !_launched;
    internal bool Visible => _active && Age < PortalReboundRules.HoldTicks + PortalReboundRules.VisualTicks;

    public override void OnEnterWorld() { Cancel(); _session = 0; _sweepReady = false; _needsRetreat = false; }
    public override void UpdateDead() { Cancel(); _sweepReady = false; _needsRetreat = false; }

    internal bool CanCatchAt(Point portal) => !_active && (!_needsRetreat || Portal != portal);

    internal void Begin(uint session, Point portal, Vector2 start, Vector2 anchor, Vector2 contact, int age)
    {
        if (session <= _session) return;
        RestorePose();
        _session = session; Portal = portal; _start = start; Anchor = anchor; Contact = contact;
        _initialAge = age; _startTick = Main.GameUpdateCount; _active = true;
        _needsRetreat = true;
        // A late-join snapshot displays the remaining wave without relaunching a player.
        _launched = age >= PortalReboundRules.HoldTicks;
        _driveFlight = false;
        if (!Main.dedServ && !_launched)
            SoundEngine.PlaySound(SoundID.Item8 with { Volume = .40f, Pitch = -.55f }, contact);
    }
    private void Cancel()
    {
        _active = false;
        RestorePose();
    }
    private void RestorePose()
    {
        if (!_posed) return;
        Player.fullRotation = _oldRotation; Player.fullRotationOrigin = _oldOrigin; _posed = false;
    }
    public override void SetControls()
    {
        if (!Holding && !(_active && ReleaseAge is >= 0 and < 10)) return;
        Player.controlLeft = Player.controlRight = Player.controlUp = Player.controlDown =
            Player.controlJump = Player.controlHook = Player.controlMount = false;
        Player.controlUseItem = Player.controlUseTile = false;
    }
    public override void PreUpdateMovement()
    {
        if (!_sweepReady) _previous = Player.Center;
        if (!_active) return;
        if (Player.dead || !Player.active || !PortalReboundSystem.IsOpen(Portal) ||
            Vector2.DistanceSquared(Player.Center, Anchor) > 2200f * 2200f ||
            (Holding && Vector2.DistanceSquared(Player.Center, Anchor) > 160f * 160f))
        {
            Cancel();
            if (Main.netMode == NetmodeID.Server) Send(2);
            return;
        }
        Player.noFallDmg = true;
        Player.fallStart = (int)(Player.position.Y / 16f);
        if (Holding)
        {
            Player.velocity = Vector2.Zero;
            if (Age >= PortalReboundRules.HoldTicks)
            {
                Launch();
                if (Main.netMode == NetmodeID.Server) Send(1);
            }
        }
        else if (_driveFlight && ReleaseAge < PortalReboundRules.DrivenFlightTicks)
        {
            Player.velocity = _flightVelocity;
            _flightVelocity.X *= .995f;
            _flightVelocity.Y += .34f;
        }
    }
    private void Launch()
    {
        if (_launched || !_active) return;
        _launched = true;
        _driveFlight = true;
        Player.Center = Anchor;
        _flightVelocity = new Vector2(PortalReboundRules.LaunchX, PortalReboundRules.LaunchY);
        Player.velocity = _flightVelocity;
        Player.fallStart = (int)(Player.position.Y / 16f);
        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = .65f, Pitch = .22f }, Contact);
    }
    public override void PostUpdate()
    {
        if (_needsRetreat && !Holding && Player.Center.X <= Anchor.X - PortalReboundRules.RearmDistance)
            _needsRetreat = false;

        if (!_active)
        {
            if (_sweepReady) PortalReboundSystem.TryCatch(this, _previous);
            _sweepReady = true;
            _previous = Player.Center;
            return;
        }
        if (!Main.dedServ && Visible)
        {
            float light = Holding ? PortalReboundRules.Charge(Age) * .35f :
                MathF.Pow(Math.Max(0f, 1f - ReleaseAge / 38f), 2f) * 1.2f;
            Lighting.AddLight(Contact, new Vector3(.40f, .10f, .67f) * light);
        }
        if (Holding)
        {
            Vector2 destination = Anchor;
            destination.X += MathF.Sin(Age * 1.7f) * PortalReboundRules.Charge(Age) * 1.1f;
            if (!ClearPath(Player.Center, destination, Player.width, Player.height))
            {
                Cancel(); if (Main.netMode == NetmodeID.Server) Send(2); return;
            }
            Player.Center = destination; Player.velocity = Vector2.Zero;
        }
        if (Holding || ReleaseAge < 26)
        {
            if (!_posed) { _oldRotation = Player.fullRotation; _oldOrigin = Player.fullRotationOrigin; _posed = true; }
            Player.fullRotationOrigin = Player.Size * .5f;
            Player.fullRotation = Holding ? MathF.Sin(Age * .65f) * .07f * PortalReboundRules.Charge(Age) :
                MathF.Sin(ReleaseAge * .16f) * .48f * (1f - ReleaseAge / 26f);
        }
        else RestorePose();
        if (_launched && (ReleaseAge >= PortalReboundRules.FallProtectionTicks ||
            (ReleaseAge > PortalReboundRules.VisualTicks && Player.velocity.Y == 0f))) Cancel();
        _previous = Player.Center;
    }
    internal static bool ClearPath(Vector2 from, Vector2 to, int width, int height)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(from, to) / 4f));
        for (int i = 0; i <= steps; i++)
            if (Collision.SolidCollision(Vector2.Lerp(from, to, i / (float)steps) - new Vector2(width, height) * .5f,
                width, height)) return false;
        return true;
    }
    internal void Send(byte kind, int toWho = -1)
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = Mod.GetPacket(); packet.Write((byte)LuxPacketId.Portal_Rebound);
        packet.Write(kind); packet.Write((byte)Player.whoAmI); packet.Write(_session);
        packet.Write((short)Portal.X); packet.Write((short)Portal.Y);
        packet.Write((ushort)Math.Clamp(Age, 0, 1000));
        packet.Write(_start.X); packet.Write(_start.Y); packet.Write(Anchor.X); packet.Write(Anchor.Y);
        packet.Write(Contact.X); packet.Write(Contact.Y);
        packet.Send(toWho);
    }
    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (_active) Send(0, toWho);
    }
    internal static void Receive(BinaryReader reader)
    {
        byte kind = reader.ReadByte(); int victim = reader.ReadByte(); uint session = reader.ReadUInt32();
        Point portal = new(reader.ReadInt16(), reader.ReadInt16()); int age = reader.ReadUInt16();
        Vector2 start = new(reader.ReadSingle(), reader.ReadSingle()), anchor = new(reader.ReadSingle(), reader.ReadSingle());
        Vector2 contact = new(reader.ReadSingle(), reader.ReadSingle());
        if (Main.netMode != NetmodeID.MultiplayerClient || (uint)victim >= Main.maxPlayers || kind > 2 ||
            age > 1000 || !Finite(start) || !Finite(anchor) || !Finite(contact) ||
            Vector2.DistanceSquared(start, anchor) > 160f * 160f || Vector2.DistanceSquared(contact, anchor) > 160f * 160f ||
            portal.X < 0 || portal.Y < 0 || portal.X >= Main.maxTilesX || portal.Y >= Main.maxTilesY) return;
        Player player = Main.player[victim];
        if (!player.active) return;
        PortalReboundPlayer state = player.GetModPlayer<PortalReboundPlayer>();
        if (kind == 0) state.Begin(session, portal, start, anchor, contact, age);
        else if (state._session == session)
        {
            if (kind == 2) state.Cancel();
            else if (state._active && !state._launched)
            {
                state._initialAge = Math.Max(age, PortalReboundRules.HoldTicks);
                state._startTick = Main.GameUpdateCount;
                state.Launch();
            }
        }
    }
    private static bool Finite(Vector2 value) => float.IsFinite(value.X) && float.IsFinite(value.Y);
}
