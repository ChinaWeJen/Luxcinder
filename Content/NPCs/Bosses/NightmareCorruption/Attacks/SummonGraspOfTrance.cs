using Luxcinder.Engine.Systems.AI;
using Luxcinder.Engine.Systems.Animation;
using Luxcinder.Engine.Core.BehaviorTree;
using Luxcinder.Engine.Core.DataStructures;
using Luxcinder.Engine.Core.Components;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption.Attacks
{
    /// <summary>
    /// 召唤恍惚之握攻击模式 - Boss基于累计生命值损失召唤骨骼动画驱动的 DazedGrasp NPC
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

                    // 条件：累计损失25%生命值时可以触发（一次性）
                    if (damageTracker != null && damageTracker.CanTriggerOneTimeHealthLossAttack(0.25f))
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
                    // 召唤多个恍惚之握，围绕玩家出现
                    int summonCount = 2; // 召唤2个恍惚之握
                    float radius = 200f; // 围绕玩家的半径

                    for (int i = 0; i < summonCount; i++)
                    {
                        // 计算召唤位置：围绕玩家的圆形分布
                        float angle = (MathHelper.TwoPi / summonCount) * i;
                        Vector2 offset = new Vector2(
                            (float)Math.Cos(angle) * radius,
                            (float)Math.Sin(angle) * radius
                        );
                        Vector2 summonPosition = player.Center + offset;

                        // 确保召唤位置在合理范围内
                        summonPosition.X = MathHelper.Clamp(summonPosition.X, 100f, (Main.maxTilesX - 100) * 16f);
                        summonPosition.Y = MathHelper.Clamp(summonPosition.Y, 100f, (Main.maxTilesY - 100) * 16f);

                        // 生成 DazedGrasp NPC
                        int spawnedNPC = NPC.NewNPC(
                            npc.GetSource_FromAI(),
                            (int)summonPosition.X,
                            (int)summonPosition.Y,
                            ModContent.NPCType<DazedGrasp>()
                        );

                        // 设置生成的NPC属性
                        if (spawnedNPC < Main.maxNPCs)
                        {
                            var summonedNPC = Main.npc[spawnedNPC];

                            // 如果是 DazedGrasp，设置其主人
                            if (summonedNPC.ModNPC is DazedGrasp dazedGrasp)
                            {
                                dazedGrasp.SetMaster(npc);

                                // 立即播放出现动画
                                var skeletalComponent = dazedGrasp.GetComponent<SkeletalAnimationComponent>();
                                if (skeletalComponent != null && skeletalComponent.IsLoaded)
                                {
                                    skeletalComponent.Appear("appear");
                                }
                            }

                            summonedNPC.netUpdate = true;
                        }
                    }

                    // 显示召唤消息
                    Main.NewText("恍惚之握从阴影中浮现...", Color.Purple);

                    // 播放召唤音效
                    Terraria.Audio.SoundEngine.PlaySound(SoundID.NPCDeath6, npc.Center);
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
