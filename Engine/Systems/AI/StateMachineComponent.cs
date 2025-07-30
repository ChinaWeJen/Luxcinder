using System;
using Luxcinder.Engine.Core.AI.FSM;
using Luxcinder.Engine.Core.Components;
using Terraria;
using CoreEntity = Luxcinder.Engine.Core.Entity;

namespace Luxcinder.Engine.Systems.AI
{
    /// <summary>
    /// 状态机组件，完全封装状态机的管理逻辑，使其与EnemyBase解耦
    /// </summary>
    public class StateMachineComponent : ComponentBase
    {
        #region 私有字段
        private StateMachine _stateMachine;
        #endregion

        #region 公共属性
        /// <summary>
        /// 当前状态类型（只读）
        /// </summary>
        public Type CurrentStateType => _stateMachine?.CurrentStateType;

        /// <summary>
        /// 当前状态实例（只读）
        /// </summary>
        public IState CurrentState => _stateMachine?.CurrentState;

        /// <summary>
        /// 是否有活动状态（只读）
        /// </summary>
        public bool HasActiveState => _stateMachine?.HasActiveState ?? false;
        #endregion

        #region 初始化
        /// <summary>
        /// 初始化组件
        /// </summary>
        /// <param name="entity">要附加到的Entity</param>
        public override void Initialize(CoreEntity entity)
        {
            base.Initialize(entity);

            // 创建状态机实例，传入组件宿主NPC
            _stateMachine = new StateMachine(entity.ModNPC.NPC);
        }
        #endregion

        #region 组件生命周期
        /// <summary>
        /// AI更新，每帧调用状态机的Update方法
        /// </summary>
        public override void AI()
        {
            _stateMachine?.Update();
        }
        #endregion

        #region 状态注册API
        /// <summary>
        /// 注册状态到状态机
        /// </summary>
        /// <typeparam name="T">状态类型</typeparam>
        /// <param name="state">状态实例</param>
        public void RegisterState<T>(T state) where T : class, IState
        {
            _stateMachine?.RegisterState(state);
        }

        /// <summary>
        /// 注册状态到状态机（通过类型）
        /// </summary>
        /// <param name="stateType">状态类型</param>
        /// <param name="state">状态实例</param>
        public void RegisterState(Type stateType, IState state)
        {
            _stateMachine?.RegisterState(stateType, state);
        }

        /// <summary>
        /// 检查状态是否已注册
        /// </summary>
        /// <typeparam name="T">状态类型</typeparam>
        /// <returns>是否已注册</returns>
        public bool HasState<T>() where T : class, IState
        {
            return _stateMachine?.HasState<T>() ?? false;
        }

        /// <summary>
        /// 检查状态是否已注册
        /// </summary>
        /// <param name="stateType">状态类型</param>
        /// <returns>是否已注册</returns>
        public bool HasState(Type stateType)
        {
            return _stateMachine?.HasState(stateType) ?? false;
        }
        #endregion

        #region 状态切换API
        /// <summary>
        /// 切换到指定状态
        /// </summary>
        /// <typeparam name="T">目标状态类型</typeparam>
        /// <returns>是否成功切换</returns>
        public bool ChangeState<T>() where T : class, IState
        {
            return _stateMachine?.ChangeState<T>() ?? false;
        }

        /// <summary>
        /// 切换到指定状态
        /// </summary>
        /// <param name="stateType">目标状态类型</param>
        /// <returns>是否成功切换</returns>
        public bool ChangeState(Type stateType)
        {
            return _stateMachine?.ChangeState(stateType) ?? false;
        }

        /// <summary>
        /// 设置初始状态
        /// </summary>
        /// <typeparam name="T">初始状态类型</typeparam>
        /// <returns>是否成功设置</returns>
        public bool SetInitialState<T>() where T : class, IState
        {
            return _stateMachine?.ChangeState<T>() ?? false;
        }

        /// <summary>
        /// 设置初始状态
        /// </summary>
        /// <param name="stateType">初始状态类型</param>
        /// <returns>是否成功设置</returns>
        public bool SetInitialState(Type stateType)
        {
            return _stateMachine?.SetInitialState(stateType) ?? false;
        }
        #endregion

        #region 状态查询API
        /// <summary>
        /// 获取指定类型的状态实例
        /// </summary>
        /// <typeparam name="T">状态类型</typeparam>
        /// <returns>状态实例，如果未找到则返回null</returns>
        public T GetState<T>() where T : class, IState
        {
            return _stateMachine?.GetState<T>();
        }

        /// <summary>
        /// 检查当前是否处于指定状态
        /// </summary>
        /// <typeparam name="T">状态类型</typeparam>
        /// <returns>是否处于指定状态</returns>
        public bool IsInState<T>() where T : class, IState
        {
            return _stateMachine?.IsInState<T>() ?? false;
        }

        /// <summary>
        /// 检查当前是否处于指定状态
        /// </summary>
        /// <param name="stateType">状态类型</param>
        /// <returns>是否处于指定状态</returns>
        public bool IsInState(Type stateType)
        {
            return _stateMachine?.IsInState(stateType) ?? false;
        }
        #endregion

        #region 重置和清理
        /// <summary>
        /// 重置状态机到无状态
        /// </summary>
        public void Reset()
        {
            _stateMachine?.Reset();
        }

        /// <summary>
        /// 组件销毁时的清理
        /// </summary>
        public override void OnKill()
        {
            Reset();
            base.OnKill();
        }
        #endregion
    }
}
