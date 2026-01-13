#nullable enable
using Terraria;

namespace Luxcinder.Functions.Flow.Boss;

public interface IBossScriptHost
{
    NPC Npc { get; }

    Player TargetPlayer { get; }

    string PhaseId { get; }

    void SetPhase(string phaseId);

    void SetChaseSpeed(string speedId);

    void StopMoving();

    void StartSlash(string handId);

    void StartHop();

    void StartSpray(int shotCount, int intervalTicks);
}

