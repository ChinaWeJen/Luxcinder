#if !LUXCINDER_PRODUCTION
namespace Luxcinder.Functions.AuthoritySkill;

public sealed partial class AuthoritySkillSystem
{
    internal static object DevelopmentSnapshot() => new
    {
        active = IsActive,
        phase = _session?.Phase.ToString() ?? "Idle",
        tick = _session?.PhaseTick ?? 0,
        length = _session?.Sequence.Length ?? 0,
        progress = _session != null && (uint)Main.myPlayer < RitualSession.PlayerLimit ? _session.Progress[Main.myPlayer] : 0
    };

    internal static void CancelDevelopmentEncounter() => Clear();
}
#endif
