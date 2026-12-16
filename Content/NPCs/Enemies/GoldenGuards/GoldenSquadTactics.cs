using System;
using System.Collections.Generic;
using System.IO;
using Luxcinder.Content.Projectiles;
using Luxcinder.Content.World.OlympusRange;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Enemies.GoldenGuards;

internal readonly record struct GoldenSquadOrder(bool Paired, int Target, Vector2 LastSeen, Vector2 Position, bool MayFire)
{
    internal Player GetTarget() =>
        Paired && Target >= 0 && Target < Main.maxPlayers &&
        Main.player[Target] is { active: true, dead: false, ghost: false } player ? player : null;

    internal void Write(BinaryWriter writer)
    {
        writer.Write(Paired);
        if (!Paired)
            return;

        writer.Write((short)Target);
        writer.Write(LastSeen.X);
        writer.Write(LastSeen.Y);
        writer.Write(Position.X);
        writer.Write(Position.Y);
        writer.Write(MayFire);
    }

    internal static GoldenSquadOrder Read(BinaryReader reader) => reader.ReadBoolean()
        ? new GoldenSquadOrder(true, reader.ReadInt16(), new Vector2(reader.ReadSingle(), reader.ReadSingle()),
            new Vector2(reader.ReadSingle(), reader.ReadSingle()), reader.ReadBoolean())
        : default;

    internal bool ChangedFrom(GoldenSquadOrder old) =>
        old.Paired != Paired || Target != old.Target || MayFire != old.MayFire ||
        Vector2.DistanceSquared(old.Position, Position) >= 12f * 12f ||
        Vector2.DistanceSquared(old.LastSeen, LastSeen) >= 28f * 28f;
}

// The ground unit owns the plan. Only the server assigns orders to its squad.
internal sealed class GoldenSquadTactics
{
    private const int MemoryTicks = 80, HandoffTicks = 42;
    private enum Role { Guard, Fly, Dome }
    private HolyRelicDome _dome;
    private readonly List<Guard> _guards = new(2);
    private readonly List<MechanicalFly> _flies = new(2);
    private int _lastFly = -1, _lastGuard = -1;
    private NPC _guard;
    internal NPC ActiveGuard => _guard is { active: true } npc && Main.npc[npc.whoAmI] == npc ? npc : null;
    private int _target = -1, _untilReview, _untilFlank;
    private ulong _seenAt, _nextVolley, _yieldUntil;
    private Vector2 _lastSeen, _flank, _waypoint;
    private Role _preferred;
    private bool _viableFlank;

    internal void Update(Guard guard)
    {
        if (!GoldenGuardTargeting.Authority)
            return;

        NPC npc = guard.NPC;
        var membership = npc.GetGlobalNPC<OlympusEncounterNPC>();
        int group = membership.Group;
        if (group == 0)
            return;

        foreach (NPC other in Main.ActiveNPCs)
            if (other.whoAmI < npc.whoAmI && other.ModNPC is Guard &&
                other.GetGlobalNPC<OlympusEncounterNPC>().Group == group)
                return;

        _guard = npc;

        if (--_untilReview > 0)
            return;

        HolyRelicDome previousDome = _dome;
        _untilReview = 8;
        RefreshMembers(group);
        if (_dome == null && _flies.Count == 0 && _guards.Count <= 1)
        {
            guard.SetSquadLane(0, 0);
            guard.SetSquadOrder(default);
            _untilReview = 30;
            return;
        }

        if (_dome != previousDome)
            _untilFlank = 0;

        ulong now = Main.GameUpdateCount;
        Player player = Observe(npc, membership.Home, now);
        if (player == null)
        {
            for (int i = 0; i < _guards.Count; i++)
            {
                Guard soldier = _guards[i];
                soldier.SetSquadOrder(new(true, -1, npc.Center, membership.Home + new Vector2(i * 164f, 0), false), this);
            }
            Vector2 nearby = _seenAt > 0 && now - _seenAt < 300 ? _lastSeen : npc.Center;
            _dome?.SetSquadOrder(new(true, -1, nearby, nearby + new Vector2(0, -100f), false), this);
            for (int i = 0; i < _flies.Count; i++)
            {
                Vector2 rally = nearby + new Vector2(i == 0 ? -80 : 80, -65);
                _flies[i].SetSquadOrder(new(true, -1, npc.Center, rally, false), this);
            }
            _untilFlank = 0;
            return;
        }

        bool airReady = UpdateDome(guard, player, now);
        bool ready = now >= _nextVolley && !_guards.Exists(static soldier => soldier.OccupiesAttack) && _dome?.OccupiesAttack != true &&
            !_flies.Exists(static f => f.OccupiesAttack) && !InFlightNear(player, group);
        Guard shooter = ready ? SelectGuard(player) : null;
        bool ground = shooter != null;
        bool air = ready && airReady;
        MechanicalFly striker = ready ? SelectRam(player) : null;

        bool waitingForDome = _dome != null && _preferred == Role.Dome && _viableFlank && now < _yieldUntil;
        bool waitingForFly = _preferred == Role.Fly && now < _yieldUntil &&
            _flies.Exists(fly => fly.ApproachingRam(_lastSeen));

        bool giveFly = striker != null && (guard.IsEvading || _preferred == Role.Fly ||
            !ground && !air && !waitingForDome);
        bool giveAir = !giveFly && air && (_preferred == Role.Dome || !ground || guard.IsEvading) &&
            !waitingForFly;
        for (int i = 0; i < _guards.Count; i++)
        {
            Guard soldier = _guards[i];
            Vector2 groundPosition = soldier.DefaultFiringPosition(_lastSeen, Sees(soldier.NPC, player));
            soldier.SetSquadOrder(new(true, _target, _lastSeen, groundPosition,
                soldier == shooter && !giveFly && !giveAir && !waitingForFly && !waitingForDome), this);
        }
        _dome?.SetSquadOrder(new(true, _target, _lastSeen, _waypoint, giveAir), this);
        for (int i = 0; i < _flies.Count; i++)
        {
            MechanicalFly fly = _flies[i];
            Vector2 station = ChooseHarassPosition(fly, npc, _lastSeen, i);
            fly.SetSquadOrder(new(true, _target, _lastSeen, station, giveFly && fly == striker), this);
        }
    }

    private void RefreshMembers(int group)
    {
        _dome = null;
        _flies.Clear();
        _guards.Clear();
        foreach (NPC other in Main.ActiveNPCs)
        {
            if (other.ModNPC is not (Guard or HolyRelicDome or MechanicalFly) ||
                other.GetGlobalNPC<OlympusEncounterNPC>().Group != group)
                continue;

            if (other.ModNPC is Guard soldier)
            {
                int side = _guards.Count == 0 ? 0 : (_guard.Center.X < other.Center.X ? 1 : -1);
                soldier.SetSquadLane(_guards.Count, side);
                _guards.Add(soldier);
            }
            else if (other.ModNPC is HolyRelicDome dome)
                _dome = dome;
            else if (other.ModNPC is MechanicalFly fly)
                _flies.Add(fly);
        }
    }

    private bool UpdateDome(Guard guard, Player player, ulong now)
    {
        if (_dome == null)
            return false;

        if (--_untilFlank <= 0 || _flank == Vector2.Zero || Vector2.DistanceSquared(_flank, _lastSeen) > 370f * 370f)
        {
            (_flank, _waypoint, _viableFlank) = ChooseFlank(_dome, guard.NPC, _lastSeen, _seenAt == now ? player : null);
            _untilFlank = 5;
        }

        if (_waypoint != _flank && Vector2.DistanceSquared(_waypoint, _dome.NPC.Center) < 23f * 23f)
            _waypoint = _flank;

        return _waypoint == _flank && Vector2.DistanceSquared(_flank, _dome.NPC.Center) < 95f * 95f &&
            _dome.ReadyForSquadShot(player) &&
            _dome.HasExitFor(player, guard.NPC, (player.Center - _dome.SquadMuzzle).SafeNormalize(Vector2.UnitY));
    }

    private MechanicalFly SelectRam(Player player)
    {
        MechanicalFly chosen = null;
        foreach (MechanicalFly fly in _flies)
        {
            if (!fly.ReadyForRam(player))
                continue;
            if (fly.NPC.whoAmI != _lastFly)
                return fly;

            chosen = fly;
        }
        return chosen;
    }

    private Guard SelectGuard(Player player)
    {
        Guard chosen = null;
        foreach (Guard soldier in _guards)
        {
            if (!soldier.ReadyForSquadShot(player))
                continue;
            if (soldier.NPC.whoAmI != _lastGuard)
                return soldier;

            chosen = soldier;
        }

        return chosen;
    }

    private Vector2 ChooseHarassPosition(MechanicalFly fly, NPC guard, Vector2 contact, int slot)
    {
        int oppositeGuard = guard.Center.X < contact.X ? 1 : -1;
        int side = _dome == null ? oppositeGuard : _flank.X > contact.X ? -1 : 1;
        side *= slot == 0 ? 1 : -1;
        NPC motor = fly.NPC;
        Vector2 low = contact + new Vector2(side * 148f, -47f);
        Vector2 high = contact + new Vector2(side * 133f, -108f);
        if (TryFlightApproach(motor, low, out Vector2 route) || TryFlightApproach(motor, high, out route))
            return route;

        Vector2 across = contact + new Vector2(-side * (slot == 0 ? 146f : 163f), slot == 0 ? -57f : -95f);
        return TryFlightApproach(motor, across, out route) ? route : motor.Center;
    }

    internal void FinishShot(bool fromDome, bool fired, int guardIndex = -1)
    {
        if (!fromDome && fired)
            _lastGuard = guardIndex;
        _preferred = fromDome ? Role.Guard : _flies.Count > 0 ? Role.Fly : Role.Dome;
        ulong now = Main.GameUpdateCount;
        int delay = fromDome ? 58 : HandoffTicks;
        _nextVolley = now + (fired ? (uint)delay : 14u);
        _yieldUntil = now + (fired ? 118u : 64u);
        _untilReview = 0;
    }

    internal void FinishRam(int fly, bool hadRun)
    {
        if (hadRun)
            _lastFly = fly;

        _preferred = _dome == null ? Role.Guard : Role.Dome;
        ulong now = Main.GameUpdateCount;
        _nextVolley = now + (hadRun ? 26u : 12u);
        _yieldUntil = now + (hadRun ? 90u : 54u);
        _untilReview = 0;
    }

    private Player Observe(NPC guard, Vector2 home, ulong now)
    {
        if (_target >= 0)
        {
            Player current = Main.player[_target];
            if (Eligible(current, home))
            {
                if (CanObserve(guard, current))
                {
                    _lastSeen = current.Center;
                    _seenAt = now;
                }

                if (now - _seenAt <= MemoryTicks)
                    return current;
            }
        }

        _target = -1;
        float best = float.MaxValue;
        Player chosen = null;
        foreach (Player candidate in Main.ActivePlayers)
        {
            if (!Eligible(candidate, home) || !CanObserve(guard, candidate))
                continue;

            float distance = Vector2.DistanceSquared(guard.Center, candidate.Center);
            if (_dome != null)
                distance = Math.Min(distance, Vector2.DistanceSquared(_dome.NPC.Center, candidate.Center));
            foreach (MechanicalFly fly in _flies)
                distance = Math.Min(distance, Vector2.DistanceSquared(fly.NPC.Center, candidate.Center));
            if (distance >= best)
                continue;

            best = distance;
            chosen = candidate;
        }

        if (chosen != null)
        {
            _target = chosen.whoAmI;
            _lastSeen = chosen.Center;
            _seenAt = now;
            _untilFlank = 0;
        }

        return chosen;
    }

    private static bool Eligible(Player p, Vector2 home) =>
        p.active && !p.dead && !p.ghost && Vector2.DistanceSquared(p.Center, home) < 1750f * 1750f;

    private bool CanObserve(NPC guard, Player player)
    {
        if (Sees(guard, player) || _dome != null && Sees(_dome.NPC, player))
            return true;
        foreach (Guard soldier in _guards)
            if (soldier.NPC != guard && Sees(soldier.NPC, player))
                return true;
        foreach (MechanicalFly fly in _flies)
            if (Sees(fly.NPC, player))
                return true;
        return false;
    }

    private static bool Sees(NPC npc, Player player)
    {
        float range = npc.ModNPC is Guard ? Guard.SniperRange + 100f : 760f;
        return Vector2.DistanceSquared(npc.Center, player.Center) < range * range && GoldenGuardTargeting.CanSee(npc, player);
    }

    private (Vector2 Goal, Vector2 Waypoint, bool HasFlank) ChooseFlank(HolyRelicDome dome, NPC guard, Vector2 target, Player player)
    {
        int opposite = guard.Center.X < target.X ? 1 : -1;
        float best = float.MinValue;
        Vector2 chosen = Vector2.Zero;
        Vector2 approach = Vector2.Zero;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int height = 126; height <= 206; height += 40)
            {
                Vector2 candidate = target + new Vector2(side * (height > 150 ? 166f : 210f), -height);
                NPC flyer = dome.NPC;
                Vector2 muzzle = candidate + new Vector2(0, 37f);
                if (!OlympusEncounters.ClearSpace(candidate - flyer.Size * .5f, flyer.width, flyer.height) ||
                    !TryFlightApproach(flyer, candidate, out Vector2 waypoint) ||
                    !OlympusEncounters.HasClearLine(muzzle, target) ||
                    player != null && !GoldenGuardTerrain.HasVolleyExit(player, muzzle,
                        (target - muzzle).SafeNormalize(Vector2.UnitY), HolyRelicDome.Spread, guard))
                    continue;

                float score = (side == opposite ? 66f : 0f) - Vector2.Distance(candidate, flyer.Center) * .16f
                    - Math.Abs(height - 166) * .25f;
                if (_flank != Vector2.Zero && Vector2.DistanceSquared(candidate, _flank) < 42f * 42f)
                    score += 24f;
                if (score > best)
                {
                    best = score;
                    chosen = candidate;
                    approach = waypoint;
                }
            }
        }

        // Low ceilings and narrow passages call for overwatch from the entrance.
        if (best > float.MinValue)
            return (chosen, approach, true);

        Vector2 rear = target + new Vector2(-opposite * 132f, -93f);
        chosen = GoldenGuardTargeting.CanTravel(dome.NPC, rear) ? rear : dome.NPC.Center;
        return (chosen, chosen, false);
    }

    private static bool TryFlightApproach(NPC npc, Vector2 goal, out Vector2 waypoint)
    {
        waypoint = goal;
        if (GoldenGuardTargeting.CanTravel(npc, goal))
            return true;

        Vector2 above = new(npc.Center.X, Math.Min(npc.Center.Y, goal.Y) - 62f);
        if (GoldenGuardTargeting.CanTravel(npc, above) && GoldenGuardTargeting.CanTravelFrom(npc, above, goal))
        {
            waypoint = above;
            return true;
        }

        Vector2 around = new(goal.X, npc.Center.Y);
        if (!GoldenGuardTargeting.CanTravel(npc, around) || !GoldenGuardTargeting.CanTravelFrom(npc, around, goal))
            return false;

        waypoint = around;
        return true;
    }

    private static bool InFlightNear(Player player, int group)
    {
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (projectile.ModProjectile is not GoldenLaser || projectile.ai[1] != group)
                continue;

            Vector2 delta = player.Center - projectile.Center;
            Vector2 heading = projectile.velocity.SafeNormalize(Vector2.Zero);
            float along = Vector2.Dot(delta, heading);
            if (along >= -24f && along <= 300f && Math.Abs(delta.X * heading.Y - delta.Y * heading.X) < 132f)
                return true;
        }

        return false;
    }
}
