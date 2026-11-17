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
    public const bool FleshSacrificedFang = false;
    public const bool GoddessDimLight = false;
    public const bool FrostBitingGiantWorm = false;
    public const bool LightEclipseEye = false;
    public const bool SolarChariot = false;
    public const bool StiltSpiderPrototype = false;
}
