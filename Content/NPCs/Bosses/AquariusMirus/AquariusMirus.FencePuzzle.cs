using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    private Vector2 _fenceSafePoint;
    private bool _fenceSafeValid;
    private readonly int[] _fenceHold = new int[255];
    private bool InsideFence(Vector2 point)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector2 a = _fenceNodes[(i + 1) % 4] - _fenceNodes[i], b = point - _fenceNodes[i];
            if (a.X * b.Y - a.Y * b.X < 0) return false;
        }
        return true;
    }
    private void PlanFenceSafety(Player player)
    {
        BeginMechanism(); Array.Clear(_fenceHold); _fenceSafeValid = false;
        float best = float.MaxValue;
        // Prefer ground-level reachable points rather than demanding flight to a decorative marker.
        for (int x = -200; x <= 200; x += 40)
        for (int y = 0; y >= -80; y -= 40)
        {
            Vector2 candidate = player.Center + new Vector2(x, y);
            if (!InsideFence(candidate) || LaserFenceRules.DistanceToEdge(candidate, _fenceNodes[0], _fenceNodes[2]) < 76
                || LaserFenceRules.DistanceToEdge(candidate, _fenceNodes[1], _fenceNodes[3]) < 76) continue;
            if (!CanReachFenceSafety(player, candidate)) continue;
            bool nearBoundary = false;
            float clearance = 44 + player.Size.Length() * .5f;
            for (int edge = 0; edge < 4; edge++)
                nearBoundary |= LaserFenceRules.DistanceToEdge(candidate, _fenceNodes[edge], _fenceNodes[(edge + 1) % 4]) < clearance;
            if (nearBoundary) continue;
            float distance = Vector2.DistanceSquared(player.Center, candidate) + Math.Abs(y) * 200;
            if (distance >= best) continue;
            best = distance; _fenceSafePoint = candidate; _fenceSafeValid = true;
        }
        if (!_fenceSafeValid) _fenceSafeMask = 0;
    }
    private static bool CanReachFenceSafety(Player player, Vector2 target)
    {
        Vector2 delta = target - player.Center;
        int steps = Math.Max(1, (int)MathF.Ceiling(delta.Length() / 8));
        for (int step = 1; step <= steps; step++)
            if (Collision.SolidCollision(player.position + delta * (step / (float)steps), player.width, player.height)) return false;
        return true;
    }
    private void UpdateFenceSafety()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !_fenceSafeValid || FenceReturning || _miniResolved) return;
        int tick = FenceRoundTick;
        if (tick < LaserFenceRules.CrossWarningStart(_fenceFast)) return;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || Vector2.DistanceSquared(p.Center, _fenceSafePoint) > 36 * 36) _fenceHold[i] = 0;
            else _fenceHold[i]++;
        }
        if (tick != LaserFenceRules.CloseTick(_fenceFast) - 1) return;
        for (int i = 0; i < Main.maxPlayers; i++)
            if (_fenceHold[i] >= AquariusPuzzleRules.SafeHoldTicks) { ResolveMechanism(5); break; }
    }
    private void WriteFencePuzzle(BinaryWriter w)
    { w.Write(_fenceSafeValid); w.Write(_fenceSafePoint.X); w.Write(_fenceSafePoint.Y); }
    private void ReadFencePuzzle(BinaryReader r)
    { _fenceSafeValid = r.ReadBoolean(); _fenceSafePoint = new Vector2(r.ReadSingle(), r.ReadSingle()); }
}
