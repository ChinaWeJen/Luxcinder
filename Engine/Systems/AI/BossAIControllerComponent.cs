using System;
using Luxcinder.Engine.Core.Components;
using Luxcinder.Engine.Core.DataStructures;
using Luxcinder.Engine.Core.Messaging.Events;
using Terraria;
using CoreEntity = Luxcinder.Engine.Core.Entity;



namespace Luxcinder.Engine.Systems.AI
{
    /// <summary>
    /// The central nervous system for a Boss AI.
    /// This component doesn't implement much logic itself. Instead, it coordinates other AI-related components
    /// like StateMachineComponent, PhaseManagerComponent, and BehaviorTreeComponent to create complex behaviors.
    /// </summary>
    public class BossAIControllerComponent : ComponentBase
    {
        #region 私有字段
        /// <summary>
        /// 状态机组件引用，用于驱动Boss的状态逻辑
        /// </summary>
        private StateMachineComponent _fsm;

        /// <summary>
        /// 阶段管理组件引用，用于管理Boss的阶段数据
        /// </summary>
        private PhaseManagerComponent _phaseManager;

        /// <summary>
        /// 行为树组件引用，用于执行具体的攻击行为
        /// </summary>
        private BehaviorTreeComponent _behaviorTree;
        #endregion

        #region 公共属性
        /// <summary>
        /// Boss黑板 - 用于组件间状态共享的数据容器
        /// </summary>
        public BossBlackboard Blackboard { get; private set; }
        #endregion

        #region 初始化
        /// <summary>
        /// 初始化组件，获取其他AI相关组件的引用
        /// </summary>
        /// <param name="entity">要附加到的Entity</param>
        public override void Initialize(CoreEntity entity)
        {
            base.Initialize(entity);

            // 获取状态机组件引用
            _fsm = entity.GetComponent<StateMachineComponent>();
            if (_fsm == null)
            {
                throw new InvalidOperationException($"BossAIControllerComponent requires a StateMachineComponent to be present on the NPC. Make sure to add StateMachineComponent before BossAIControllerComponent in InitializeComponents().");
            }

            // 获取阶段管理组件引用（可选）
            _phaseManager = entity.GetComponent<PhaseManagerComponent>();

            // 获取行为树组件引用（可选）
            _behaviorTree = entity.GetComponent<BehaviorTreeComponent>();

            // 创建黑板实例
            Blackboard = new BossBlackboard();

            // 订阅事件总线事件
            Entity.InstanceEventBus.Subscribe<DamageTakenEvent>(OnDamageTaken);
            Entity.InstanceEventBus.Subscribe<PhaseChangedEvent>(OnPhaseChanged);
        }
        #endregion

        #region AI驱动
        /// <summary>
        /// AI更新循环，协调状态机和其他AI组件
        /// </summary>
        public override void AI()
        {
            // 注意：StateMachineComponent 会在自己的 AI() 方法中自动调用 Update()
            // 所以我们不需要在这里重复调用 _fsm.Update()
            //
            // BossAIControllerComponent 的职责是协调多个AI组件，而不是直接驱动它们
            // 每个组件都会在 EnemyBase.AI() 循环中被调用

            // 更新黑板状态
            UpdateBlackboard();

            // 这里可以实现更高级的协调逻辑，比如：
            // 1. 监控状态机状态并触发特殊事件
            // 2. 协调状态机和阶段管理器
            // 3. 处理跨组件的复杂交互
            // 4. 实现全局的AI决策逻辑

            // 目前只是确保状态机处于正常状态
            if (_fsm != null && !_fsm.HasActiveState)
            {
                // 如果状态机没有活动状态，记录警告
                // 这通常表示初始化问题或状态机被意外重置
                // 具体的初始化逻辑应该在Boss的InitializeComponents中处理
            }
        }
        #endregion

        #region 私有方法
        /// <summary>
        /// 更新黑板状态
        /// </summary>
        private void UpdateBlackboard()
        {
            if (Blackboard == null)
                return;

            // 更新基本信息
            Blackboard.UpdateHealthPercentage(NPC.life, NPC.lifeMax);
            Blackboard.MovementVelocity = NPC.velocity;

            // 更新阶段信息
            if (_phaseManager != null)
            {
                Blackboard.CurrentPhase = _phaseManager.CurrentPhase;
                var currentPhase = _phaseManager.GetCurrentPhase();
                if (currentPhase?.CurrentAttack != null)
                {
                    Blackboard.CurrentAttackId = currentPhase.CurrentAttack.Id;
                }
            }

            // 更新瞄准方向（如果有目标玩家）
            var enemyBase = NPC.ModNPC as EnemyBase;
            var targetPlayer = enemyBase?.Blackboard.Get<Player>("Target");
            if (targetPlayer != null)
            {
                Blackboard.SetAimTarget(NPC.Center, targetPlayer.Center);
            }

            // 根据生命值设置狂暴等级
            Blackboard.BerserkLevel = 1f - Blackboard.HealthPercentage;

            // 根据生命值显示愤怒特效
            Blackboard.ShowAngerEffects = Blackboard.HealthPercentage < 0.3f;
        }
        #endregion

        #region 事件处理
        /// <summary>
        /// 处理伤害事件，更新黑板状态
        /// </summary>
        /// <param name="e">伤害事件数据</param>
        private void OnDamageTaken(DamageTakenEvent e)
        {
            if (Blackboard != null)
            {
                // 更新受伤时间
                Blackboard.OnTakeDamage((float)Main.GameUpdateCount / 60f);

                // 根据累计伤害设置愤怒等级
                // 这里可以根据具体需求调整逻辑
                if (e.DamageDone > 0)
                {
                    // 基于伤害值的简单愤怒等级计算
                    float damageRatio = (float)e.DamageDone / 100f; // 假设100为基准伤害
                    if (damageRatio > 0.5f)
                    {
                        Blackboard.ShowAngerEffects = true;
                        Blackboard.BerserkLevel = Math.Max(Blackboard.BerserkLevel, damageRatio * 0.3f);
                    }
                }
            }
        }

        /// <summary>
        /// 阶段改变时的处理逻辑
        /// </summary>
        /// <param name="e">阶段改变事件数据</param>
        private void OnPhaseChanged(PhaseChangedEvent e)
        {
            // 更新黑板的阶段信息
            if (Blackboard != null)
            {
                Blackboard.EnterPhase(e.NewPhase, _phaseManager?.CurrentTime ?? 0f);
            }

            // 当阶段改变时，重置行为树
            if (_behaviorTree != null)
            {
                _behaviorTree.ResetBehavior();
            }

            // 可以在这里添加其他阶段切换时的逻辑
            // 比如播放音效、显示特效等
        }
        #endregion

        #region 清理
        /// <summary>
        /// 组件销毁时的清理
        /// </summary>
        public override void OnKill()
        {
            // 取消订阅事件总线事件
            Entity.InstanceEventBus.Unsubscribe<DamageTakenEvent>(OnDamageTaken);
            Entity.InstanceEventBus.Unsubscribe<PhaseChangedEvent>(OnPhaseChanged);

            base.OnKill();
        }
        #endregion

        #region 公共API
        /// <summary>
        /// 获取状态机组件引用（只读）
        /// </summary>
        public StateMachineComponent StateMachine => _fsm;

        /// <summary>
        /// 获取阶段管理组件引用（只读）
        /// </summary>
        public PhaseManagerComponent PhaseManager => _phaseManager;

        /// <summary>
        /// 获取行为树组件引用（只读）
        /// </summary>
        public BehaviorTreeComponent BehaviorTree => _behaviorTree;
        #endregion
    }
}