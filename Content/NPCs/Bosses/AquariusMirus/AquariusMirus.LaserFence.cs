using System;
using System.IO;
using Luxcinder.Functions.AuthoritySkill;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    private bool _fenceActive, _fenceFast, _fenceInterval = true, _fenceUsed;
    private int _fenceTick, _fenceSerial, _fenceFirst, _fenceDirection = 1, _fenceVisualRound = -1, _fenceSafeMask = 15;
    private float _fenceSide = 1f, _fenceAngle;
    private Vector2 _fenceCenter;
    private readonly Vector2[] _fenceFrom = new Vector2[4], _fenceNodes = new Vector2[4];
    internal bool IsLaserFenceActive => _fenceActive;
    internal bool FenceIntervalReserved => _fenceInterval;
    internal int FenceSerial => _fenceSerial;
    internal int FenceRoundTick => _fenceTick % LaserFenceRules.RoundTicks(_fenceFast);
    internal bool FenceReturning => _fenceTick >= LaserFenceRules.Rounds * LaserFenceRules.RoundTicks(_fenceFast);
    internal bool FenceFast => _fenceFast;

    private void ResetFenceInterval()
    {
        _fenceInterval = true;
        _fenceUsed = false;
        _completedAttacks = 0;
        _attackCycle = AquariusPuzzleRules.NextAttack(0, _tridentSummoned, FindOwnedTrident() != null);
        _normalCommitted = false;
        _attackRest = AquariusPuzzleRules.RestTicks;
    }

    private bool UpdateLaserFence(Player player)
    {
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        if (!_fenceActive)
        {
            if (!authority || AuthoritySkillSystem.IsActive || _attackCycle != 0 || !_fenceInterval || _fenceUsed || NPC.ai[0] < 60f
                || IsPhaseTransition || !CanStartAuthoritySkill || (FindOwnedTrident()?.BlocksNextRitual ?? false)) return false;
            AquariusTuning.Attack = Main.netMode == NetmodeID.SinglePlayer ? AquariusTuning.Current : new();
            _fenceFast = Main.expertMode;
            _fenceTick = 0;
            _fenceVisualRound = -1;
            _fenceSerial++;
            _fenceActive = _fenceUsed = true;
            BuildFenceRound(player, true);
            PlanFenceSafety(player);
            int index = Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Vector2.Zero,
                ModContent.ProjectileType<AquariusLaserFence>(), Math.Max(1, (int)(NPC.damage * .8f)), 0f,
                Main.myPlayer, NPC.whoAmI + 1, _fenceSerial);
            if ((uint)index < Main.maxProjectiles) Main.projectile[index].netUpdate = true;
            NPC.netUpdate = true;
        }
        else
        {
            _fenceTick++;
            int roundTicks = LaserFenceRules.RoundTicks(_fenceFast);
            if (authority && _fenceTick < roundTicks * LaserFenceRules.Rounds && _fenceTick % roundTicks == 0)
            { BuildFenceRound(player, false); PlanFenceSafety(player); NPC.netUpdate = true; }
            if (_fenceTick >= LaserFenceRules.Duration(_fenceFast) && authority)
            {
                _fenceActive = false;
                NPC.netUpdate = true;
                return false;
            }
        }
        UpdateFenceSafety();
        // No body collision or camera takeover during a fence cast.
        NPC.velocity *= .85f;
        if (!Main.dedServ && !FenceReturning)
        {
            int beat = _fenceTick / LaserFenceRules.RoundTicks(_fenceFast) * 6;
            for (int edge = 0; edge < 6; edge++)
                if (LaserFenceRules.BeamAge(FenceRoundTick, edge, _fenceFast) >= 0) beat++;
            if (beat > _fenceVisualRound)
            {
                if (FenceRoundTick >= LaserFenceRules.MoveTicks(_fenceFast) + LaserFenceRules.Warning)
                    SoundEngine.PlaySound(SoundID.Item33 with { Volume = .4f, Pitch = .12f }, _fenceCenter);
                _fenceVisualRound = beat;
            }
        }
        if (authority && _fenceTick % 15 == 0) NPC.netUpdate = true;
        return true;
    }

    private void BuildFenceRound(Player player, bool first)
    {
        for (int slot = 0; slot < 4; slot++)
        {
            _fenceFrom[slot] = first ? NPC.Center + FloatingStonePillar.GetFormationOffset(slot) - new Vector2(0, 44) : _fenceNodes[slot];
            for (int i = 0; i < Main.maxNPCs; i++)
                if (Main.npc[i].active && Main.npc[i].ModNPC is FloatingStonePillar
                    && Main.npc[i].ai[0] == NPC.whoAmI + 1 && Main.npc[i].ai[1] == slot)
                { _fenceFrom[slot] = Main.npc[i].Center - new Vector2(0, 44); break; }
        }
        float oldAngle = _fenceAngle;
        bool valid = false;
        for (int attempt = 0; attempt < 24 && !valid; attempt++)
        {
            _fenceCenter = player.Center + Main.rand.NextVector2Circular(65, 40);
            _fenceAngle = oldAngle + Main.rand.NextFloat(.35f, .8f) * (Main.rand.NextBool() ? 1 : -1);
            Vector2 radius = new(Main.rand.NextFloat(390, 540), Main.rand.NextFloat(300, 410));
            valid = true;
            for (int slot = 0; slot < 4; slot++) _fenceNodes[slot] = LaserFenceRules.Vertex(_fenceCenter, radius, _fenceAngle, slot,
                Main.rand.NextFloat(.9f, 1.1f), Main.rand.NextFloat(-.1f, .1f));
            for (int slot = 0; slot < 4; slot++)
            {
                Vector2 node = _fenceNodes[slot];
                if (node.X < 48 || node.Y < 48 || node.X > Main.maxTilesX * 16f - 48 || node.Y > Main.maxTilesY * 16f - 48) valid = false;
                // Protect every nearby player from newly placed damage lines.
                for (int p = 0; p < Main.maxPlayers; p++)
                    if (Main.player[p].active && !Main.player[p].dead
                        && LaserFenceRules.DistanceToEdge(Main.player[p].Center, node, _fenceNodes[(slot + 1) % 4]) < 90) valid = false;
            }
        }
        if (!valid)
        {
            // Grounded or enclosed targets get an overhead formation with an open lower approach.
            _fenceCenter = player.Center + new Vector2(Main.rand.NextFloat(-50, 50), 0);
            float spread = Main.rand.NextFloat(350, 490), height = Main.rand.NextFloat(290, 380);
            for (int slot = 0; slot < 4; slot++)
            {
                float angle = MathHelper.Pi + .35f + slot * (MathHelper.Pi - .7f) / 3f;
                _fenceNodes[slot] = _fenceCenter + new Vector2(MathF.Cos(angle) * spread, MathF.Sin(angle) * height);
                _fenceNodes[slot].X = Math.Clamp(_fenceNodes[slot].X, 48, Main.maxTilesX * 16f - 48);
                _fenceNodes[slot].Y = Math.Clamp(_fenceNodes[slot].Y, 48, Main.maxTilesY * 16f - 48);
            }
        }
        _fenceFirst = Main.rand.Next(4);
        _fenceDirection = Main.rand.NextBool() ? 1 : -1;
        _fenceSide = _fenceDirection;
        _fenceSafeMask = 15;
        for (int edge = 0; edge < 4; edge++)
        {
            int slot = (_fenceFirst + edge * _fenceDirection + 8) % 4;
            for (int p = 0; p < Main.maxPlayers; p++)
                if (Main.player[p].active && !Main.player[p].dead && LaserFenceRules.DistanceToEdge(Main.player[p].Center,
                    _fenceNodes[slot], _fenceNodes[(slot + _fenceDirection + 4) % 4]) < 90)
                    _fenceSafeMask &= ~(1 << edge);
        }
    }

    internal Vector2 FenceNodePosition(int slot, float clockOffset = 0)
    {
        if (FenceReturning)
        {
            float t = Math.Clamp((_fenceTick - LaserFenceRules.Rounds * LaserFenceRules.RoundTicks(_fenceFast) + clockOffset) / LaserFenceRules.ReturnTicks, 0, 1);
            return Vector2.Lerp(_fenceNodes[slot], NPC.Center + FloatingStonePillar.GetFormationOffset(slot) - new Vector2(0, 44), t * t * (3 - 2 * t));
        }
        return LaserFenceRules.Orbit(_fenceFrom[slot], _fenceNodes[slot], _fenceCenter,
            (FenceRoundTick + clockOffset) / LaserFenceRules.MoveTicks(_fenceFast), _fenceSide);
    }

    internal bool TryGetFenceEdge(int edge, out Vector2 from, out Vector2 to)
    {
        int slot = (_fenceFirst + (edge < 4 ? edge : edge - 4) * _fenceDirection + 8) % 4;
        from = _fenceNodes[slot]; to = _fenceNodes[(slot + (edge < 4 ? _fenceDirection : 2) + 4) % 4];
        if (!_fenceActive || FenceReturning || !_fenceSafeValid || edge < 4 && (_fenceSafeMask & (1 << edge)) == 0
            || FenceRoundTick < LaserFenceRules.PreviewStart(edge, _fenceFast)) return false;
        return Vector2.DistanceSquared(from, to) > 16;
    }

    private void WriteFenceState(BinaryWriter writer)
    {
        writer.Write(_fenceActive); writer.Write(_fenceFast); writer.Write(_fenceInterval); writer.Write(_fenceUsed);
        writer.Write(_fenceTick); writer.Write(_fenceSerial); writer.Write(_fenceFirst); writer.Write(_fenceDirection); writer.Write(_fenceAngle); writer.Write(_fenceSafeMask);
        writer.Write(_fenceCenter.X); writer.Write(_fenceCenter.Y);
        for (int i = 0; i < 4; i++) { writer.Write(_fenceFrom[i].X); writer.Write(_fenceFrom[i].Y); writer.Write(_fenceNodes[i].X); writer.Write(_fenceNodes[i].Y); }
    }
    private void ReadFenceState(BinaryReader reader)
    {
        int previousSerial = _fenceSerial;
        _fenceActive = reader.ReadBoolean(); _fenceFast = reader.ReadBoolean(); _fenceInterval = reader.ReadBoolean(); _fenceUsed = reader.ReadBoolean();
        _fenceTick = reader.ReadInt32(); _fenceSerial = reader.ReadInt32(); _fenceFirst = reader.ReadInt32(); _fenceDirection = reader.ReadInt32(); _fenceAngle = reader.ReadSingle(); _fenceSafeMask = reader.ReadInt32();
        _fenceSide = _fenceDirection;
        _fenceCenter = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        for (int i = 0; i < 4; i++) { _fenceFrom[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle()); _fenceNodes[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle()); }
        if (previousSerial != _fenceSerial)
        {
            _fenceVisualRound = _fenceTick / LaserFenceRules.RoundTicks(_fenceFast) * 6;
            for (int edge = 0; edge < 6; edge++)
                if (LaserFenceRules.BeamAge(FenceRoundTick, edge, _fenceFast) >= 0) _fenceVisualRound++;
        }
    }
}
