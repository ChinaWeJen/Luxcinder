
using Terraria;
using Terraria.DataStructures;

namespace Luxcinder.Core.Components
{
    /// <summary>
    /// An abstract base class for components, providing default implementations for the IComponent interface.
    /// </summary>
    public abstract class Component : IComponent
    {
        protected NPC NPC { get; private set; }

        public virtual void Initialize(NPC npc)
        {
            NPC = npc;
        }

        public virtual void OnSpawn(IEntitySource source) { }
        public virtual void AI() { }
        public virtual void PostAI() { }
        public virtual void OnKill() { }
        public virtual void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone) { }
        public virtual void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone) { }

        // 保持向后兼容性的Update方法，调用AI
        [System.Obsolete("Use AI() instead")]
        public virtual void Update()
        {
            AI();
        }
    }
}