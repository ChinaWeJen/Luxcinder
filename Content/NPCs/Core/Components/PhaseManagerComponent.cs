using Luxcinder.Engine.Core.Components;
using Luxcinder.Engine.Core.DataStructures;
using System;
using System.Collections.Generic;
using Terraria;

namespace Luxcinder.Content.NPCs.Core.Components
{
    /// <summary>
    /// 阶段管理组件，作为纯粹的数据容器和状态查询器，管理Boss的阶段数据
    /// </summary>
    public class PhaseManagerComponent : ComponentBase
    {
        #region 私有字段
        private int _currentPhase = 0;
        private Dictionary<int, BossPhase> _phases = new Dictionary<int, BossPhase>();
        private float _currentTime = 0f;
        #endregion

        #region 公共属性
        /// <summary>
        /// 当前阶段ID（只读）
        /// </summary>
        public int CurrentPhase => _currentPhase;

        /// <summary>
        /// 当前阶段对象（只读）
        /// </summary>
        public BossPhase CurrentPhaseData => _phases.TryGetValue(_currentPhase, out var phase) ? phase : null;

        /// <summary>
        /// 当前游戏时间（只读）
        /// </summary>
        public float CurrentTime => _currentTime;
        #endregion

        #region 事件
        /// <summary>
        /// 阶段改变时触发的事件
        /// </summary>
        public event Action<int, BossPhase> OnPhaseChanged;
        #endregion

        #region 组件生命周期
        /// <summary>
        /// 每帧更新当前时间
        /// </summary>
        public override void AI()
        {
            _currentTime = (float)Main.GameUpdateCount / 60f; // 转换为秒
        }
        #endregion

        #region 公共API
        /// <summary>
        /// 注册阶段
        /// </summary>
        /// <param name="phase">阶段对象</param>
        public void RegisterPhase(BossPhase phase)
        {
            if (phase == null)
                throw new ArgumentNullException(nameof(phase));
            _phases[phase.PhaseId] = phase;
        }

        /// <summary>
        /// 获取指定阶段的数据
        /// </summary>
        /// <param name="phaseId">阶段ID</param>
        /// <returns>阶段数据，如果不存在则返回null</returns>
        public BossPhase GetPhase(int phaseId)
        {
            _phases.TryGetValue(phaseId, out BossPhase phase);
            return phase;
        }

        /// <summary>
        /// 获取当前阶段的数据
        /// </summary>
        /// <returns>当前阶段数据，如果不存在则返回null</returns>
        public BossPhase GetCurrentPhase()
        {
            return GetPhase(_currentPhase);
        }

        /// <summary>
        /// 切换到指定阶段
        /// </summary>
        /// <param name="newPhaseId">新阶段ID</param>
        /// <returns>是否成功切换</returns>
        public bool ChangePhase(int newPhaseId)
        {
            // 检查新阶段是否已注册
            if (!_phases.TryGetValue(newPhaseId, out var newPhase))
            {
                return false;
            }

            // 如果已经是当前阶段，不需要切换
            if (_currentPhase == newPhaseId)
            {
                return true;
            }

            // 退出当前阶段
            var currentPhase = GetCurrentPhase();
            if (currentPhase != null)
            {
                currentPhase.ExitPhase(NPC);
            }

            int oldPhaseId = _currentPhase;
            _currentPhase = newPhaseId;

            // 进入新阶段
            newPhase.EnterPhase(NPC, _currentTime);

            // 显示阶段切换信息
            Main.NewText($"阶段切换: {oldPhaseId} -> {newPhaseId}");

            // 触发阶段改变事件
            OnPhaseChanged?.Invoke(newPhaseId, newPhase);

            return true;
        }

        /// <summary>
        /// 清除所有已注册的阶段
        /// </summary>
        public void ClearPhases()
        {
            // 退出当前阶段
            var currentPhase = GetCurrentPhase();
            if (currentPhase != null)
            {
                currentPhase.ExitPhase(NPC);
            }

            _phases.Clear();
            _currentPhase = 0;
        }

        /// <summary>
        /// 检查指定阶段是否已注册
        /// </summary>
        /// <param name="phaseId">阶段ID</param>
        /// <returns>是否已注册</returns>
        public bool HasPhase(int phaseId)
        {
            return _phases.ContainsKey(phaseId);
        }

        /// <summary>
        /// 获取所有已注册的阶段ID
        /// </summary>
        /// <returns>阶段ID数组</returns>
        public int[] GetRegisteredPhases()
        {
            var phases = new int[_phases.Count];
            _phases.Keys.CopyTo(phases, 0);
            return phases;
        }

        /// <summary>
        /// 重置阶段管理器到初始状态
        /// </summary>
        /// <param name="initialPhaseId">初始阶段ID，默认为0</param>
        public void Reset(int initialPhaseId = 0)
        {
            // 退出当前阶段
            var currentPhase = GetCurrentPhase();
            if (currentPhase != null)
            {
                currentPhase.ExitPhase(NPC);
            }

            _currentPhase = initialPhaseId;
            _currentTime = 0f;

            // 进入初始阶段
            if (_phases.TryGetValue(initialPhaseId, out var initialPhase))
            {
                initialPhase.EnterPhase(NPC, _currentTime);
            }
        }
        #endregion
    }
}
