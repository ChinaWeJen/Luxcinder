using Luxcinder.Engine.Core.BehaviorTree;
using Luxcinder.Engine.Core.Components;

namespace Luxcinder.Content.NPCs.Core.Components
{
    /// <summary>
    /// 行为树组件，完全封装行为树的执行逻辑，使其与BossBase解耦
    /// </summary>
    public class BehaviorTreeComponent : ComponentBase
    {
        #region 私有字段
        private Node _rootNode;
        #endregion

        #region 公共属性
        /// <summary>
        /// 当前根节点（只读）
        /// </summary>
        public Node RootNode => _rootNode;

        /// <summary>
        /// 是否有活动的行为树
        /// </summary>
        public bool HasActiveBehavior => _rootNode != null;
        #endregion

        #region 核心更新逻辑
        /// <summary>
        /// 每帧更新行为树执行
        /// </summary>
        public override void AI()
        {
            // 执行当前的行为树
            _rootNode?.Evaluate();
        }
        #endregion

        #region 公共API
        /// <summary>
        /// 设置或切换当前要执行的行为树
        /// </summary>
        /// <param name="behavior">新的行为树根节点</param>
        public void SetBehavior(Node behavior)
        {
            // 重置旧的行为树（如果存在）
            if (_rootNode != null)
            {
                _rootNode.Reset();
            }

            // 设置新的行为树
            _rootNode = behavior;

            // 重置新的行为树（确保从干净状态开始）
            if (_rootNode != null)
            {
                _rootNode.Reset();
            }
        }

        /// <summary>
        /// 清除当前行为树
        /// </summary>
        public void ClearBehavior()
        {
            if (_rootNode != null)
            {
                _rootNode.Reset();
                _rootNode = null;
            }
        }

        /// <summary>
        /// 重置当前行为树到初始状态
        /// </summary>
        public void ResetBehavior()
        {
            _rootNode?.Reset();
        }

        /// <summary>
        /// 强制执行一次行为树评估（通常不需要手动调用）
        /// </summary>
        /// <returns>行为树执行结果</returns>
        public NodeState? EvaluateOnce()
        {
            return _rootNode?.Evaluate();
        }
        #endregion
    }
}
