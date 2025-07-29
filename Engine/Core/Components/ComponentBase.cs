using Terraria;
using Terraria.DataStructures;

namespace Luxcinder.Engine.Core.Components
{
    public abstract class ComponentBase : IComponent
    {
        public NPC NPC { get; private set; }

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
    }
}
