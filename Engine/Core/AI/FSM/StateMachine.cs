using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Engine.Core.AI.FSM
{
    /// <summary>
    /// 状态机类，管理状态的切换、进入、退出和更新逻辑
    /// </summary>
    public class StateMachine
    {
        #region 私有字段
        private readonly Dictionary<Type, IState> _states = new Dictionary<Type, IState>();
        private IState _currentState;
        private Type _currentStateType;
        private readonly NPC _npc;
        #endregion

        #region 公共属性
        /// <summary>
        /// 当前状态类型
        /// </summary>
        public Type CurrentStateType => _currentStateType;

        /// <summary>
        /// 当前状态实例
        /// </summary>
        public IState CurrentState => _currentState;

        /// <summary>
        /// 是否有活动状态
        /// </summary>
        public bool HasActiveState => _currentState != null;
        #endregion

        #region 构造函数
        /// <summary>
        /// 创建状态机实例
        /// </summary>
        /// <param name="npc">关联的NPC实例</param>
        public StateMachine(NPC npc)
        {
            _npc = npc ?? throw new ArgumentNullException(nameof(npc));
        }
        #endregion

        #region 状态注册
        /// <summary>
        /// 注册状态到状态机
        /// </summary>
        /// <typeparam name="T">状态类型</typeparam>
        /// <param name="state">状态实例</param>
        public void RegisterState<T>(T state) where T : class, IState
        {
            var stateType = typeof(T);
            _states[stateType] = state;
        }

        /// <summary>
        /// 注册状态到状态机（通过类型）
        /// </summary>
        /// <param name="stateType">状态类型</param>
        /// <param name="state">状态实例</param>
        public void RegisterState(Type stateType, IState state)
        {
            if (stateType == null)
                throw new ArgumentNullException(nameof(stateType));
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (!typeof(IState).IsAssignableFrom(stateType))
                throw new ArgumentException($"Type {stateType.Name} must implement IState", nameof(stateType));

            _states[stateType] = state;
        }

        /// <summary>
        /// 检查状态是否已注册
        /// </summary>
        /// <typeparam name="T">状态类型</typeparam>
        /// <returns>是否已注册</returns>
        public bool HasState<T>() where T : class, IState
        {
            return _states.ContainsKey(typeof(T));
        }

        /// <summary>
        /// 检查状态是否已注册
        /// </summary>
        /// <param name="stateType">状态类型</param>
        /// <returns>是否已注册</returns>
        public bool HasState(Type stateType)
        {
            return _states.ContainsKey(stateType);
        }
        #endregion

        #region 状态切换
        /// <summary>
        /// 切换到指定状态
        /// </summary>
        /// <typeparam name="T">目标状态类型</typeparam>
        /// <returns>是否成功切换</returns>
        public bool ChangeState<T>() where T : class, IState
        {
            return ChangeState(typeof(T));
        }

        /// <summary>
        /// 切换到指定状态
        /// </summary>
        /// <param name="stateType">目标状态类型</param>
        /// <returns>是否成功切换</returns>
        public bool ChangeState(Type stateType)
        {
            if (stateType == null)
                return false;

            // 检查目标状态是否已注册
            if (!_states.TryGetValue(stateType, out var newState))
            {
                return false;
            }

            // 如果已经是当前状态，不需要切换
            if (_currentStateType == stateType)
            {
                return true;
            }

            // 退出当前状态
            if (_currentState != null)
            {
                try
                {
                    _currentState.OnExit(_npc);
                }
                catch (Exception ex)
                {
                    // 记录错误但不阻止状态切换
                    ModContent.GetInstance<Luxcinder>().Logger.Error($"Error in state OnExit: {ex}");
                }
            }

            // 切换到新状态
            var oldStateType = _currentStateType;
            _currentState = newState;
            _currentStateType = stateType;

            // 进入新状态
            try
            {
                _currentState.OnEnter(_npc);
            }
            catch (Exception ex)
            {
                // 记录错误
                ModContent.GetInstance<Luxcinder>().Logger.Error($"Error in state OnEnter: {ex}");
                return false;
            }

            return true;
        }

        /// <summary>
        /// 强制设置初始状态（不调用OnExit/OnEnter）
        /// </summary>
        /// <typeparam name="T">初始状态类型</typeparam>
        /// <returns>是否成功设置</returns>
        public bool SetInitialState<T>() where T : class, IState
        {
            return SetInitialState(typeof(T));
        }

        /// <summary>
        /// 强制设置初始状态（不调用OnExit/OnEnter）
        /// </summary>
        /// <param name="stateType">初始状态类型</param>
        /// <returns>是否成功设置</returns>
        public bool SetInitialState(Type stateType)
        {
            if (stateType == null)
                return false;

            if (!_states.TryGetValue(stateType, out var state))
            {
                return false;
            }

            _currentState = state;
            _currentStateType = stateType;

            // 调用OnEnter
            try
            {
                _currentState.OnEnter(_npc);
                return true;
            }
            catch (Exception ex)
            {
                ModContent.GetInstance<Luxcinder>().Logger.Error($"Error in initial state OnEnter: {ex}");
                return false;
            }
        }
        #endregion

        #region 状态更新
        /// <summary>
        /// 更新状态机，每帧调用
        /// </summary>
        public void Update()
        {
            if (_currentState == null)
                return;

            try
            {
                // 执行当前状态的更新逻辑
                var nextStateType = _currentState.Update(_npc);

                // 如果状态建议切换到新状态，则执行切换
                if (nextStateType != null && nextStateType != _currentStateType)
                {
                    ChangeState(nextStateType);
                }
            }
            catch (Exception ex)
            {
                // 记录错误但不停止状态机运行
                ModContent.GetInstance<Luxcinder>().Logger.Error($"Error in state Update: {ex}");
            }
        }
        #endregion

        #region 状态查询
        /// <summary>
        /// 获取指定类型的状态实例
        /// </summary>
        /// <typeparam name="T">状态类型</typeparam>
        /// <returns>状态实例，如果未找到则返回null</returns>
        public T GetState<T>() where T : class, IState
        {
            return _states.TryGetValue(typeof(T), out var state) ? state as T : null;
        }

        /// <summary>
        /// 检查当前是否处于指定状态
        /// </summary>
        /// <typeparam name="T">状态类型</typeparam>
        /// <returns>是否处于指定状态</returns>
        public bool IsInState<T>() where T : class, IState
        {
            return _currentStateType == typeof(T);
        }

        /// <summary>
        /// 检查当前是否处于指定状态
        /// </summary>
        /// <param name="stateType">状态类型</param>
        /// <returns>是否处于指定状态</returns>
        public bool IsInState(Type stateType)
        {
            return _currentStateType == stateType;
        }
        #endregion

        #region 重置和清理
        /// <summary>
        /// 重置状态机到无状态
        /// </summary>
        public void Reset()
        {
            if (_currentState != null)
            {
                try
                {
                    _currentState.OnExit(_npc);
                }
                catch (Exception ex)
                {
                    ModContent.GetInstance<Luxcinder>().Logger.Error($"Error in state OnExit during reset: {ex}");
                }
            }

            _currentState = null;
            _currentStateType = null;
        }

        /// <summary>
        /// 清除所有注册的状态
        /// </summary>
        public void ClearStates()
        {
            Reset();
            _states.Clear();
        }
        #endregion
    }
}
