namespace Luxcinder.Content.NPCs.Bosses;

/// <summary>
/// Controls which boss encounters are registered as playable content.
/// Keep unfinished encounters disabled until their NPC, summon path, and multiplayer behavior are ready together.
/// </summary>
internal static class BossContentAvailability
{
    public const bool GolemScorpion = true;
    public const bool NightmaresNucleus = true;
    public const bool AquariusMirus = true;

    public const bool EndDemon = false;
#if LUXCINDER_PRODUCTION
    public const bool FleshSacrificedFang = false;
#else
    // Eight-legged melee encounter is available for development playtesting.
    public const bool FleshSacrificedFang = true;
#endif
#if LUXCINDER_PRODUCTION
    public const bool GoddessDimLight = false;
    public const bool FrostBitingGiantWorm = false;
#else
    // Humanoid flight and articulated worm physics samples.
    public const bool GoddessDimLight = true;
    public const bool FrostBitingGiantWorm = true;
#endif
#if LUXCINDER_PRODUCTION
    public const bool LightEclipseEye = false;
#else
    // Available as a physics integration sample in development builds.
    public const bool LightEclipseEye = true;
#endif
#if LUXCINDER_PRODUCTION
    public const bool SolarChariot = false;
#else
    public const bool SolarChariot = true;
#endif
    public const bool StiltSpiderPrototype = false;
}
