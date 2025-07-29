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
    /// 冲刺攻击模式 - Boss蓄力后高速冲向玩家，冲刺时在路径上生成腐化怪物
    /// </summary>
    public static class Dash
    {
        /// <summary>
        /// 创建冲刺攻击模式
        /// </summary>
        /// <param name="npc">Boss NPC实例</param>
        /// <returns>冲刺攻击模式</returns>
        public static AttackPattern Create(NPC npc)
        {
            return AttackPattern.CreateWeighted(
                "nightmare_dash",
                () => CreateDashBehavior(npc),
                weight: 1.5f,
                cooldown: 8f,
                condition: (targetNpc) =>
                {
                    // 检查是否满足触发条件：受到300伤害或50%概率
                    var enemyBase = targetNpc.ModNPC as EnemyBase;
                    var damageTracker = enemyBase?.GetComponent<DamageTrackingComponent>();

                    // 条件1：受到300伤害
                    if (damageTracker != null && damageTracker.CanTriggerDamageBasedAttack(300f, true))
                    {
                        return true;
                    }

                    // 条件2：50%随机概率
                    if (Main.rand.NextBool(2))
                    {
                        return true;
                    }

                    // 额外条件：玩家距离合适
                    var player = Main.player[targetNpc.target];
                    if (player == null || !player.active)
                        return false;

                    float distance = Vector2.Distance(targetNpc.Center, player.Center);
                    return distance > 200f && distance < 1000f;
                }
            );
        }

        /// <summary>
        /// 创建冲刺攻击行为树
        /// </summary>
        /// <param name="npc">Boss NPC实例</param>
        /// <returns>行为树根节点</returns>
        private static Node CreateDashBehavior(NPC npc)
        {
            return NodeBuilder.Sequence(
                // 1. 开始攻击，设置黑板状态
                NodeBuilder.Do(() =>
                {
                    var blackboard = GetBlackboard(npc);
                    if (blackboard != null)
                    {
                        blackboard.IsCharging = true;
                        blackboard.StartAttack("nightmare_dash", Main.GameUpdateCount / 60f);
                    }
                    return NodeState.Success;
                }),

                // 2. 蓄力阶段
                CreateChargePhase(npc),

                // 3. 冲刺阶段
                CreateDashPhase(npc),

                // 4. 结束攻击，清理状态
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
        /// 创建蓄力阶段
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>蓄力阶段节点</returns>
        private static Node CreateChargePhase(NPC npc)
        {
            return NodeBuilder.Sequence(
                // 向后移动，准备蓄力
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

                    // 计算向后移动的位置
                    Vector2 directionToPlayer = (player.Center - npc.Center).SafeNormalize(Vector2.Zero);
                    Vector2 retreatPosition = npc.Center - directionToPlayer * 300f; // 向后退300像素

                    // 设置移动目标
                    movement.SetTarget(retreatPosition);
                    movement.SetDynamics(2f, 0.9f, 1.2f); // 快速但稳定的移动

                    return NodeState.Success;
                }),

                // 等待移动到位
                NodeBuilder.WaitUntil(() =>
                {
                    var enemyBase = npc.ModNPC as EnemyBase;
                    var movement = enemyBase?.GetComponent<MovementComponent>();
                    return movement?.IsAtTarget(50f) ?? false; // 50像素容差
                }),

                // 蓄力动画和特效
                NodeBuilder.Parallel(
                    // 蓄力进度更新
                    CreateChargeProgressUpdate(npc),

                    // 蓄力持续时间
                    NodeBuilder.WaitSeconds(2f)
                )
            );
        }

        /// <summary>
        /// 创建冲刺循环 - 持续1.5秒向玩家方向冲刺并生成怪物
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>冲刺循环节点</returns>
        private static Node CreateDashLoop(NPC npc)
        {
            return NodeBuilder.Do(() =>
            {
                var blackboard = GetBlackboard(npc);
                if (blackboard == null)
                    return NodeState.Failure;

                var player = Main.player[npc.target];
                if (player == null || !player.active)
                    return NodeState.Failure;

                // 计算冲刺经过的时间
                float dashDuration = 1.5f;
                float elapsed = (Main.GameUpdateCount / 60f) - blackboard.AttackStartTime;

                // 如果冲刺时间结束，返回成功
                if (elapsed >= dashDuration)
                {
                    return NodeState.Success;
                }

                // 计算向玩家的方向
                Vector2 directionToPlayer = (player.Center - npc.Center).SafeNormalize(Vector2.Zero);

                // 设置冲刺速度（直接设置velocity而不是使用MovementComponent）
                float dashSpeed = 18f;
                npc.velocity = directionToPlayer * dashSpeed;

                // 持续生成腐化怪物（每10帧尝试生成一次）
                if (Main.netMode != NetmodeID.MultiplayerClient && Main.GameUpdateCount % 10 == 0 && Main.rand.NextBool(2))
                {
                    Vector2 spawnPosition = npc.Center + new Vector2(
                        Main.rand.NextFloat(-80f, 80f),
                        Main.rand.NextFloat(-50f, 50f)
                    );

                    int spawnedNPC = NPC.NewNPC(
                        npc.GetSource_FromAI(),
                        (int)spawnPosition.X,
                        (int)spawnPosition.Y,
                        NPCID.CorruptSlime
                    );

                    // 设置生成的怪物属性
                    if (spawnedNPC < Main.maxNPCs)
                    {
                        var spawnedMonster = Main.npc[spawnedNPC];
                        spawnedMonster.lifeMax = (int)(spawnedMonster.lifeMax * 0.7f);
                        spawnedMonster.life = spawnedMonster.lifeMax;
                        spawnedMonster.damage = (int)(spawnedMonster.damage * 0.8f);
                    }
                }

                return NodeState.Running;
            });
        }

        /// <summary>
        /// 创建蓄力进度更新
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>蓄力进度更新节点</returns>
        private static Node CreateChargeProgressUpdate(NPC npc)
        {
            return NodeBuilder.Do(() =>
            {
                var blackboard = GetBlackboard(npc);
                if (blackboard != null)
                {
                    // 计算蓄力进度（基于时间）
                    float chargeTime = 2f; // 蓄力总时间
                    float elapsed = (Main.GameUpdateCount / 60f) - blackboard.AttackStartTime;
                    blackboard.ChargeProgress = Math.Min(elapsed / chargeTime, 1f);

                    // 蓄力完成时的特效
                    if (blackboard.ChargeProgress >= 1f)
                    {
                        // 可以在这里添加蓄力完成的特效
                        return NodeState.Success;
                    }
                }
                return NodeState.Running;
            });
        }

        /// <summary>
        /// 创建冲刺阶段
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>冲刺阶段节点</returns>
        private static Node CreateDashPhase(NPC npc)
        {
            return NodeBuilder.Sequence(
                // 开始冲刺
                NodeBuilder.Do(() =>
                {
                    var blackboard = GetBlackboard(npc);
                    if (blackboard != null)
                    {
                        blackboard.IsRushing = true;
                        blackboard.IsCharging = false;
                        blackboard.ChargeProgress = 0f;
                        // 注意：不重复设置 AttackStartTime，保持计时逻辑的纯粹性
                    }
                    return NodeState.Success;
                }),

                // 持续1.5秒的冲刺循环
                CreateDashLoop(npc),

                // 冲刺结束，恢复正常移动
                NodeBuilder.Do(() =>
                {
                    var blackboard = GetBlackboard(npc);
                    if (blackboard != null)
                    {
                        blackboard.IsRushing = false;
                    }

                    // 减速
                    npc.velocity *= 0.3f;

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
