using System;

namespace Luxcinder.Functions.AuthoritySkill;

internal static class LightConnectionSchedule
{
    internal static int CooldownTicks(int life, int lifeMax)
        => (long)life * 2 <= Math.Max(1, lifeMax) ? 480 : 300;

    // Zero is the opening cast, -1 is an active ritual, positive values count
    // combat ticks since the complete success/failure presentation ended.
    internal static bool Advance(ref float clock, bool ownSkillActive, bool anySkillActive, int life, int lifeMax)
    {
        if (ownSkillActive) { clock = -1f; return false; }
        if (clock < 0f) clock = 1f;
        else if (clock > 0f) clock = Math.Min(480f, clock + 1f);
        return life > 0 && !anySkillActive && (clock == 0f || clock >= CooldownTicks(life, lifeMax));
    }
}
