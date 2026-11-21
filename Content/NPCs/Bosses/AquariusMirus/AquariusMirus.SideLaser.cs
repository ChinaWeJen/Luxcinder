using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    private bool _sideActive, _sideFast;
    private int _sideTick, _side = 1;
    private Vector2 _sideOrigin, _sidePosition, _sideReturn, _sideBottom;
    private float _sideBaseY;
    private readonly Vector2[] _sideInitial = new Vector2[4], _sideFrom = new Vector2[4], _sideTo = new Vector2[4];
    internal bool IsSideLaserActive => _sideActive;

    private Vector2 FindSidePosition(Player player)
    {
        _side = Main.rand.NextBool() ? 1 : -1;
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < 5; i++)
            {
                Vector2 candidate = player.Center + new Vector2(_side * (500 + i * 24), -150);
                if (candidate.X < 250 || candidate.X > Main.maxTilesX * 16 - 250 || candidate.Y < 100
                    || Collision.SolidCollision(candidate - NPC.Size * .5f, NPC.width, NPC.height)) continue;
                return candidate;
            }
            _side = -_side;
        }
        _side = player.Center.X < Main.maxTilesX * 8 ? 1 : -1;
        return new Vector2(Math.Clamp(player.Center.X + _side * 540, 250, Main.maxTilesX * 16 - 250),
            Math.Clamp(player.Center.Y - 150, 100, Main.maxTilesY * 16 - 100));
    }

    private void PlanSideBeat(Player player, int shot)
    {
        for (int slot = 0; slot < 4; slot++) _sideFrom[slot] = _sideTo[slot];
        float bottom = Math.Clamp(player.Center.Y + Main.rand.NextFloat(-45, 45), _sideBaseY - 100, _sideBaseY + 100);
        bottom = Math.Clamp(bottom, SideLaserRules.Spacing * 3 + 90, Main.maxTilesY * 16 - 140);
        _sideBottom.Y = bottom;
        for (int slot = 0; slot < 4; slot++)
            _sideTo[slot] = _sideBottom - new Vector2(0, SideLaserRules.Rank(slot, shot) * SideLaserRules.Spacing);
    }

    internal Vector2 SidePillarPosition(int slot, float offset = 0)
    {
        float tick = _sideTick + offset;
        if (tick < SideLaserRules.Setup)
            return Vector2.Lerp(_sideInitial[slot], _sideTo[slot], SideLaserRules.Smooth(tick / SideLaserRules.Setup));
        if (tick >= SideLaserRules.ReturnStart(_sideFast))
        {
            float t = SideLaserRules.Smooth((tick - SideLaserRules.ReturnStart(_sideFast)) / SideLaserRules.Recovery);
            return Vector2.Lerp(_sideTo[slot], _sideReturn + FloatingStonePillar.GetFormationOffset(slot), t);
        }
        int shot = Math.Min(SideLaserRules.Shots - 1, (_sideTick - SideLaserRules.Setup) / SideLaserRules.BeatTicks(_sideFast));
        float local = tick - SideLaserRules.Setup - shot * SideLaserRules.BeatTicks(_sideFast);
        return SideLaserRules.Recycle(_sideFrom[slot], _sideTo[slot], local / SideLaserRules.MoveTicks,
            _side, shot > 0 && slot == (shot - 1) % 4);
    }

    private bool UpdateSideLaser(Player player)
    {
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        if (!_sideActive)
        {
            if (!authority || !CanStartNormalAttack) return false;
            BeginMechanism();
            _sideFast = Main.expertMode; _sideTick = 0; _sideOrigin = NPC.Center;
            _sidePosition = FindSidePosition(player);
            _sideReturn = _sideOrigin;
            _sideBaseY = player.Center.Y;
            _sideBottom = new Vector2(_sidePosition.X - _side * 80, player.Center.Y);
            for (int slot = 0; slot < 4; slot++) _sideInitial[slot] = LockSource(slot) + new Vector2(0, 44);
            PlanSideBeat(player, 0);
            Array.Copy(_sideTo, _sideFrom, 4);
            _sideActive = true;
            NPC.netUpdate = true;
        }
        else _sideTick++;
        NPC.velocity = Vector2.Zero; NPC.noTileCollide = true;
        NPC.rotation *= .85f;
        if (_sideTick < SideLaserRules.Setup)
            NPC.Center = Vector2.Lerp(_sideOrigin, _sidePosition, SideLaserRules.Smooth(_sideTick / 36f));
        else if (_sideTick < SideLaserRules.ReturnStart(_sideFast)) NPC.Center = _sidePosition;
        else
        {
            if (_sideTick == SideLaserRules.ReturnStart(_sideFast) && authority)
            { _sideReturn = GetHoverTarget(player); NPC.netUpdate = true; }
            NPC.Center = Vector2.Lerp(_sidePosition, _sideReturn,
                SideLaserRules.Smooth((_sideTick - SideLaserRules.ReturnStart(_sideFast)) / (float)SideLaserRules.Recovery));
        }
        int elapsed = _sideTick - SideLaserRules.Setup;
        int shot = elapsed < 0 ? -1 : elapsed / SideLaserRules.BeatTicks(_sideFast);
        if (shot >= 0 && shot < SideLaserRules.Shots)
        {
            int local = elapsed % SideLaserRules.BeatTicks(_sideFast);
            if (authority && local == 0 && shot > 0)
            { PlanSideBeat(player, shot); NPC.netUpdate = true; }
            if (authority && local == SideLaserRules.MoveTicks + SideLaserRules.Warning)
            {
                Vector2 source = SidePillarPosition(shot % 4) - new Vector2(0, 44);
                FirePillarRay(player, source, new Vector2(-_side, 0));
            }
        }
        if (authority && _sideTick >= SideLaserRules.Duration(_sideFast))
        { _sideActive = false; ResetLockPillarHistory(); NPC.netUpdate = true; return false; }
        if (authority && _sideTick % 12 == 0) NPC.netUpdate = true;
        return true;
    }

    private void DrawSideLaser(SpriteBatch batch, Vector2 screen)
    {
        if (_sideTick < SideLaserRules.Setup || _sideTick >= SideLaserRules.ReturnStart(_sideFast)) return;
        int shot = (_sideTick - SideLaserRules.Setup) / SideLaserRules.BeatTicks(_sideFast);
        int local = (_sideTick - SideLaserRules.Setup) % SideLaserRules.BeatTicks(_sideFast);
        if (shot >= SideLaserRules.Shots) return;
        if (local < SideLaserRules.MoveTicks)
        {
            if (shot == 0) return;
            int slot = (shot - 1) % 4;
            LaserFenceRenderer.DrawRay(batch, SidePillarPosition(slot, -2), SidePillarPosition(slot), .15f, .35f, screen);
        }
        else if (local < SideLaserRules.MoveTicks + SideLaserRules.Warning)
        {
            Vector2 source = SidePillarPosition(shot % 4) - new Vector2(0, 44);
            Vector2 direction = new(-_side, 0);
            float distance = 1800;
            for (float d = 0; d < distance; d += 6)
                if (Collision.SolidCollision(source + direction * d - new Vector2(2), 4, 4)) { distance = d; break; }
            LaserFenceRenderer.DrawRay(batch, source, source + direction * distance, .12f,
                .3f + .3f * (local - SideLaserRules.MoveTicks) / SideLaserRules.Warning, screen);
        }
    }

    private void WriteSideLaser(BinaryWriter writer)
    {
        writer.Write(_sideActive); writer.Write(_sideFast); writer.Write(_sideTick); writer.Write(_side);
        WriteSideVector(writer, _sideOrigin); WriteSideVector(writer, _sidePosition); WriteSideVector(writer, _sideReturn);
        WriteSideVector(writer, _sideBottom); writer.Write(_sideBaseY);
        for (int i = 0; i < 4; i++) { WriteSideVector(writer, _sideInitial[i]); WriteSideVector(writer, _sideFrom[i]); WriteSideVector(writer, _sideTo[i]); }
    }
    private void ReadSideLaser(BinaryReader reader)
    {
        bool wasActive = _sideActive;
        _sideActive = reader.ReadBoolean(); _sideFast = reader.ReadBoolean(); _sideTick = reader.ReadInt32(); _side = reader.ReadInt32();
        _sideOrigin = ReadSideVector(reader); _sidePosition = ReadSideVector(reader); _sideReturn = ReadSideVector(reader);
        _sideBottom = ReadSideVector(reader); _sideBaseY = reader.ReadSingle();
        for (int i = 0; i < 4; i++) { _sideInitial[i] = ReadSideVector(reader); _sideFrom[i] = ReadSideVector(reader); _sideTo[i] = ReadSideVector(reader); }
        if (wasActive && !_sideActive) ResetLockPillarHistory();
    }
    private static void WriteSideVector(BinaryWriter writer, Vector2 v) { writer.Write(v.X); writer.Write(v.Y); }
    private static Vector2 ReadSideVector(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle());
}
