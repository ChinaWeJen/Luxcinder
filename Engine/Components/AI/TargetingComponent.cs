using Luxcinder.Engine.Core.Components;
using Microsoft.Xna.Framework;
using Terraria;
using CoreEntity = Luxcinder.Engine.Core.Entity;

namespace Luxcinder.Engine.Systems.AI
{
    /// <summary>
    /// 目标定位组件 - 负责索敌逻辑和目标跟踪，并更新到黑板
    /// </summary>
    public class TargetingComponent : ComponentBase
    {
        /// <summary>
        /// 更新优先级，设置为较高优先级以确保目标数据及时更新
        /// </summary>
        public override int UpdatePriority => 5;

        /// <summary>
        /// 初始化组件
        /// </summary>
        /// <param name="entity">要附加到的Entity</param>
        public override void Initialize(CoreEntity entity)
        {
            base.Initialize(entity);
        }

        /// <summary>
        /// 每帧更新目标数据到黑板
        /// </summary>
        public override void AI()
        {
            if (NPC == null)
                return;

            // 执行索敌逻辑
            if (!NPC.HasValidTarget)
            {
                NPC.TargetClosest(true);
            }

            Player targetPlayer = null;
            Vector2 aimDirection = Vector2.Zero;
            float distanceToTarget = float.MaxValue;
            bool hasValidTarget = false;

            // 获取目标玩家
            if (NPC.target >= 0 && NPC.target < Main.maxPlayers)
            {
                targetPlayer = Main.player[NPC.target];
                
                // 验证目标是否有效
                if (targetPlayer != null && targetPlayer.active && !targetPlayer.dead)
                {
                    hasValidTarget = true;
                    
                    // 计算瞄准方向
                    Vector2 directionToTarget = (targetPlayer.Center - NPC.Center).SafeNormalize(Vector2.Zero);
                    aimDirection = directionToTarget;
                    
                    // 计算距离
                    distanceToTarget = Vector2.Distance(NPC.Center, targetPlayer.Center);
                }
            }

            // 更新到黑板
            Entity.Blackboard.Set("Target", targetPlayer);
            Entity.Blackboard.Set("AimDirection", aimDirection);
            Entity.Blackboard.Set("DistanceToTarget", distanceToTarget);
            Entity.Blackboard.Set("HasValidTarget", hasValidTarget);

            // 设置目标相关状态标记
            if (hasValidTarget && targetPlayer != null)
            {
                Entity.Blackboard.Set("TargetPosition", targetPlayer.Center);
                Entity.Blackboard.Set("TargetVelocity", targetPlayer.velocity);
                Entity.Blackboard.Set("IsTargetClose", distanceToTarget < 200f);
                Entity.Blackboard.Set("IsTargetFar", distanceToTarget > 800f);
                Entity.Blackboard.Set("IsTargetInRange", distanceToTarget >= 200f && distanceToTarget <= 800f);
                
                // 计算目标相对位置
                Vector2 relativePosition = targetPlayer.Center - NPC.Center;
                Entity.Blackboard.Set("TargetRelativePosition", relativePosition);
                
                // 计算目标角度
                float targetAngle = aimDirection.ToRotation();
                Entity.Blackboard.Set("TargetAngle", targetAngle);
                
                // 预测目标位置（基于目标速度）
                Vector2 predictedPosition = targetPlayer.Center + targetPlayer.velocity * 0.5f; // 预测0.5秒后的位置
                Entity.Blackboard.Set("PredictedTargetPosition", predictedPosition);
                
                // 计算到预测位置的方向
                Vector2 directionToPredicted = (predictedPosition - NPC.Center).SafeNormalize(Vector2.Zero);
                Entity.Blackboard.Set("PredictedAimDirection", directionToPredicted);
            }
            else
            {
                // 清除目标相关数据
                Entity.Blackboard.Set<Player>("Target", null);
                Entity.Blackboard.Set("TargetPosition", Vector2.Zero);
                Entity.Blackboard.Set("TargetVelocity", Vector2.Zero);
                Entity.Blackboard.Set("IsTargetClose", false);
                Entity.Blackboard.Set("IsTargetFar", false);
                Entity.Blackboard.Set("IsTargetInRange", false);
                Entity.Blackboard.Set("TargetRelativePosition", Vector2.Zero);
                Entity.Blackboard.Set("TargetAngle", 0f);
                Entity.Blackboard.Set("PredictedTargetPosition", Vector2.Zero);
                Entity.Blackboard.Set("PredictedAimDirection", Vector2.Zero);
            }
        }
    }
}
