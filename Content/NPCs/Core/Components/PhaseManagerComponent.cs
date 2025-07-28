using Luxcinder.Core.BehaviorTree;
using Luxcinder.Core.Components;
using System;
using System.Collections.Generic;
using Terraria;

namespace Luxcinder.Core.Components
{
    /// <summary>
    /// 阶段管理组件，完全封装Boss的阶段切换逻辑，使其与BossBase解耦
    /// </summary>
    public class PhaseManagerComponent : ComponentBase
    {
        #region 私有字段
        private int _currentPhase = 0;
        private Dictionary<int, Node> _phaseBehaviors = new Dictionary<int, Node>();
        #endregion

        #region 公共属性
        /// <summary>
        /// 当前阶段（只读）
        /// </summary>
        public int CurrentPhase => _currentPhase;
        #endregion

        #region 事件
        /// <summary>
        /// 阶段改变时触发的事件
        /// </summary>
        public event Action<int> OnPhaseChanged;
        #endregion

        #region 公共API
        /// <summary>
        /// 注册阶段对应的行为树
        /// </summary>
        /// <param name="phase">阶段索引</param>
        /// <param name="behavior">对应的行为树</param>
        public void RegisterPhaseBehavior(int phase, Node behavior)
        {
            _phaseBehaviors[phase] = behavior;
        }

        /// <summary>
        /// 获取指定阶段的行为树
        /// </summary>
        /// <param name="phase">阶段索引</param>
        /// <returns>对应的行为树，如果不存在则返回null</returns>
        public Node GetBehaviorForPhase(int phase)
        {
            _phaseBehaviors.TryGetValue(phase, out Node behavior);
            return behavior;
        }

        /// <summary>
        /// 获取当前阶段的行为树
        /// </summary>
        /// <returns>当前阶段的行为树，如果不存在则返回null</returns>
        public Node GetCurrentBehavior()
        {
            return GetBehaviorForPhase(_currentPhase);
        }

        /// <summary>
        /// 切换到指定阶段
        /// </summary>
        /// <param name="newPhase">新阶段索引</param>
        /// <returns>是否成功切换</returns>
        public bool ChangePhase(int newPhase)
        {
            // 检查新阶段是否已注册
            if (!_phaseBehaviors.ContainsKey(newPhase))
            {
                return false;
            }

            // 如果已经是当前阶段，不需要切换
            if (_currentPhase == newPhase)
            {
                return true;
            }

            int oldPhase = _currentPhase;
            _currentPhase = newPhase;

            // 显示阶段切换信息
            Main.NewText($"阶段切换: {oldPhase} -> {newPhase}");

            // 触发阶段改变事件
            OnPhaseChanged?.Invoke(newPhase);

            return true;
        }

        /// <summary>
        /// 清除所有已注册的阶段行为
        /// </summary>
        public void ClearPhaseBehaviors()
        {
            _phaseBehaviors.Clear();
        }

        /// <summary>
        /// 检查指定阶段是否已注册
        /// </summary>
        /// <param name="phase">阶段索引</param>
        /// <returns>是否已注册</returns>
        public bool HasPhase(int phase)
        {
            return _phaseBehaviors.ContainsKey(phase);
        }

        /// <summary>
        /// 获取所有已注册的阶段索引
        /// </summary>
        /// <returns>阶段索引数组</returns>
        public int[] GetRegisteredPhases()
        {
            var phases = new int[_phaseBehaviors.Count];
            _phaseBehaviors.Keys.CopyTo(phases, 0);
            return phases;
        }

        /// <summary>
        /// 重置阶段管理器到初始状态
        /// </summary>
        /// <param name="initialPhase">初始阶段索引，默认为0</param>
        public void Reset(int initialPhase = 0)
        {
            _currentPhase = initialPhase;
            // 不清除已注册的行为，只重置当前阶段
        }
        #endregion
    }
}
