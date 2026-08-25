#nullable enable
using Terraria;

namespace Luxcinder.Functions.Scripting.Flow.Boss;

public interface IBossScriptHost
{
    NPC Npc { get; }

    Player TargetPlayer { get; }

    bool IsPlayerInAttackRange { get; }

    bool IsPlayerOutOfAttackRange { get; }

    int OutOfAttackRangeTicks { get; }

    string PhaseId { get; }

    bool IsBusy { get; }

    string? BusySkillId { get; }

    void SetPhase(string phaseId);

    void SetChaseSpeed(string speedId);

    void StopMoving();

    void StartSlash(string handId);

    void StartHop();

    void StartSpray(int shotCount, int intervalTicks, int shotsPerBurst);

    bool TryCastSkill(string skillId, out string? error);
}
