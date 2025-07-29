using System;
using Luxcinder.Content.NPCs;
using Luxcinder.Engine.Systems.AI;
using Luxcinder.Engine.Core.BehaviorTree;
using Luxcinder.Engine.Core.Components;
using Luxcinder.Engine.Core.DataStructures;
using Luxcinder.Engine.Systems.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption.Attacks
{
    /// <summary>
    /// 徘徊射击攻击模式 - Boss在玩家头顶左右徘徊，每次转向时发射三叉弹幕
    /// </summary>
    public static class HoverAndShoot
    {
        /// <summary>
        /// 创建徘徊射击攻击模式
        /// </summary>
        /// <param name="npc">Boss NPC实例</param>
        /// <returns>徘徊射击攻击模式</returns>
        public static AttackPattern Create(NPC npc)
        {
            return AttackPattern.CreateWeighted(
                "hover_and_shoot",
                () => CreateHoverAndShootBehavior(npc),
                weight: 2.0f,
                cooldown: 3f,
                condition: (targetNpc) =>
                {
                    // 检查玩家是否在合理距离内
                    var player = Main.player[targetNpc.target];
                    if (player == null || !player.active)
                        return false;

                    float distance = Vector2.Distance(targetNpc.Center, player.Center);
                    return distance < 800f && distance > 100f;
                }
            );
        }

        /// <summary>
        /// 创建徘徊射击行为树
        /// </summary>
        /// <param name="npc">Boss NPC实例</param>
        /// <returns>行为树根节点</returns>
        private static Node CreateHoverAndShootBehavior(NPC npc)
        {
            return NodeBuilder.Sequence(
                // 1. 开始攻击，设置黑板状态
                NodeBuilder.Do(() =>
                {
                    var blackboard = GetBlackboard(npc);
                    if (blackboard != null)
                    {
                        blackboard.IsCasting = true;
                        blackboard.StartAttack("hover_and_shoot", Main.GameUpdateCount / 60f);
                    }
                    return NodeState.Success;
                }),

                // 2. 徘徊射击循环（重复3次）
                NodeBuilder.Repeat(
                    NodeBuilder.Sequence(
                        // 移动到玩家头顶的随机位置（现在包含等待到达的逻辑）
                        CreateHoverMovement(npc),

                        // 发射三叉弹幕
                        CreateTripleShotAttack(npc),

                        // 短暂等待
                        NodeBuilder.WaitSeconds(0.8f)
                    ),
                    count: 3
                ),

                // 3. 结束攻击，清理黑板状态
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
        /// 创建徘徊移动行为
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>移动行为节点</returns>
        private static Node CreateHoverMovement(NPC npc)
        {
            return NodeBuilder.Sequence(
                // 设置移动目标
                NodeBuilder.Do(() =>
                {
                    var player = Main.player[npc.target];
                    if (player == null || !player.active)
                        return NodeState.Failure;

                    // 获取移动组件
                    var enemyBase = npc.ModNPC as EnemyBase;
                    var movement = enemyBase?.GetComponent<MovementComponent>();
                    if (movement == null)
                        return NodeState.Failure;

                    // 计算玩家头顶的随机位置
                    Vector2 basePosition = player.Center + new Vector2(0, -200); // 玩家头顶200像素
                    float randomOffset = Main.rand.NextFloat(-300f, 300f); // 左右300像素范围内随机
                    Vector2 targetPosition = basePosition + new Vector2(randomOffset, 0);

                    // 设置移动目标和动态参数（平滑移动）
                    movement.SetTarget(targetPosition);
                    movement.SetDynamics(1.5f, 0.8f, 1.0f); // 较快但平滑的移动

                    return NodeState.Success;
                }),

                // 等待到达目标位置
                NodeBuilder.WaitUntil(() =>
                {
                    var enemyBase = npc.ModNPC as EnemyBase;
                    var movement = enemyBase?.GetComponent<MovementComponent>();
                    return movement?.IsAtTarget(50f) ?? false; // 50像素容差
                })
            );
        }

        /// <summary>
        /// 创建三叉弹幕攻击
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>三叉弹幕攻击节点</returns>
        private static Node CreateTripleShotAttack(NPC npc)
        {
            return NodeBuilder.Sequence(
                // 同步随机种子
                NodeBuilder.Do(() =>
                {
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        npc.ai[3] = Main.rand.Next(10000);
                        npc.netUpdate = true;
                    }
                    return NodeState.Success;
                }),

                // 短暂蓄力
                NodeBuilder.WaitSeconds(0.3f),

                // 发射三发弹幕
                NodeBuilder.Do(() =>
                {
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        return NodeState.Success;

                    var player = Main.player[npc.target];
                    if (player == null || !player.active)
                        return NodeState.Success;

                    // 使用同步的随机数
                    var localRand = new Random((int)npc.ai[3]);

                    // 计算朝向玩家的基础方向
                    Vector2 baseDirection = (player.Center - npc.Center).SafeNormalize(Vector2.Zero);

                    // 发射三发弹幕，角度稍有偏差
                    float[] angles = { -0.3f, 0f, 0.3f }; // 左、中、右三个角度

                    for (int i = 0; i < 3; i++)
                    {
                        Vector2 direction = baseDirection.RotatedBy(angles[i]);
                        Vector2 velocity = direction * 8f;

                        // 添加轻微的随机偏移
                        float randomAngle = (float)(localRand.NextDouble() * 2 - 1) * 0.1f;
                        velocity = velocity.RotatedBy(randomAngle);

                        Projectile.NewProjectile(
                            npc.GetSource_FromAI(),
                            npc.Center,
                            velocity,
                            ProjectileID.EyeLaser, // 使用激光弹幕
                            npc.damage / 3, // 伤害为Boss伤害的1/3
                            0f,
                            Main.myPlayer
                        );
                    }

                    return NodeState.Success;
                })
            );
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