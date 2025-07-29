using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;

namespace Luxcinder.Engine.Core.Components
{
    public abstract class ComponentBase : IComponent
    {
        /// <summary>
        /// 持有 EnemyBase 的引用，提供对事件总线和其他功能的访问
        /// </summary>
        protected EnemyBase Owner { get; private set; }

        /// <summary>
        /// NPC 属性作为快捷方式，直接访问 Owner 的 NPC
        /// </summary>
        public NPC NPC => Owner.NPC;

        /// <summary>
        /// 更新优先级，值越小优先级越高。子类可以覆写此属性来定义自己的优先级
        /// </summary>
        public virtual int UpdatePriority => 100;

        public virtual void Initialize(EnemyBase owner)
        {
            Owner = owner;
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
