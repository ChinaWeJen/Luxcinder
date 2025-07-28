using System;
using Luxcinder.Content.NPCs.Bosses.NightmareCorruption.Attacks;
using Luxcinder.Content.NPCs.Core;
using Luxcinder.Content.NPCs.Core.Components;
using Luxcinder.Core.AI.FSM;
using Luxcinder.Core.BehaviorTree;
using Luxcinder.Core.Components;
using Luxcinder.Core.DataStructures;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption
{
    /// <summary>
    /// NightmareCorruption Boss - 使用新框架的组件化AI系统
    /// </summary>
    public class NightmareCorruption : BossBase
    {
        #region 组件引用
        private StateMachineComponent _stateMachine;
        private PhaseManagerComponent _phaseManager;
        private BehaviorTreeComponent _behaviorTree;
        private AnimationComponent _animation;
        private BossAIControllerComponent _aiController;
        private DamageTrackingComponent _damageTracker;
        #endregion

        #region tModLoader生命周期
        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[NPC.type] = 1; // 单帧贴图，后续可以根据需要调整
        }

        public override void SetDefaults()
        {
            // 基本属性
            NPC.width = 120;
            NPC.height = 120;
            NPC.lifeMax = 8000;
            NPC.damage = 80;
            NPC.defense = 25;
            NPC.knockBackResist = 0f;

            // Boss特性
            NPC.boss = true;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.aiStyle = -1; // 使用自定义AI

            // 音效
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;

            // 其他属性
            NPC.value = Item.buyPrice(0, 5, 0, 0); // 5金币价值
        }
        #endregion

        #region 组件初始化
        public override void InitializeComponents()
        {
            base.InitializeComponents();

            // 1. 添加核心AI组件（顺序很重要）
            _stateMachine = AddComponent<StateMachineComponent>();
            _phaseManager = AddComponent<PhaseManagerComponent>();
            _behaviorTree = AddComponent<BehaviorTreeComponent>();

            // 2. 添加动画和跟踪组件
            _animation = AddComponent<AnimationComponent>();
            _damageTracker = AddComponent<DamageTrackingComponent>();

            // 3. 设置阶段数据
            SetupPhases();

            // 4. 设置状态机
            SetupStateMachine();

            // 5. 添加AI控制器（必须最后添加，因为它需要获取其他组件的引用）
            _aiController = AddComponent<BossAIControllerComponent>();
        }
        #endregion

        #region 阶段配置
        private void SetupPhases()
        {
            // 阶段 0: 生成阶段
            var spawnPhase = new BossPhase(0, "The Awakening");
            spawnPhase.DefaultBehavior = () => CreateIdleBehavior();
            spawnPhase.TransitionCondition = (npc) => 1; // 自动转换到阶段1
            spawnPhase.MinDurationSeconds = 3f; // 最少持续3秒
            spawnPhase.OnEnterPhase = (npc) =>
            {
                // 生成阶段的特殊效果
                npc.velocity = Vector2.Zero;
            };
            _phaseManager.RegisterPhase(spawnPhase);

            // 阶段 1: 第一战斗阶段 "The Waking Dread"
            var phase1 = new BossPhase(1, "The Waking Dread");
            phase1.DefaultBehavior = () => CreateIdleBehavior();
            phase1.TransitionCondition = (npc) => npc.life <= npc.lifeMax * 0.5f ? 2 : -1;
            phase1.SelectionStrategy = AttackSelectionStrategy.WeightedRandom;
            phase1.MinDurationSeconds = 5f;
            phase1.OnEnterPhase = (npc) =>
            {
                Main.NewText("The nightmare begins to stir...", Color.DarkRed);
            };

            // 添加第一阶段攻击模式
            phase1.AddAttacks(
                HoverAndShoot.Create(NPC),
                Dash.Create(NPC),
                SummonGraspOfTrance.Create(NPC),
                Chase.Create(NPC),
                TeleportAndBarrage.Create(NPC)
            );
            _phaseManager.RegisterPhase(phase1);

            // 阶段 2: 第二战斗阶段 "Writhing Chaos"
            var phase2 = new BossPhase(2, "Writhing Chaos");
            phase2.DefaultBehavior = () => CreateIdleBehavior();
            phase2.TransitionCondition = (npc) => -1; // 不会自动转换，战斗到死
            phase2.SelectionStrategy = AttackSelectionStrategy.WeightedRandom;
            phase2.MinDurationSeconds = 3f;
            phase2.OnEnterPhase = (npc) =>
            {
                Main.NewText("The corruption writhes in fury!", Color.Purple);
                // 第二阶段的特殊效果
                _animation?.ApplyShake(5f, 2f); // 强烈抖动效果
            };

            // TODO: 在后续任务中添加更强的攻击模式
            // phase2.AddAttacks(
            //     CreateShadowBoltAttack(),
            //     CreateCorruptionWaveAttack(),
            //     CreateNightmareTentacleAttack(),
            //     CreateVoidRiftAttack()
            // );
            _phaseManager.RegisterPhase(phase2);
        }
        #endregion

        #region 状态机配置
        private void SetupStateMachine()
        {
            // 注册宏观状态
            _stateMachine.RegisterState(new SpawningState(this));
            _stateMachine.RegisterState(new FightingState()); // 使用通用的战斗状态
            _stateMachine.RegisterState(new DyingState(this));

            // 设置初始状态
            _stateMachine.SetInitialState<SpawningState>();
        }
        #endregion

        #region 占位行为方法
        /// <summary>
        /// 创建空闲行为（占位）
        /// </summary>
        private Node CreateIdleBehavior()
        {
            // TODO: 在后续任务中实现具体的空闲行为
            // 目前返回一个简单的等待节点
            return NodeBuilder.WaitSeconds(1f);
        }
        #endregion

        #region 自定义状态类
        /// <summary>
        /// 生成状态 - Boss出现时的初始状态
        /// </summary>
        private class SpawningState : IState
        {
            private readonly NightmareCorruption _boss;
            private int _spawnTimer;
            private const int SpawnDuration = 180; // 3秒

            public SpawningState(NightmareCorruption boss)
            {
                _boss = boss;
            }

            public void OnEnter(NPC npc)
            {
                _spawnTimer = 0;
                npc.velocity = Vector2.Zero;

                // 生成特效
                _boss._animation?.ApplyShake(2f, 1f);
                _boss._animation?.SetAnimationSpeed(0.5f); // 慢速动画

                // 设置为阶段0（生成阶段）
                _boss._phaseManager?.ChangePhase(0);
            }

            public void OnExit(NPC npc)
            {
                // 恢复正常动画速度
                _boss._animation?.SetAnimationSpeed(1f);
            }

            public Type Update(NPC npc)
            {
                _spawnTimer++;

                // 生成阶段完成后切换到战斗状态
                if (_spawnTimer >= SpawnDuration)
                {
                    return typeof(FightingState);
                }

                return null; // 保持生成状态
            }
        }

        /// <summary>
        /// 死亡状态 - Boss死亡时的状态
        /// </summary>
        private class DyingState : IState
        {
            private readonly NightmareCorruption _boss;
            private int _deathTimer;
            private const int DeathDuration = 300; // 5秒死亡动画

            public DyingState(NightmareCorruption boss)
            {
                _boss = boss;
            }

            public void OnEnter(NPC npc)
            {
                _deathTimer = 0;
                npc.velocity = Vector2.Zero;

                // 死亡特效
                _boss._animation?.ApplyShake(8f, 3f); // 强烈抖动
                _boss._animation?.SetAnimationSpeed(0.3f); // 极慢动画

                Main.NewText("The nightmare fades into darkness...", Color.Gray);
            }

            public void OnExit(NPC npc)
            {
                // 清理工作
            }

            public Type Update(NPC npc)
            {
                _deathTimer++;

                // 死亡动画完成后，NPC会被tModLoader自动移除
                if (_deathTimer >= DeathDuration)
                {
                    npc.life = 0; // 确保NPC死亡
                }

                return null; // 保持死亡状态直到NPC被移除
            }
        }
        #endregion
    }
}
