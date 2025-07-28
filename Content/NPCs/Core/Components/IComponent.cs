

namespace Luxcinder.Core.Components
{
    /// <summary>
    /// Defines the basic contract for all components that can be attached to an NPC.
    /// </summary>
    public interface IComponent
    {
        /// <summary>
        /// The NPC this component is attached to.
        /// </summary>
        NPC NPC { get; }

        /// <summary>
        /// Initializes the component, called when it's added to an NPC.
        /// </summary>
        /// <param name="npc">The NPC this component is being attached to.</param>
        void Initialize(NPC npc);

        /// <summary>
        /// Called every frame in the NPC's AI loop.
        /// </summary>
        void Update();
    }
}