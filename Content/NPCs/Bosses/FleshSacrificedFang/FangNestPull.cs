using System;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

/// <summary>One source-bound hold; input heartbeats renew a lease but never advance its clock.</summary>
internal sealed class FangNestPull
{
    internal const int RequiredTicks = 72, HeartbeatTicks = 6, LeaseTicks = 18;
    internal const float Reach = 96f;
    internal int Owner { get; private set; } = -1;
    internal int Ticks { get; private set; }
    private ulong heartbeat, advanced = ulong.MaxValue;

    internal void Reset()
    {
        Owner = -1; Ticks = 0; heartbeat = 0; advanced = ulong.MaxValue;
    }

    internal void Input(int player, bool held, ulong now)
    {
        if (Owner >= 0 && now - heartbeat > LeaseTicks) Reset();
        if (!held) { if (Owner == player) Reset(); return; }
        if (Owner < 0) Owner = player;
        if (Owner == player) heartbeat = now;
    }

    internal bool Advance(ulong now, bool eligible)
    {
        if (Owner < 0) return false;
        if (!eligible || now - heartbeat > LeaseTicks) { Reset(); return false; }
        if (advanced == now) return Ticks == RequiredTicks;
        advanced = now;
        Ticks = Math.Min(RequiredTicks, Ticks + 1);
        return Ticks == RequiredTicks;
    }
}
