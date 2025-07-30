using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Luxcinder.Engine.Core;

namespace Luxcinder.Engine.Core.Components
{
    public interface IComponent
    {
        /// <summary>
        /// 更新优先级，值越小优先级越高，用于确定组件的更新顺序
        /// </summary>
        int UpdatePriority { get; }

        void Initialize(Entity entity);
        void OnSpawn(Terraria.DataStructures.IEntitySource source);
        void AI();
        void PostAI();
        void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor);
        void OnKill();
        void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone);
        void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone);
        // 未来可以根据需要添加更多方法，如Netcode相关方法
    }
}
