using Luxcinder.Engine.Components.AI;
using Luxcinder.Engine.Core.AI.Intents;
using Luxcinder.Engine.Core.BehaviorTree; // 包含 SecondOrderDynamics
using Luxcinder.Engine.Core.Systems;
using Luxcinder.Engine.Core;
using Luxcinder.Engine.Core.ECS;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Engine.Systems
{
    /// <summary>
    /// 移动系统 - 处理具有AIComponent的NPC的移动逻辑
    /// </summary>
    [Requires(typeof(AIComponent))]
    public class MovementSystem : INpcSystem
    {
        private readonly SecondOrderDynamics _sod;

        public MovementSystem(float frequency, float damping, float response)
        {
            _sod = new SecondOrderDynamics(frequency, damping, response);
        }

        public void Initialize(NPC npc)
        {
            _sod.Init(npc.Center);
        }

        public void Update(NPC npc, GameTime gameTime)
        {
            var aiComponent = npc.GetGlobalNPC<EngineGNPC>().GetComponent<AIComponent>();
            if (aiComponent?.CurrentIntent is not MoveToPositionIntent intent)
            {
                // 如果没有移动意图，可以让NPC逐渐停下。
                // 一种简单的方式是让当前位置成为目标。
                UpdateMovement(npc, npc.Center, gameTime);
                return;
            }

            UpdateMovement(npc, intent.TargetPosition, gameTime);
        }

        private void UpdateMovement(NPC npc, Vector2 target, GameTime gameTime)
        {
            // SecondOrderDynamics 返回的是下一帧的理想位置。
            // 为了与Terraria的基于速度的物理引擎集成，
            // 我们计算出要想到达那个理想位置所需要的速度。
            float deltaTime = (float)gameTime.ElapsedGameTime.TotalSeconds;
            Vector2 nextPosition = _sod.Update(deltaTime, target);

            // 计算所需的速度：(目标位置 - 当前位置) / 时间
            // 因为我们是在一帧内完成，所以时间是1个tick，这里直接用差值即可
            Vector2 requiredVelocity = nextPosition - npc.Center;

            npc.velocity = requiredVelocity;
        }

        // 提供一个方法来在需要时重新配置动力学参数
        public void SetDynamics(float frequency, float damping, float response)
        {
            _sod.SetConstants(frequency, damping, response);
        }
    }
}
