#nullable enable
using Terraria;

namespace Luxcinder.Functions.Flow.Boss;

public interface IBossScriptHost
{
    NPC Npc { get; }

    Player TargetPlayer { get; }

    string PhaseId { get; }

    bool IsBusy { get; }

    string? BusySkillId { get; }

    void SetPhase(string phaseId);

    void SetChaseSpeed(string speedId);

    void StopMoving();

    void StartSlash(string handId);

    void StartHop();

    void StartSpray(int shotCount, int intervalTicks);

    bool TryCastSkill(string skillId, out string? error);
}
