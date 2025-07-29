using Luxcinder.Engine.Systems.AI;
using Luxcinder.Engine.Core.BehaviorTree;
using Luxcinder.Engine.Core.Components;
using Luxcinder.Engine.Core.DataStructures;
using Luxcinder.Engine.Systems.Physics;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption.Attacks
{
    /// <summary>
    /// 高速追击攻击模式 - Boss高速追击远距离的玩家
    /// </summary>
    public static class Chase
    {
        /// <summary>
        /// 创建高速追击攻击模式
        /// </summary>
        /// <param name="npc">Boss NPC实例</param>
        /// <returns>高速追击攻击模式</returns>
        public static AttackPattern Create(NPC npc)
        {
            return AttackPattern.CreateWeighted(
                "high_speed_chase",
                () => CreateChaseBehavior(npc),
                weight: 1.5f,
                cooldown: 5f, // 5秒冷却时间
                condition: (targetNpc) =>
                {
                    // 检查玩家距离是否 > 650 像素
                    var player = Main.player[targetNpc.target];
                    if (player == null || !player.active)
                        return false;

                    float distance = Vector2.Distance(targetNpc.Center, player.Center);
                    return distance > 650f;
                }
            );
        }

        /// <summary>
        /// 创建高速追击行为树
        /// </summary>
        /// <param name="npc">Boss NPC实例</param>
        /// <returns>行为树根节点</returns>
        private static Node CreateChaseBehavior(NPC npc)
        {
            return NodeBuilder.Sequence(
                // 1. 开始攻击，设置黑板状态
                NodeBuilder.Do(() =>
                {
                    var blackboard = GetBlackboard(npc);
                    if (blackboard != null)
                    {
                        blackboard.IsRushing = true;
                        blackboard.StartAttack("high_speed_chase", Main.GameUpdateCount / 60f);
                    }
                    return NodeState.Success;
                }),

                // 2. 提升移动速度
                CreateSpeedBoost(npc),

                // 3. 持续追击直到距离 ≤ 320 像素
                CreateChaseLoop(npc),

                // 4. 恢复正常移动速度
                CreateSpeedRestore(npc),

                // 5. 结束攻击，清理状态
                NodeBuilder.Do(() =>
                {
                    var blackboard = GetBlackboard(npc);
                    if (blackboard != null)
                    {
                        blackboard.EndAttack();
                    }
                    return NodeState.Success;
                })
            );
        }

        /// <summary>
        /// 创建速度提升
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>速度提升节点</returns>
        private static Node CreateSpeedBoost(NPC npc)
        {
            return NodeBuilder.Do(() =>
            {
                // 获取移动组件
                var enemyBase = npc.ModNPC as EnemyBase;
                var movement = enemyBase?.GetComponent<MovementComponent>();
                if (movement == null)
                    return NodeState.Failure;

                // 大幅提升移动速度参数
                movement.SetDynamics(
                    frequency: 4f,      // 高频率，快速响应
                    dampingRatio: 0.6f, // 较低阻尼，允许更快的移动
                    responseScale: 2f   // 高响应幅度
                );

                return NodeState.Success;
            });
        }

        /// <summary>
        /// 创建追击循环
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>追击循环节点</returns>
        private static Node CreateChaseLoop(NPC npc)
        {
            return NodeBuilder.Do(() =>
            {
                var player = Main.player[npc.target];
                if (player == null || !player.active)
                    return NodeState.Failure;

                // 获取移动组件
                var enemyBase = npc.ModNPC as EnemyBase;
                var movement = enemyBase?.GetComponent<MovementComponent>();
                if (movement == null)
                    return NodeState.Failure;

                // 计算与玩家的距离
                float distance = Vector2.Distance(npc.Center, player.Center);

                // 如果距离 ≤ 320 像素，追击完成
                if (distance <= 320f)
                {
                    return NodeState.Success;
                }

                // 设置追击目标为玩家当前位置
                movement.SetTarget(player.Center);

                // 更新黑板的瞄准方向
                var blackboard = GetBlackboard(npc);
                if (blackboard != null)
                {
                    Vector2 direction = (player.Center - npc.Center).SafeNormalize(Vector2.Zero);
                    blackboard.AimDirection = direction;
                }

                return NodeState.Running;
            });
        }

        /// <summary>
        /// 创建速度恢复
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>速度恢复节点</returns>
        private static Node CreateSpeedRestore(NPC npc)
        {
            return NodeBuilder.Do(() =>
            {
                // 获取移动组件
                var enemyBase = npc.ModNPC as EnemyBase;
                var movement = enemyBase?.GetComponent<MovementComponent>();
                if (movement == null)
                    return NodeState.Failure;

                // 恢复正常移动参数
                movement.SetDynamics(
                    frequency: 2f,      // 正常频率
                    dampingRatio: 0.7f, // 正常阻尼
                    responseScale: 1f   // 正常响应幅度
                );

                // 清理黑板状态
                var blackboard = GetBlackboard(npc);
                if (blackboard != null)
                {
                    blackboard.IsRushing = false;
                }

                return NodeState.Success;
            });
        }

        #region 辅助方法
        /// <summary>
        /// 获取Boss黑板
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>Boss黑板</returns>
        private static BossBlackboard GetBlackboard(NPC npc)
        {
            if (npc?.ModNPC is EnemyBase enemyBase)
            {
                var aiController = enemyBase.GetComponent<BossAIControllerComponent>();
                return aiController?.Blackboard;
            }
            return null;
        }
        #endregion
    }
}
