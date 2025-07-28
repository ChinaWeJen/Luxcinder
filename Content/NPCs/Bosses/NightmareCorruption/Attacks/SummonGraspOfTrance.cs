using Luxcinder.Content.NPCs.Core.Components;
using Luxcinder.Core.BehaviorTree;
using Luxcinder.Core.DataStructures;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption.Attacks
{
    /// <summary>
    /// 召唤恍惚之握攻击模式 - Boss基于累计生命值损失召唤GraspOfTrance NPC
    /// </summary>
    public static class SummonGraspOfTrance
    {
        /// <summary>
        /// 创建召唤恍惚之握攻击模式
        /// </summary>
        /// <param name="npc">Boss NPC实例</param>
        /// <returns>召唤恍惚之握攻击模式</returns>
        public static AttackPattern Create(NPC npc)
        {
            return AttackPattern.CreateWeighted(
                "summon_grasp_of_trance",
                () => CreateSummonBehavior(npc),
                weight: 1.0f,
                cooldown: 15f, // 15秒冷却时间，防止频繁召唤
                condition: (targetNpc) =>
                {
                    // 检查Boss累计损失的生命值百分比
                    var enemyBase = targetNpc.ModNPC as EnemyBase;
                    var damageTracker = enemyBase?.GetComponent<DamageTrackingComponent>();

                    // 条件：累计损失25%生命值时可以触发
                    if (damageTracker != null && damageTracker.CanTriggerHealthLossBasedAttack(0.25f))
                    {
                        return true;
                    }

                    return false;
                }
            );
        }

        /// <summary>
        /// 创建召唤恍惚之握行为树
        /// </summary>
        /// <param name="npc">Boss NPC实例</param>
        /// <returns>行为树根节点</returns>
        private static Node CreateSummonBehavior(NPC npc)
        {
            return NodeBuilder.Sequence(
                // 1. 开始攻击，设置黑板状态
                NodeBuilder.Do(() =>
                {
                    var blackboard = GetBlackboard(npc);
                    if (blackboard != null)
                    {
                        blackboard.IsCasting = true;
                        blackboard.StartAttack("summon_grasp_of_trance", Main.GameUpdateCount / 60f);
                    }
                    return NodeState.Success;
                }),

                // 2. 召唤准备阶段 - 短暂蓄力
                NodeBuilder.Do(() =>
                {
                    var blackboard = GetBlackboard(npc);
                    if (blackboard != null)
                    {
                        blackboard.IsCharging = true;
                        blackboard.ChargeProgress = 0f;
                    }
                    return NodeState.Success;
                }),

                // 3. 蓄力过程
                CreateChargingProcess(npc),

                // 4. 执行召唤
                CreateSummonExecution(npc),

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
        /// 创建蓄力过程
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>蓄力过程节点</returns>
        private static Node CreateChargingProcess(NPC npc)
        {
            return NodeBuilder.Do(() =>
            {
                var blackboard = GetBlackboard(npc);
                if (blackboard == null)
                    return NodeState.Failure;

                // 计算蓄力进度
                float chargeTime = 1.5f; // 1.5秒蓄力时间
                float elapsed = (Main.GameUpdateCount / 60f) - blackboard.AttackStartTime;
                blackboard.ChargeProgress = Math.Min(elapsed / chargeTime, 1f);

                // 蓄力完成
                if (blackboard.ChargeProgress >= 1f)
                {
                    blackboard.IsCharging = false;
                    return NodeState.Success;
                }

                return NodeState.Running;
            });
        }

        /// <summary>
        /// 创建召唤执行
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>召唤执行节点</returns>
        private static Node CreateSummonExecution(NPC npc)
        {
            return NodeBuilder.Do(() =>
            {
                var player = Main.player[npc.target];
                if (player == null || !player.active)
                    return NodeState.Failure;

                // 只在服务器端执行召唤逻辑
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    // 计算召唤位置：玩家下方1000像素
                    Vector2 summonPosition = player.Center + new Vector2(0, 1000f);

                    // 检查是否有合适的地面位置
                    // 如果下方1000像素处没有地面，则寻找最近的地面
                    int tileX = (int)(summonPosition.X / 16);
                    int tileY = (int)(summonPosition.Y / 16);
                    
                    // 向下搜索地面
                    for (int y = tileY; y < Main.maxTilesY - 10; y++)
                    {
                        if (WorldGen.SolidTile(tileX, y))
                        {
                            summonPosition.Y = y * 16 - 50; // 在地面上方50像素
                            break;
                        }
                    }

                    // 生成GraspOfTrance NPC
                    // 注意：这里使用NPCID.CorruptSlime作为占位符，实际应该使用GraspOfTrance的NPC ID
                    // 当GraspOfTrance NPC类型可用时，需要替换为正确的ID
                    int spawnedNPC = NPC.NewNPC(
                        npc.GetSource_FromAI(),
                        (int)summonPosition.X,
                        (int)summonPosition.Y,
                        NPCID.CorruptSlime // TODO: 替换为GraspOfTrance的实际NPC ID
                    );

                    // 设置生成的NPC属性
                    if (spawnedNPC < Main.maxNPCs)
                    {
                        var summonedNPC = Main.npc[spawnedNPC];
                        summonedNPC.lifeMax = (int)(summonedNPC.lifeMax * 1.5f); // 增强生命值
                        summonedNPC.life = summonedNPC.lifeMax;
                        summonedNPC.damage = (int)(summonedNPC.damage * 1.2f); // 增强伤害
                        
                        // 设置AI参数，让召唤物知道它的Boss和目标
                        summonedNPC.ai[0] = npc.whoAmI; // Boss的索引
                        summonedNPC.ai[1] = player.whoAmI; // 目标玩家的索引
                        
                        summonedNPC.netUpdate = true;
                    }

                    // 显示召唤消息
                    Main.NewText("The corruption reaches from below...", Color.DarkGreen);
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
