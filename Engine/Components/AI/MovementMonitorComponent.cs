using Luxcinder.Engine.Core.Components;
using Microsoft.Xna.Framework;
using Terraria;
using CoreEntity = Luxcinder.Engine.Core.Entity;

namespace Luxcinder.Engine.Systems.AI
{
    /// <summary>
    /// 移动监视组件 - 负责监控NPC的移动状态并更新到黑板
    /// </summary>
    public class MovementMonitorComponent : ComponentBase
    {
        /// <summary>
        /// 上一帧的位置，用于计算移动方向
        /// </summary>
        private Vector2 _lastPosition;

        /// <summary>
        /// 更新优先级，设置为较高优先级以确保移动数据及时更新
        /// </summary>
        public override int UpdatePriority => 15;

        /// <summary>
        /// 初始化组件
        /// </summary>
        /// <param name="entity">要附加到的Entity</param>
        public override void Initialize(CoreEntity entity)
        {
            base.Initialize(entity);
            
            // 初始化上一帧位置
            if (NPC != null)
            {
                _lastPosition = NPC.Center;
            }
        }

        /// <summary>
        /// 每帧更新移动数据到黑板
        /// </summary>
        public override void AI()
        {
            if (NPC == null)
                return;

            // 获取当前速度
            Vector2 velocity = NPC.velocity;
            Vector2 currentPosition = NPC.Center;

            // 计算移动方向（基于速度）
            Vector2 movementDirection = velocity.SafeNormalize(Vector2.Zero);

            // 计算实际移动方向（基于位置变化）
            Vector2 actualMovementDirection = (currentPosition - _lastPosition).SafeNormalize(Vector2.Zero);

            // 计算速度相关数据
            float speed = velocity.Length();
            float maxSpeed = 10f; // 可以根据NPC类型调整
            float speedPercentage = maxSpeed > 0 ? MathHelper.Clamp(speed / maxSpeed, 0f, 1f) : 0f;

            // 更新到黑板
            Entity.Blackboard.Set("MovementVelocity", velocity);
            Entity.Blackboard.Set("MovementDirection", movementDirection);
            Entity.Blackboard.Set("ActualMovementDirection", actualMovementDirection);
            Entity.Blackboard.Set("CurrentPosition", currentPosition);
            Entity.Blackboard.Set("LastPosition", _lastPosition);
            Entity.Blackboard.Set("Speed", speed);
            Entity.Blackboard.Set("SpeedPercentage", speedPercentage);

            // 设置移动状态标记
            Entity.Blackboard.Set("IsMoving", speed > 0.1f);
            Entity.Blackboard.Set("IsMovingFast", speedPercentage > 0.7f);
            Entity.Blackboard.Set("IsStationary", speed < 0.05f);

            // 计算移动趋势
            bool isAccelerating = speed > Entity.Blackboard.Get<float>("PreviousSpeed", 0f);
            Entity.Blackboard.Set("IsAccelerating", isAccelerating);
            Entity.Blackboard.Set("PreviousSpeed", speed);

            // 更新上一帧位置
            _lastPosition = currentPosition;
        }
    }
}
