namespace Luxcinder.Content.NPCs.Core.BossBase
{
    /// <summary>
    /// A base class for all Boss NPCs in the mod.
    /// This class itself contains no logic. It serves as a marker for boss-specific systems
    /// and a central place for future boss-generic, non-AI logic (like map icons, health bars, etc.).
    /// All AI and behavior logic should be implemented via Components.
    /// </summary>
    public abstract class BossBase : EnemyBase
    {
        // This class is intentionally left empty.
        // Boss-specific AI logic is now handled by a combination of components,
        // orchestrated by a dedicated BossAIControllerComponent.
    }
}