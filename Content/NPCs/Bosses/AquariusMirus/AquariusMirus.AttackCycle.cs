using System.IO;
using Luxcinder.Functions.AuthoritySkill;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    private byte _ritualConsumed, _ritualPending;
    private int _attackCycle = 1, _completedAttacks, _attackRest = 120;
    private bool _normalCommitted;
    internal bool CanStartNormalAttack => _attackRest <= 0 && _ritualPending == 0 && CanStartAuthoritySkill
        && !AuthoritySkillSystem.IsActiveForNpc(NPC.whoAmI);

    private void ObserveRitualThresholds()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        byte pending = LightConnectionSchedule.ObserveThresholds(NPC.life, NPC.lifeMax, _ritualConsumed, _ritualPending);
        if (pending != _ritualPending) { _ritualPending = pending; NPC.netUpdate = true; }
    }

    private bool UpdateNormalAttackCycle(Player target)
    {
        if (IsLaserFenceActive) return UpdateLaserFence(target);
        if (IsLaserLockActive) return UpdateLaserLock(target);
        if (IsSideLaserActive) return UpdateSideLaser(target);
        if (Main.netMode == NetmodeID.MultiplayerClient) return false;
        GloomSeaTrident trident = FindOwnedTrident();
        if (_normalCommitted)
        {
            if (_attackCycle == 3 && trident != null && trident.BlocksNextRitual) return false;
            _normalCommitted = false;
            _completedAttacks++;
            _attackCycle = AquariusPuzzleRules.NextAttack(_completedAttacks, _tridentSummoned, trident != null);
            _attackRest = AquariusPuzzleRules.RestTicks;
            _fenceUsed = false;
            _fenceInterval = _attackCycle != 3;
            if (_attackCycle == 3 && trident != null)
            { trident.NPC.ai[3] = 0; trident.NPC.ai[2] = 0; trident.NPC.netUpdate = true; }
            NPC.netUpdate = true;
        }
        if (_attackRest > 0) { _attackRest--; return false; }
        if (!CanStartNormalAttack || NPC.ai[0] < 60) return false;
        if (_attackCycle == 3)
        {
            if (trident == null) { _attackCycle = 0; _fenceInterval = true; NPC.netUpdate = true; }
            else if (trident.NPC.ai[3] > 0) _normalCommitted = true;
            return false;
        }
        bool active = _attackCycle == 0 ? UpdateLaserFence(target)
            : _attackCycle == 1 ? UpdateLaserLock(target) : UpdateSideLaser(target);
        if (active) { _normalCommitted = true; NPC.netUpdate = true; }
        return active;
    }

    private void WriteAttackCycle(BinaryWriter writer)
    {
        writer.Write(_ritualConsumed); writer.Write(_ritualPending);
        writer.Write(_attackCycle); writer.Write(_attackRest); writer.Write(_normalCommitted);
        WriteLaserLock(writer);
        WriteSideLaser(writer);
        writer.Write(_completedAttacks); WritePuzzles(writer);
    }
    private void ReadAttackCycle(BinaryReader reader)
    {
        _ritualConsumed = reader.ReadByte(); _ritualPending = reader.ReadByte();
        _attackCycle = reader.ReadInt32(); _attackRest = reader.ReadInt32(); _normalCommitted = reader.ReadBoolean();
        ReadLaserLock(reader);
        ReadSideLaser(reader);
        _completedAttacks = reader.ReadInt32(); ReadPuzzles(reader);
    }
}
