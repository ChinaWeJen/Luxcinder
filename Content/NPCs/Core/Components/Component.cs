

namespace Luxcinder.Core.Components
{
    /// <summary>
    /// An abstract base class for components, providing default implementations for the IComponent interface.
    /// </summary>
    public abstract class Component : IComponent
    {
        public NPC NPC { get; private set; }

        public virtual void Initialize(NPC npc)
        {
            NPC = npc;
        }

        public virtual void Update()
        {
            // Default implementation does nothing.
            // Subclasses should override this to implement their per-frame logic.
        }
    }
}