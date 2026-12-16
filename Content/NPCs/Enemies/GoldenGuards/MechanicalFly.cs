using System;
using System.IO;
using Luxcinder.Content.World.OlympusRange;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Enemies.GoldenGuards;

public sealed class MechanicalFly : ModNPC
{
    private const int Flank = 0, Telegraph = 1, Ram = 2, Brake = 3, Rejoin = 4;
    private const int AimLock = 15, LaunchTick = 27;
    private const float RamStartSpeed = 7.2f, RamTopSpeed = 12.4f;
    private ref float State => ref NPC.ai[0];
    private ref float Timer => ref NPC.ai[1];
    private ref float Aim => ref NPC.ai[2];
    private ref float TravelLeft => ref NPC.ai[3];

    private GoldenSquadOrder _order, _lastSentOrder;
    private GoldenSquadTactics _tactics;
    private Vector2 _rally;
    private int _side;
    private bool _ramInterrupted;
    private bool _contact;
    internal bool OccupiesAttack => State is Telegraph or Ram || State == Brake && Timer < 9f;

    public override void SetStaticDefaults() => Main.npcFrameCount[Type] = 1;

    public override void SetDefaults()
    {
        NPC.width = 24;
        NPC.height = 24;
        NPC.lifeMax = 42;
        NPC.damage = 16;
        NPC.defense = 4;
        NPC.HitSound = new SoundStyle("Luxcinder/Assets/Sounds/Enemies/GoldenGuards/MetalImpact");
        NPC.DeathSound = SoundID.Item14 with { Volume = .4f };
        NPC.value = 750f;
        NPC.npcSlots = .5f;
        NPC.knockBackResist = .3f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.buffImmune[BuffID.Confused] = true;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot) =>
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<Items.GoldenGuardsItems.NonferrousMetals>(), chanceDenominator: 2));

    internal void SetSquadOrder(GoldenSquadOrder order, GoldenSquadTactics tactics)
    {
        if (order.ChangedFrom(_lastSentOrder))
        {
            NPC.netUpdate = true;
            _lastSentOrder = order;
        }

        _order = order;
        _tactics = tactics;
    }

    internal bool ApproachingRam(Vector2 contact) =>
        State == Flank && Vector2.DistanceSquared(NPC.Center, contact) <= 310f * 310f;

    internal bool ReadyForRam(Player player) =>
        State == Flank && Timer >= (_order.Paired ? 30f : 70f) &&
        Vector2.DistanceSquared(NPC.Center, player.Center) is >= 77f * 77f and <= 250f * 250f &&
        GoldenGuardTargeting.CanSee(NPC, player) && TryAimAt(player, out _, out _);

    public override void AI()
    {
        bool authority = GoldenGuardTargeting.Authority;
        if (authority && _order.Paired && _tactics?.ActiveGuard == null)
        {
            SetSquadOrder(default, null);
            if (State == Telegraph)
                BrakeOut(impact: false);
        }

        Player player = GoldenGuardTargeting.GetCombatTarget(NPC, _order, out Vector2 home);
        bool visible = player != null && GoldenGuardTargeting.CanSee(NPC, player);
        Vector2 contact = visible ? player.Center : _order.Paired ? _order.LastSeen : home;
        int side = _side == 0 ? NPC.whoAmI % 2 == 0 ? -1 : 1 : _side;
        Timer++;

        switch ((int)State)
        {
            case Flank:
                Vector2 station = _order.Paired ? _order.Position : FlankPosition(contact, side);
                station = GoldenGuardTargeting.LocalFlightGoal(NPC, player, station, 330f);
                if (Vector2.DistanceSquared(NPC.Center, station) < 65f * 65f)
                    station += new Vector2(MathF.Sin(Timer * .09f) * 16f, MathF.Cos(Timer * .09f) * 11f);
                Steer(station, 5.05f);

                if (authority && !_order.Paired && Timer > 85 && Timer % 45 == 0 &&
                    Vector2.DistanceSquared(NPC.Center, station) > 105f * 105f)
                {
                    _side = -side;
                    NPC.netUpdate = true;
                }

                if (authority && visible && (!_order.Paired || _order.MayFire) && ReadyForRam(player) &&
                    OlympusEncounterNPC.CanStartAttack(NPC) && TryAimAt(player, out float heading, out float length))
                {
                    Aim = heading;
                    TravelLeft = length;
                    Enter(Telegraph);
                }
                break;

            case Telegraph:
                NPC.velocity *= .76f;
                if (authority)
                    AimAndLaunch(player, visible);
                if (Timer >= AimLock && Timer % 5 == 0)
                    GoldenGuardTargeting.ShowAim(NPC.Center, Aim.ToRotationVector2(), Math.Min(TravelLeft, 230f), DustID.GemTopaz);
                break;

            case Ram:
                AdvanceRam(authority);
                break;

            case Brake:
                NPC.velocity *= _ramInterrupted ? .63f : .78f;
                if (authority && Timer >= (_ramInterrupted ? 27 : 20))
                {
                    _side = NPC.Center.X < contact.X ? -1 : 1;
                    _rally = GoldenGuardTargeting.LocalFlightGoal(NPC, player,
                        _order.Paired ? _order.Position : FlankPosition(contact, _side), 280f);
                    Enter(Rejoin);
                }
                break;

            case Rejoin:
                Vector2 regroup = GoldenGuardTargeting.LocalFlightGoal(NPC, player, _rally, 280f);
                Steer(regroup, 3.7f);
                if (authority && (Timer >= 61 ||
                    Timer >= 28 && Vector2.DistanceSquared(NPC.Center, regroup) < 34f * 34f))
                    Enter(Flank);
                break;
        }

        UpdatePose();
        if (!Main.dedServ)
            UpdateFeedback();
    }

    private void AimAndLaunch(Player player, bool visible)
    {
        if (!visible)
        {
            BrakeOut(impact: false);
            return;
        }

        if (Timer < AimLock && Timer % 4 == 0 && TryAimAt(player, out float heading, out float length))
        {
            Aim = heading;
            TravelLeft = length;
        }

        if (Timer == AimLock)
            NPC.netUpdate = true;
        if (Timer < LaunchTick)
            return;

        Vector2 direction = Aim.ToRotationVector2();
        if (!GoldenGuardTargeting.CanTravel(NPC, NPC.Center + direction * TravelLeft))
        {
            BrakeOut(impact: false);
            return;
        }

        NPC.velocity = direction * RamStartSpeed;
        _contact = false;
        Enter(Ram);
    }

    private bool TryAimAt(Player player, out float heading, out float length)
    {
        Vector2 lead = player.velocity * 4f;
        if (lead.LengthSquared() > 24f * 24f)
            lead = lead.SafeNormalize(Vector2.Zero) * 24f;

        Vector2 offset = player.Center - NPC.Center + lead - new Vector2(0, 7f);
        Vector2 direction = offset.SafeNormalize(Vector2.UnitY);
        heading = direction.ToRotation();
        float travel = offset.Length();
        if (travel is >= 67f and <= 256f)
        {
            for (int runout = 36; runout >= 8; runout -= 14)
            {
                length = travel + runout;
                if (GoldenGuardTargeting.CanTravel(NPC, NPC.Center + direction * length))
                    return true;
            }
        }

        length = 0f;
        return false;
    }

    private void AdvanceRam(bool authority)
    {
        Vector2 direction = Aim.ToRotationVector2();
        if (NPC.collideX || NPC.collideY)
        {
            if (authority)
            {
                NPC.velocity = new Vector2(NPC.collideX ? -direction.X * 3.0f : direction.X,
                    NPC.collideY ? -direction.Y * 3.0f : direction.Y);
                BrakeOut(impact: true);
            }

            return;
        }

        if (authority && _contact)
        {
            ReboundFromPlayer();
            return;
        }

        TravelLeft -= Math.Max(0, Vector2.Dot(NPC.velocity, direction));
        if (TravelLeft <= 5f || Timer >= 30f)
        {
            if (authority)
                BrakeOut(impact: false);
            return;
        }

        float speed = MathHelper.SmoothStep(RamStartSpeed, RamTopSpeed, MathHelper.Clamp(Timer / 8f, 0f, 1f));
        if (TravelLeft < 34f)
            speed = MathHelper.Lerp(6f, speed, TravelLeft / 34f);

        NPC.velocity = direction * Math.Min(TravelLeft, speed);
        if (!authority || Timer <= 2 || _contact)
            return;

        // Contact damage is checked by Terraria. This also ends the run on the server when a
        // client's hurt callback is local to that player.
        foreach (Player target in Main.ActivePlayers)
        {
            if (!target.dead && !target.ghost && NPC.Hitbox.Intersects(target.Hitbox) &&
                GoldenGuardTargeting.CanSee(NPC, target))
            {
                _contact = true;
                break;
            }
        }
    }

    private Vector2 FlankPosition(Vector2 contact, int side)
    {
        Vector2 high = contact + new Vector2(side * 147f, -107f);
        Vector2 low = contact + new Vector2(side * 153f, -43f);
        return GoldenGuardTargeting.CanTravel(NPC, high) ? high : low;
    }

    private void Steer(Vector2 position, float maxSpeed)
    {
        Vector2 offset = position - NPC.Center;
        Vector2 heading = offset.SafeNormalize(Vector2.Zero);
        float speed = Math.Min(maxSpeed, MathF.Sqrt(offset.Length() * .72f));
        Vector2 probe = heading * MathHelper.Clamp(speed * 7f, 18f, 36f);
        if (speed > 1f && !GoldenGuardTargeting.CanTravel(NPC, NPC.Center + probe))
        {
            Vector2 clockwise = probe.RotatedBy(MathHelper.PiOver2);
            Vector2 up = clockwise.Y <= 0 ? clockwise : -clockwise;
            Vector2 down = -up;
            heading = GoldenGuardTargeting.CanTravel(NPC, NPC.Center + up) ? up.SafeNormalize(Vector2.Zero) :
                GoldenGuardTargeting.CanTravel(NPC, NPC.Center + down) ? down.SafeNormalize(Vector2.Zero) : Vector2.Zero;
            speed *= .62f;
        }

        Vector2 change = heading * speed - NPC.velocity;
        const float thrust = .38f;
        NPC.velocity += change.LengthSquared() > thrust * thrust ? change.SafeNormalize(Vector2.Zero) * thrust : change;
    }

    private void UpdatePose()
    {
        float horizontal = State is Telegraph or Ram ? Aim.ToRotationVector2().X : NPC.velocity.X;
        if (Math.Abs(horizontal) > .12f)
            NPC.spriteDirection = horizontal > 0f ? -1 : 1;

        float lean = State == Telegraph ? -horizontal * .23f : MathHelper.Clamp(NPC.velocity.X * .05f, -.56f, .56f);
        if (State == Ram)
            lean = Aim - MathHelper.PiOver2;
        if (State == Brake && _ramInterrupted)
            lean -= Aim.ToRotationVector2().X * .4f * (1f - MathHelper.Clamp(Timer / 22f, 0f, 1f));

        NPC.rotation = MathHelper.WrapAngle(NPC.rotation + MathHelper.WrapAngle(lean - NPC.rotation) *
            (State == Ram ? .34f : .21f));
    }

    private void UpdateFeedback()
    {
        if (NPC.localAI[0] == State)
            return;

        if (State == Telegraph)
            SoundEngine.PlaySound(SoundID.Item56 with { Volume = .48f, Pitch = .41f }, NPC.Center);
        else if (State == Ram)
            SoundEngine.PlaySound(SoundID.Item45 with { Volume = .62f, Pitch = .14f }, NPC.Center);
        else if (State == Brake && _ramInterrupted)
        {
            SoundEngine.PlaySound(SoundID.Item10 with { Volume = .32f, Pitch = .32f }, NPC.Center);
            for (int i = 0; i < 6; i++)
                Dust.NewDustPerfect(NPC.Center, DustID.GemTopaz, Main.rand.NextVector2Circular(2.7f, 2.7f), Scale: .8f);
        }

        NPC.localAI[0] = State;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) =>
        State == Ram && Timer > 1f && NPC.velocity.LengthSquared() >= 5.5f * 5.5f &&
        GoldenGuardTargeting.CanSee(NPC, target);

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
    {
        if (State == Ram && GoldenGuardTargeting.Authority)
            ReboundFromPlayer();
    }

    private void ReboundFromPlayer()
    {
        NPC.velocity = -Aim.ToRotationVector2() * 2.4f;
        BrakeOut(impact: true);
    }

    private void BrakeOut(bool impact)
    {
        bool hadRun = State == Ram;
        _ramInterrupted = impact;
        if (!impact)
            NPC.velocity *= .55f;
        if (_order.Paired)
            _tactics?.FinishRam(NPC.whoAmI, hadRun);
        Enter(Brake);
    }

    private void Enter(int state)
    {
        State = state;
        Timer = 0;
        NPC.netUpdate = true;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        _order.Write(writer);
        writer.Write(_rally.X);
        writer.Write(_rally.Y);
        writer.Write((sbyte)_side);
        writer.Write(_ramInterrupted);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _order = GoldenSquadOrder.Read(reader);
        _rally = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _side = reader.ReadSByte();
        _ramInterrupted = reader.ReadBoolean();
    }
}
