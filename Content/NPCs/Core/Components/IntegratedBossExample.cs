using System;
using Luxcinder.Core.AI.FSM;
using Luxcinder.Core.BehaviorTree;
using Luxcinder.Core.Components;
using Luxcinder.Core.DataStructures;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Core.Components
{
    /// <summary>
    /// 集成Boss示例 - 展示如何使用新的战斗状态与阶段管理系统
    /// </summary>
    public class IntegratedBossExample : BossBase
    {
        private StateMachineComponent _stateMachine;
        private PhaseManagerComponent _phaseManager;
        private BehaviorTreeComponent _behaviorTree;
        private BossAIControllerComponent _aiController;

        public override void SetDefaults()
        {
            NPC.width = 100;
            NPC.height = 100;
            NPC.lifeMax = 5000;
            NPC.damage = 60;
            NPC.defense = 20;
            NPC.knockBackResist = 0f;
            NPC.noGravity = true;
            NPC.noTileCollide = false;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.aiStyle = -1;
            NPC.boss = true;
        }

        public override void InitializeComponents()
        {
            base.InitializeComponents();

            // 1. 添加基础组件
            _stateMachine = AddComponent<StateMachineComponent>();
            _phaseManager = AddComponent<PhaseManagerComponent>();
            _behaviorTree = AddComponent<BehaviorTreeComponent>();

            // 2. 添加动画组件（会自动响应黑板状态）
            AddComponent<AnimationComponent>();

            // 3. 设置阶段数据
            SetupPhases();

            // 4. 设置状态机
            SetupStateMachine();

            // 5. 添加AI控制器（必须最后添加，因为它需要获取其他组件的引用）
            _aiController = AddComponent<BossAIControllerComponent>();
        }

        private void SetupPhases()
        {
            // 阶段 0: 生成阶段
            var spawnPhase = new BossPhase(0, "Spawn Phase");
            spawnPhase.DefaultBehavior = () => CreateIdleBehavior();
            spawnPhase.TransitionCondition = (npc) => 1; // 自动转换到阶段1
            spawnPhase.MinDurationSeconds = 2f; // 最少持续2秒
            _phaseManager.RegisterPhase(spawnPhase);

            // 阶段 1: 第一战斗阶段
            var phase1 = new BossPhase(1, "Phase 1");
            phase1.DefaultBehavior = () => CreateIdleBehavior();
            phase1.TransitionCondition = (npc) => npc.life <= npc.lifeMax * 0.5f ? 2 : -1;
            phase1.SelectionStrategy = AttackSelectionStrategy.WeightedRandom;
            phase1.MinDurationSeconds = 5f;

            // 添加攻击模式
            phase1.AddAttacks(
                CreateShootAttack(),
                CreateRushAttack()
            );
            _phaseManager.RegisterPhase(phase1);

            // 阶段 2: 第二战斗阶段
            var phase2 = new BossPhase(2, "Phase 2");
            phase2.DefaultBehavior = () => CreateIdleBehavior();
            phase2.TransitionCondition = (npc) => -1; // 不会自动转换
            phase2.SelectionStrategy = AttackSelectionStrategy.WeightedRandom;
            phase2.OnEnterPhase = (npc) =>
            {
                Main.NewText("Boss enters Phase 2!", Microsoft.Xna.Framework.Color.Red);
                npc.noGravity = false; // 第二阶段受重力影响
            };

            // 添加更强的攻击模式
            phase2.AddAttacks(
                CreateShootAttack(),
                CreateRushAttack(),
                CreateSpiralAttack()
            );
            _phaseManager.RegisterPhase(phase2);
        }

        private void SetupStateMachine()
        {
            // 注册状态
            _stateMachine.RegisterState(new SpawnState());
            _stateMachine.RegisterState(new FightingState());
            _stateMachine.RegisterState(new DeathState());

            // 设置初始状态
            _stateMachine.SetInitialState<SpawnState>();
        }

        #region 攻击模式创建方法
        private AttackPattern CreateShootAttack()
        {
            return AttackPattern.CreateWeighted(
                "shoot_laser",
                () => CreateShootBehavior(),
                weight: 2.0f,
                cooldown: 3f,
                condition: (npc) => Vector2.Distance(npc.Center, TargetPlayer?.Center ?? Vector2.Zero) < 800f
            );
        }

        private AttackPattern CreateRushAttack()
        {
            return AttackPattern.CreateWeighted(
                "rush_attack",
                () => CreateRushBehavior(),
                weight: 1.5f,
                cooldown: 5f,
                condition: (npc) => Vector2.Distance(npc.Center, TargetPlayer?.Center ?? Vector2.Zero) > 200f
            );
        }

        private AttackPattern CreateSpiralAttack()
        {
            return AttackPattern.CreateWeighted(
                "spiral_attack",
                () => CreateSpiralBehavior(),
                weight: 1.0f,
                cooldown: 8f
            );
        }
        #endregion

        #region 行为树创建方法
        private Node CreateIdleBehavior()
        {
            // 简单的空闲行为：缓慢移动到玩家附近
            return new ActionNode(() =>
            {
                if (TargetPlayer != null)
                {
                    Vector2 direction = (TargetPlayer.Center - NPC.Center).SafeNormalize(Vector2.Zero);
                    NPC.velocity = direction * 1f;
                }
                return NodeState.Success;
            });
        }

        private Node CreateShootBehavior()
        {
            return new SequenceNode(
                // 1. 开始施法，更新黑板状态
                new ActionNode(() =>
                {
                    var blackboard = _aiController?.Blackboard;
                    if (blackboard != null && TargetPlayer != null)
                    {
                        blackboard.IsCasting = true;
                        blackboard.SetAimTarget(NPC.Center, TargetPlayer.Center);
                    }
                    return NodeState.Success;
                }),

                // 2. 施法准备时间
                new WaitFramesNode(20), // 0.33秒准备时间

                // 3. 发射弹幕
                new ActionNode(() =>
                {
                    if (TargetPlayer != null && Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        Vector2 direction = (TargetPlayer.Center - NPC.Center).SafeNormalize(Vector2.Zero);
                        Projectile.NewProjectile(
                            NPC.GetSource_FromAI(),
                            NPC.Center,
                            direction * 8f,
                            ProjectileID.EyeLaser,
                            NPC.damage / 3,
                            0f,
                            Main.myPlayer
                        );
                    }
                    return NodeState.Success;
                }),

                // 4. 结束施法
                new ActionNode(() =>
                {
                    var blackboard = _aiController?.Blackboard;
                    if (blackboard != null)
                    {
                        blackboard.IsCasting = false;
                    }
                    return NodeState.Success;
                })
            );
        }

        private Node CreateRushBehavior()
        {
            return new SequenceNode(
                // 1. 开始冲刺，更新黑板状态
                new ActionNode(() =>
                {
                    var blackboard = _aiController?.Blackboard;
                    if (blackboard != null && TargetPlayer != null)
                    {
                        blackboard.IsRushing = true;
                        blackboard.SetAimTarget(NPC.Center, TargetPlayer.Center);
                    }
                    return NodeState.Success;
                }),

                // 2. 执行冲刺移动
                new ActionNode(() =>
                {
                    if (TargetPlayer != null)
                    {
                        Vector2 direction = (TargetPlayer.Center - NPC.Center).SafeNormalize(Vector2.Zero);
                        NPC.velocity = direction * 8f; // 提高冲刺速度
                    }
                    return NodeState.Success;
                }),

                // 3. 等待一段时间
                new WaitFramesNode(30), // 0.5秒

                // 4. 结束冲刺，清理黑板状态
                new ActionNode(() =>
                {
                    var blackboard = _aiController?.Blackboard;
                    if (blackboard != null)
                    {
                        blackboard.IsRushing = false;
                    }
                    NPC.velocity *= 0.3f; // 减速
                    return NodeState.Success;
                })
            );
        }

        private Node CreateSpiralBehavior()
        {
            return new ActionNode(() =>
            {
                if (TargetPlayer != null && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    // 发射螺旋弹幕
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = MathHelper.ToRadians(i * 45f + Main.GameUpdateCount * 2f);
                        Vector2 direction = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
                        Projectile.NewProjectile(
                            NPC.GetSource_FromAI(),
                            NPC.Center,
                            direction * 5f,
                            ProjectileID.EyeLaser,
                            NPC.damage / 4,
                            0f,
                            Main.myPlayer
                        );
                    }
                }
                return NodeState.Success;
            });
        }
        #endregion

        #region 状态类
        private class SpawnState : IState
        {
            private int _spawnTimer;
            private const int SpawnDuration = 120; // 2秒

            public void OnEnter(NPC npc)
            {
                _spawnTimer = 0;
                npc.velocity = Vector2.Zero;
            }

            public void OnExit(NPC npc) { }

            public Type Update(NPC npc)
            {
                _spawnTimer++;
                if (_spawnTimer >= SpawnDuration)
                {
                    return typeof(FightingState);
                }
                return null;
            }
        }

        private class DeathState : IState
        {
            public void OnEnter(NPC npc)
            {
                npc.velocity = Vector2.Zero;
            }

            public void OnExit(NPC npc) { }

            public Type Update(NPC npc)
            {
                // 死亡逻辑
                return null;
            }
        }
        #endregion
    }
}
