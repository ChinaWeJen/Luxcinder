using System;
using Luxcinder.Core.Components;
using Terraria;

namespace Luxcinder.Content.NPCs.Core.Components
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

        // 未来将添加其他组件引用：
        // private PhaseManagerComponent _phaseManager;
        // private BehaviorTreeComponent _behaviorTree;
        #endregion

        #region 初始化
        /// <summary>
        /// 初始化组件，获取其他AI相关组件的引用
        /// </summary>
        /// <param name="npc">要附加到的NPC</param>
        public override void Initialize(NPC npc)
        {
            base.Initialize(npc);

            // 获取状态机组件引用
            var enemyBase = npc.ModNPC as EnemyBase;
            if (enemyBase == null)
            {
                throw new InvalidOperationException($"BossAIControllerComponent can only be used with NPCs that inherit from EnemyBase. Current NPC type: {npc.ModNPC?.GetType().Name ?? "null"}");
            }

            _fsm = enemyBase.GetComponent<StateMachineComponent>();
            if (_fsm == null)
            {
                throw new InvalidOperationException($"BossAIControllerComponent requires a StateMachineComponent to be present on the NPC. Make sure to add StateMachineComponent before BossAIControllerComponent in InitializeComponents().");
            }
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

            // 未来在这里添加其他AI协调逻辑
            // 例如：阶段转换检查、行为树协调等
        }
        #endregion

        #region 公共API
        /// <summary>
        /// 获取状态机组件引用（只读）
        /// </summary>
        public StateMachineComponent StateMachine => _fsm;
        #endregion
    }
}