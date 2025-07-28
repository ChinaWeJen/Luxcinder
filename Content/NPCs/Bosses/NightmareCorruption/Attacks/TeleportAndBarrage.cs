using Luxcinder.Content.NPCs.Core.Components;
using Luxcinder.Core.BehaviorTree;
using Luxcinder.Core.DataStructures;
using Microsoft.Xna.Framework;
using System;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption.Attacks
{
    /// <summary>
    /// 传送弹幕攻击模式 - Boss传送到玩家附近并发射连续弹幕
    /// </summary>
    public static class TeleportAndBarrage
    {
        /// <summary>
        /// 创建传送弹幕攻击模式
        /// </summary>
        /// <param name="npc">Boss NPC实例</param>
        /// <returns>传送弹幕攻击模式</returns>
        public static AttackPattern Create(NPC npc)
        {
            return AttackPattern.CreateWeighted(
                "teleport_and_barrage",
                () => CreateTeleportBarrageBehavior(npc),
                weight: 1.8f,
                cooldown: 8f, // 8秒冷却时间
                condition: (targetNpc) =>
                {
                    // 仅当玩家距离Boss超过600像素时才可选中
                    var player = Main.player[targetNpc.target];
                    if (player == null || !player.active)
                        return false;

                    float distance = Vector2.Distance(targetNpc.Center, player.Center);
                    return distance > 600f;
                }
            );
        }

        /// <summary>
        /// 创建传送弹幕行为树
        /// </summary>
        /// <param name="npc">Boss NPC实例</param>
        /// <returns>行为树根节点</returns>
        private static Node CreateTeleportBarrageBehavior(NPC npc)
        {
            return NodeBuilder.Sequence(
                // 1. 开始攻击，设置黑板状态
                NodeBuilder.Do(() =>
                {
                    var blackboard = GetBlackboard(npc);
                    if (blackboard != null)
                    {
                        blackboard.StartAttack("teleport_and_barrage", Main.GameUpdateCount / 60f);
                    }
                    return NodeState.Success;
                }),

                // 2. 准备传送
                CreateTeleportPreparation(npc),

                // 3. 选择传送点
                CreateTeleportTargetSelection(npc),

                // 4. 执行传送
                CreateTeleportExecution(npc),

                // 5. 发射弹幕
                CreateBarragePhase(npc),

                // 6. 清理状态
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
        /// 创建传送准备阶段
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>传送准备节点</returns>
        private static Node CreateTeleportPreparation(NPC npc)
        {
            return NodeBuilder.Sequence(
                // 设置传送状态
                NodeBuilder.Do(() =>
                {
                    var blackboard = GetBlackboard(npc);
                    if (blackboard != null)
                    {
                        blackboard.IsTeleporting = true;
                    }
                    return NodeState.Success;
                }),

                // 传送准备延迟（0.8秒）
                NodeBuilder.WaitSeconds(0.8f)
            );
        }

        /// <summary>
        /// 创建传送目标选择
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>传送目标选择节点</returns>
        private static Node CreateTeleportTargetSelection(NPC npc)
        {
            return NodeBuilder.Do(() =>
            {
                var player = Main.player[npc.target];
                if (player == null || !player.active)
                    return NodeState.Failure;

                var blackboard = GetBlackboard(npc);
                if (blackboard == null)
                    return NodeState.Failure;

                // 在玩家周围半径300-400像素的圆环上选择传送点
                Vector2 teleportTarget = FindValidTeleportPosition(player.Center, 300f, 400f);
                
                // 将传送目标存储在黑板中
                blackboard.AimDirection = teleportTarget; // 临时使用AimDirection存储传送目标

                return NodeState.Success;
            });
        }

        /// <summary>
        /// 创建传送执行
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>传送执行节点</returns>
        private static Node CreateTeleportExecution(NPC npc)
        {
            return NodeBuilder.Sequence(
                // 短暂延迟
                NodeBuilder.WaitSeconds(0.2f),

                // 执行传送
                NodeBuilder.Do(() =>
                {
                    var blackboard = GetBlackboard(npc);
                    if (blackboard == null)
                        return NodeState.Failure;

                    // 从黑板获取传送目标位置
                    Vector2 teleportTarget = blackboard.AimDirection;

                    // 执行传送
                    npc.Center = teleportTarget;
                    npc.velocity = Vector2.Zero; // 清除速度

                    // 传送完成，清除传送状态
                    blackboard.IsTeleporting = false;

                    // 网络同步
                    if (Main.netMode != NetmodeID.SinglePlayer)
                    {
                        npc.netUpdate = true;
                    }

                    return NodeState.Success;
                })
            );
        }

        /// <summary>
        /// 创建弹幕阶段
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>弹幕阶段节点</returns>
        private static Node CreateBarragePhase(NPC npc)
        {
            return NodeBuilder.Sequence(
                // 进入射击姿态
                NodeBuilder.Do(() =>
                {
                    var blackboard = GetBlackboard(npc);
                    if (blackboard != null)
                    {
                        blackboard.IsCasting = true;
                    }
                    return NodeState.Success;
                }),

                // 连续发射5发弹幕
                NodeBuilder.Repeat(
                    NodeBuilder.Sequence(
                        // 发射单发弹幕
                        CreateSingleProjectile(npc),
                        
                        // 等待0.3秒间隔
                        NodeBuilder.WaitSeconds(0.3f)
                    ),
                    count: 5
                ),

                // 结束射击姿态
                NodeBuilder.Do(() =>
                {
                    var blackboard = GetBlackboard(npc);
                    if (blackboard != null)
                    {
                        blackboard.IsCasting = false;
                    }
                    return NodeState.Success;
                })
            );
        }

        /// <summary>
        /// 创建单发弹幕
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>单发弹幕节点</returns>
        private static Node CreateSingleProjectile(NPC npc)
        {
            return NodeBuilder.Do(() =>
            {
                var player = Main.player[npc.target];
                if (player == null || !player.active)
                    return NodeState.Failure;

                // 只在服务器端发射弹幕
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    // 计算向玩家的方向
                    Vector2 direction = (player.Center - npc.Center).SafeNormalize(Vector2.Zero);
                    
                    // 添加轻微的随机偏移
                    float randomAngle = Main.rand.NextFloat(-0.2f, 0.2f);
                    direction = direction.RotatedBy(randomAngle);

                    // 发射弹幕
                    float projectileSpeed = 8f;
                    Vector2 velocity = direction * projectileSpeed;

                    Projectile.NewProjectile(
                        npc.GetSource_FromAI(),
                        npc.Center,
                        velocity,
                        ProjectileID.DemonScythe,
                        npc.damage / 3, // 降低伤害，因为是连续攻击
                        0f,
                        Main.myPlayer
                    );
                }

                return NodeState.Success;
            });
        }

        #region 辅助方法
        /// <summary>
        /// 寻找有效的传送位置
        /// </summary>
        /// <param name="playerCenter">玩家中心位置</param>
        /// <param name="minRadius">最小半径</param>
        /// <param name="maxRadius">最大半径</param>
        /// <returns>有效的传送位置</returns>
        private static Vector2 FindValidTeleportPosition(Vector2 playerCenter, float minRadius, float maxRadius)
        {
            const int maxAttempts = 20;
            
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                // 在圆环内随机选择角度和半径
                float angle = Main.rand.NextFloat(0f, MathHelper.TwoPi);
                float radius = Main.rand.NextFloat(minRadius, maxRadius);
                
                Vector2 offset = new Vector2(
                    (float)Math.Cos(angle) * radius,
                    (float)Math.Sin(angle) * radius
                );
                
                Vector2 candidatePosition = playerCenter + offset;
                
                // 检查位置是否有效（不在实心物块内）
                if (IsValidTeleportPosition(candidatePosition))
                {
                    return candidatePosition;
                }
            }
            
            // 如果找不到有效位置，返回玩家上方的默认位置
            return playerCenter + new Vector2(0, -350f);
        }

        /// <summary>
        /// 检查传送位置是否有效
        /// </summary>
        /// <param name="position">要检查的位置</param>
        /// <returns>位置是否有效</returns>
        private static bool IsValidTeleportPosition(Vector2 position)
        {
            // 转换为瓦片坐标
            int tileX = (int)(position.X / 16);
            int tileY = (int)(position.Y / 16);
            
            // 检查边界
            if (tileX < 0 || tileX >= Main.maxTilesX || tileY < 0 || tileY >= Main.maxTilesY)
                return false;
            
            // 检查Boss大小范围内是否有实心物块
            int checkRadius = 3; // 检查3x3区域
            for (int x = tileX - checkRadius; x <= tileX + checkRadius; x++)
            {
                for (int y = tileY - checkRadius; y <= tileY + checkRadius; y++)
                {
                    if (x >= 0 && x < Main.maxTilesX && y >= 0 && y < Main.maxTilesY)
                    {
                        if (WorldGen.SolidTile(x, y))
                        {
                            return false;
                        }
                    }
                }
            }
            
            return true;
        }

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
