using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;

namespace Luxcinder.Engine.Core.Components
{
    public abstract class ComponentBase : IComponent
    {
        public NPC NPC { get; private set; }

        /// <summary>
        /// 更新优先级，值越小优先级越高。子类可以覆写此属性来定义自己的优先级
        /// </summary>
        public virtual int UpdatePriority => 100;

        public virtual void Initialize(NPC npc)
        {
            NPC = npc;
        }

        public virtual void OnSpawn(IEntitySource source) { }
        public virtual void AI() { }
        public virtual void PostAI() { }
        public virtual void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) { }
        public virtual void OnKill() { }
        public virtual void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone) { }
        public virtual void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone) { }
    }
}
