using Microsoft.Xna.Framework;
using Terraria;
using Luxcinder.Engine.Core.Systems;
using Luxcinder.Engine.Core.ECS;
using Luxcinder.Engine.Core;
using Luxcinder.Engine.Components.Test;

namespace Luxcinder.Engine.Systems.Test
{
    /// <summary>
    /// 测试移动系统 - 演示新的ECS架构
    /// 只处理同时拥有TransformComponent和VelocityComponent的NPC
    /// </summary>
    [Requires(typeof(TransformComponent), typeof(VelocityComponent))]
    public class TestMovementSystem : INpcSystem
    {
        public void Update(NPC npc, GameTime gameTime)
        {
            var engineGNPC = npc.GetGlobalNPC<EngineGNPC>();
            
            // 获取所需的组件
            var transform = engineGNPC.GetComponent<TransformComponent>();
            var velocity = engineGNPC.GetComponent<VelocityComponent>();
            
            // 由于系统已经通过RequiresAttribute过滤，这些组件应该存在
            if (transform == null || velocity == null)
                return;
            
            // 计算时间增量
            float deltaTime = (float)gameTime.ElapsedGameTime.TotalSeconds;
            
            // 更新位置和旋转
            transform.Position += velocity.LinearVelocity * deltaTime;
            transform.Rotation += velocity.AngularVelocity * deltaTime;
            
            // 将变换应用到NPC
            npc.Center = transform.Position;
            
            // 可选：添加一些边界检查
            if (transform.Position.X < 0 || transform.Position.X > Main.maxTilesX * 16)
            {
                velocity.LinearVelocity = new Vector2(-velocity.LinearVelocity.X, velocity.LinearVelocity.Y);
            }
            
            if (transform.Position.Y < 0 || transform.Position.Y > Main.maxTilesY * 16)
            {
                velocity.LinearVelocity = new Vector2(velocity.LinearVelocity.X, -velocity.LinearVelocity.Y);
            }
        }
    }
}
