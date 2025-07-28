using System;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.Core.Components;
using Luxcinder.Core.BehaviorTree;
using Luxcinder.Core.DataStructures;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Core.Components
{
    /// <summary>
    /// 黑板使用示例 - 展示如何在攻击模式中使用黑板来协调AI和动画
    /// </summary>
    public static class BlackboardExampleAttack
    {
        /// <summary>
        /// 创建蓄力冲刺攻击模式
        /// 展示如何使用黑板来协调蓄力动画和冲刺行为
        /// </summary>
        /// <returns>蓄力冲刺攻击模式</returns>
        public static AttackPattern CreateChargeRushAttack()
        {
            return AttackPattern.CreateWeighted(
                "charge_rush_attack",
                () => CreateChargeRushBehavior(),
                weight: 1.5f,
                cooldown: 8f,
                condition: (npc) => Vector2.Distance(npc.Center, GetTargetPlayer(npc)?.Center ?? Vector2.Zero) > 200f
            );
        }

        /// <summary>
        /// 创建螺旋弹幕攻击模式
        /// 展示如何使用黑板来协调施法动画和弹幕发射
        /// </summary>
        /// <returns>螺旋弹幕攻击模式</returns>
        public static AttackPattern CreateSpiralCastAttack()
        {
            return AttackPattern.CreateWeighted(
                "spiral_cast_attack",
                () => CreateSpiralCastBehavior(),
                weight: 2.0f,
                cooldown: 5f
            );
        }

        #region 行为树创建方法
        /// <summary>
        /// 创建蓄力冲刺行为树
        /// </summary>
        /// <returns>行为树节点</returns>
        private static Node CreateChargeRushBehavior()
        {
            return new SequenceNode(
                // 1. 开始蓄力阶段
                new ActionNode(() =>
                {
                    var blackboard = GetBlackboard();
                    if (blackboard != null)
                    {
                        blackboard.IsCharging = true;
                        blackboard.ChargeProgress = 0f;
                    }
                    return NodeState.Success;
                }),

                // 2. 蓄力过程（2秒）
                new ChargeProgressNode(2f),

                // 3. 开始冲刺
                new ActionNode(() =>
                {
                    var blackboard = GetBlackboard();
                    if (blackboard != null)
                    {
                        blackboard.IsCharging = false;
                        blackboard.IsRushing = true;
                        blackboard.ChargeProgress = 0f;
                    }
                    return NodeState.Success;
                }),

                // 4. 冲刺移动（1秒）
                new RushMovementNode(1f),

                // 5. 结束冲刺
                new ActionNode(() =>
                {
                    var blackboard = GetBlackboard();
                    if (blackboard != null)
                    {
                        blackboard.IsRushing = false;
                    }
                    return NodeState.Success;
                })
            );
        }

        /// <summary>
        /// 创建螺旋施法行为树
        /// </summary>
        /// <returns>行为树节点</returns>
        private static Node CreateSpiralCastBehavior()
        {
            return new SequenceNode(
                // 1. 开始施法
                new ActionNode(() =>
                {
                    var blackboard = GetBlackboard();
                    if (blackboard != null)
                    {
                        blackboard.IsCasting = true;
                    }
                    return NodeState.Success;
                }),

                // 2. 施法准备（0.5秒）
                new WaitFramesNode(30),

                // 3. 发射螺旋弹幕
                new SpiralProjectileNode(),

                // 4. 结束施法
                new ActionNode(() =>
                {
                    var blackboard = GetBlackboard();
                    if (blackboard != null)
                    {
                        blackboard.IsCasting = false;
                    }
                    return NodeState.Success;
                })
            );
        }
        #endregion

        #region 自定义节点类
        /// <summary>
        /// 蓄力进度节点 - 逐渐增加蓄力进度并更新黑板
        /// </summary>
        private class ChargeProgressNode : Node
        {
            private readonly float _chargeDuration;
            private float _elapsedTime;

            public ChargeProgressNode(float chargeDuration)
            {
                _chargeDuration = chargeDuration;
            }

            public override NodeState Evaluate()
            {
                _elapsedTime += 1f / 60f; // 假设60FPS

                var blackboard = GetBlackboard();
                if (blackboard != null)
                {
                    blackboard.ChargeProgress = Math.Min(_elapsedTime / _chargeDuration, 1f);
                }

                if (_elapsedTime >= _chargeDuration)
                {
                    return NodeState.Success;
                }

                return NodeState.Running;
            }

            public override void Reset()
            {
                _elapsedTime = 0f;
                base.Reset();
            }
        }

        /// <summary>
        /// 冲刺移动节点 - 向目标玩家冲刺
        /// </summary>
        private class RushMovementNode : Node
        {
            private readonly float _rushDuration;
            private float _elapsedTime;
            private Vector2 _rushDirection;
            private bool _initialized;

            public RushMovementNode(float rushDuration)
            {
                _rushDuration = rushDuration;
            }

            public override NodeState Evaluate()
            {
                var npc = GetCurrentNPC();
                if (npc == null) return NodeState.Failure;

                if (!_initialized)
                {
                    var targetPlayer = GetTargetPlayer(npc);
                    if (targetPlayer != null)
                    {
                        _rushDirection = (targetPlayer.Center - npc.Center).SafeNormalize(Vector2.Zero);
                        
                        // 更新黑板的瞄准方向
                        var blackboard = GetBlackboard();
                        if (blackboard != null)
                        {
                            blackboard.AimDirection = _rushDirection;
                        }
                    }
                    _initialized = true;
                }

                // 执行冲刺移动
                npc.velocity = _rushDirection * 15f; // 高速冲刺

                _elapsedTime += 1f / 60f;
                if (_elapsedTime >= _rushDuration)
                {
                    npc.velocity *= 0.5f; // 减速
                    return NodeState.Success;
                }

                return NodeState.Running;
            }

            public override void Reset()
            {
                _elapsedTime = 0f;
                _initialized = false;
                base.Reset();
            }
        }

        /// <summary>
        /// 螺旋弹幕节点 - 发射螺旋形弹幕
        /// </summary>
        private class SpiralProjectileNode : Node
        {
            public override NodeState Evaluate()
            {
                var npc = GetCurrentNPC();
                if (npc == null || Main.netMode == NetmodeID.MultiplayerClient)
                    return NodeState.Success;

                // 发射螺旋弹幕
                for (int i = 0; i < 8; i++)
                {
                    float angle = MathHelper.ToRadians(i * 45f + Main.GameUpdateCount * 3f);
                    Vector2 direction = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
                    
                    Projectile.NewProjectile(
                        npc.GetSource_FromAI(),
                        npc.Center,
                        direction * 6f,
                        ProjectileID.EyeLaser,
                        npc.damage / 3,
                        0f,
                        Main.myPlayer
                    );
                }

                return NodeState.Success;
            }
        }
        #endregion

        #region 辅助方法
        /// <summary>
        /// 获取当前NPC（这里需要根据实际情况实现）
        /// </summary>
        /// <returns>当前NPC实例</returns>
        private static NPC GetCurrentNPC()
        {
            // 这里需要根据实际的上下文来获取NPC
            // 在实际使用中，可能需要通过其他方式传递NPC引用
            return null; // 占位符实现
        }

        /// <summary>
        /// 获取黑板实例
        /// </summary>
        /// <returns>黑板实例</returns>
        private static BossBlackboard GetBlackboard()
        {
            var npc = GetCurrentNPC();
            if (npc?.ModNPC is EnemyBase enemyBase)
            {
                var aiController = enemyBase.GetComponent<BossAIControllerComponent>();
                return aiController?.Blackboard;
            }
            return null;
        }

        /// <summary>
        /// 获取目标玩家
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>目标玩家</returns>
        private static Player GetTargetPlayer(NPC npc)
        {
            if (npc?.ModNPC is EnemyBase enemyBase)
            {
                return enemyBase.TargetPlayer;
            }
            return null;
        }
        #endregion
    }
}
