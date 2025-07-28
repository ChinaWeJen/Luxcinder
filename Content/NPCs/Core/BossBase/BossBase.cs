
using Luxcinder.Core.BehaviorTree;
using Luxcinder.Core.Components;
using Luxcinder.Core.AI.FSM;
using Luxcinder.Core.DataStructures;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs
{
    public abstract partial class BossBase : EnemyBase
    {
        // Boss状态
        protected bool isActive = false;
        protected bool hasSummonedMinions = false;

        // 核心组件
        public MovementComponent Movement { get; private set; }
        public AnimationComponent Animation { get; private set; }

        // FSM + BT 混合架构
        public StateMachine StateMachine { get; private set; }
        public List<BossPhase> Phases { get; private set; } = new List<BossPhase>();

        // 当前状态
        private int _currentPhaseId = -1;
        private BossPhase _currentPhase;
        private AttackPattern _currentAttack;
        private Node _currentBehavior;
        protected float _gameTime => (float)Terraria.Main.gameTimeCache.TotalGameTime.TotalSeconds;

        // 初始化阶段数据（子类实现）
        protected abstract void InitializePhases();

        // 初始化组件
        public override void InitializeComponents()
        {
            base.InitializeComponents(); // 确保调用基类的方法
            Movement = AddComponent<MovementComponent>();
            Animation = AddComponent<AnimationComponent>();

            // 初始化状态机
            StateMachine = new StateMachine(NPC);

            // 注册Boss状态
            StateMachine.RegisterState(new SpawningState());
            StateMachine.RegisterState(new ActiveState());
            StateMachine.RegisterState(new DyingState());

            // 初始化阶段数据
            InitializePhases();
        }

        // 切换Boss阶段
        public virtual void ChangePhase(int newPhaseId)
        {
            var newPhase = Phases.FirstOrDefault(p => p.PhaseId == newPhaseId);
            if (newPhase == null)
                return;

            // 退出当前阶段
            if (_currentPhase != null)
            {
                _currentPhase.ExitPhase(NPC);
                _currentAttack?.EndExecution();
                _currentAttack = null;
            }

            // 切换到新阶段
            _currentPhaseId = newPhaseId;
            _currentPhase = newPhase;
            _currentPhase.EnterPhase(NPC, _gameTime);

            OnPhaseChanged();
        }

        // 阶段切换时的自定义逻辑
        protected virtual void OnPhaseChanged() { }

        // 帧循环逻辑
        public override void AI()
        {
            // 首次激活检查
            if (!isActive && Main.netMode != NetmodeID.MultiplayerClient)
            {
                ActivateBoss();
            }

            // 调用基类的AI方法，这会更新所有组件
            base.AI();

            // 更新状态机
            StateMachine?.Update();

            HandleDespawn();
        }

        // boss出生时调用
        public virtual void ActivateBoss()
        {
            isActive = true;
            NPC.TargetClosest(true);
            NPC.netUpdate = true;

            // 初始动画速度
            Animation?.SetAnimationSpeed(3.0f);

            // 设置初始状态为Spawning
            StateMachine?.SetInitialState<SpawningState>();
        }

        // 防止Boss在玩家死亡后消失
        protected virtual void HandleDespawn()
        {
            if (TargetPlayer != null && TargetPlayer.dead)
            {
                NPC.TargetClosest(false);
                if (NPC.target < 0 || NPC.target >= Main.maxPlayers || Main.player[NPC.target].dead)
                {
                    NPC.velocity.Y += 0.1f;
                    if (NPC.timeLeft > 60)
                    {
                        NPC.timeLeft = 60;
                    }
                }
            }
        }

        // 动画帧更新逻辑
        public override void FindFrame(int frameHeight)
        {
            // 获取移动组件的速度信息并传递给动画组件
            Vector2 velocity = Movement?.Velocity ?? Vector2.Zero;
            Animation?.UpdateFrame(frameHeight, velocity);
        }

        #region 阶段管理辅助方法
        /// <summary>
        /// 检查阶段转换条件
        /// </summary>
        public void CheckPhaseTransition()
        {
            if (_currentPhase == null)
                return;

            int nextPhaseId = _currentPhase.CheckTransition(NPC, _gameTime);
            if (nextPhaseId >= 0 && nextPhaseId != _currentPhaseId)
            {
                ChangePhase(nextPhaseId);
            }
        }

        /// <summary>
        /// 更新当前阶段的行为
        /// </summary>
        public void UpdatePhaseBehavior()
        {
            if (_currentPhase == null)
                return;

            // 如果当前攻击已结束或超时，选择新攻击
            if (_currentAttack == null || !_currentAttack.IsExecuting || _currentAttack.IsTimedOut(_gameTime))
            {
                // 结束当前攻击
                if (_currentAttack != null)
                {
                    _currentAttack.EndExecution();
                    _currentAttack = null;
                    _currentBehavior = null;
                }

                // 选择新攻击
                _currentAttack = _currentPhase.SelectNextAttack(NPC, _gameTime);
                if (_currentAttack != null)
                {
                    _currentAttack.StartExecution(_gameTime);
                    _currentBehavior = _currentAttack.CreateBehavior();
                }
            }

            // 执行当前行为
            if (_currentBehavior != null)
            {
                var result = _currentBehavior.Evaluate();

                // 如果行为完成，结束当前攻击
                if (result == NodeState.Success || result == NodeState.Failure)
                {
                    _currentAttack?.EndExecution();
                    _currentAttack = null;
                    _currentBehavior = null;
                }
            }
            else if (_currentPhase.DefaultBehavior != null)
            {
                // 执行默认行为
                var defaultBehavior = _currentPhase.DefaultBehavior();
                defaultBehavior?.Evaluate();
            }
        }
        #endregion

        #region Boss状态类
        /// <summary>
        /// 生成状态：Boss刚生成时的状态
        /// </summary>
        private class SpawningState : IState
        {
            public void OnEnter(NPC npc)
            {
                var boss = npc.ModNPC as BossBase;
                boss?.ChangePhase(0); // 切换到第0阶段
            }

            public void OnExit(NPC npc) { }

            public Type Update(NPC npc)
            {
                // 生成完成后切换到活跃状态
                return typeof(ActiveState);
            }
        }

        /// <summary>
        /// 活跃状态：Boss的主要战斗状态
        /// </summary>
        private class ActiveState : IState
        {
            public void OnEnter(NPC npc) { }

            public void OnExit(NPC npc) { }

            public Type Update(NPC npc)
            {
                var boss = npc.ModNPC as BossBase;
                if (boss == null)
                    return null;

                // 检查是否应该死亡
                if (npc.life <= 0)
                {
                    return typeof(DyingState);
                }

                // 检查阶段转换
                boss.CheckPhaseTransition();

                // 更新阶段行为
                boss.UpdatePhaseBehavior();

                return null; // 保持当前状态
            }
        }

        /// <summary>
        /// 死亡状态：Boss死亡时的状态
        /// </summary>
        private class DyingState : IState
        {
            public void OnEnter(NPC npc)
            {
                // 死亡时的初始化逻辑
            }

            public void OnExit(NPC npc) { }

            public Type Update(NPC npc)
            {
                // 执行死亡逻辑
                return null; // 保持死亡状态
            }
        }
        #endregion
    }
}