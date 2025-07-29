using System;
using Luxcinder.Engine.Core.Components;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;

namespace Luxcinder.Engine.Systems.AI
{
    /// <summary>
    /// 跟随者 AI 组件，用于处理召唤物的基础跟随行为
    /// </summary>
    public class FollowerAIComponent : ComponentBase
    {
        #region 私有字段
        private NPC _master;
        private Vector2 _followOffset;
        private float _followDistance = 100f;
        private float _maxSpeed = 5f;
        private float _acceleration = 0.2f;
        private float _deceleration = 0.9f;
        private bool _useOrbitMovement = false;
        private float _orbitRadius = 80f;
        private float _orbitSpeed = 2f;
        private float _orbitAngle = 0f;
        private FollowerState _currentState = FollowerState.Following;
        private float _stateTimer = 0f;
        #endregion

        #region 枚举
        public enum FollowerState
        {
            Following,    // 跟随状态
            Orbiting,     // 环绕状态
            Attacking,    // 攻击状态
            Returning,    // 返回状态
            Idle          // 待机状态
        }
        #endregion

        #region 公共属性
        /// <summary>
        /// 跟随的主人
        /// </summary>
        public NPC Master
        {
            get => _master;
            set => _master = value;
        }

        /// <summary>
        /// 跟随偏移量
        /// </summary>
        public Vector2 FollowOffset
        {
            get => _followOffset;
            set => _followOffset = value;
        }

        /// <summary>
        /// 跟随距离
        /// </summary>
        public float FollowDistance
        {
            get => _followDistance;
            set => _followDistance = value;
        }

        /// <summary>
        /// 最大移动速度
        /// </summary>
        public float MaxSpeed
        {
            get => _maxSpeed;
            set => _maxSpeed = value;
        }

        /// <summary>
        /// 是否使用环绕移动
        /// </summary>
        public bool UseOrbitMovement
        {
            get => _useOrbitMovement;
            set => _useOrbitMovement = value;
        }

        /// <summary>
        /// 环绕半径
        /// </summary>
        public float OrbitRadius
        {
            get => _orbitRadius;
            set => _orbitRadius = value;
        }

        /// <summary>
        /// 环绕速度
        /// </summary>
        public float OrbitSpeed
        {
            get => _orbitSpeed;
            set => _orbitSpeed = value;
        }

        /// <summary>
        /// 当前状态
        /// </summary>
        public FollowerState CurrentState => _currentState;

        /// <summary>
        /// 是否有有效的主人
        /// </summary>
        public bool HasValidMaster => _master != null && _master.active;
        #endregion

        #region 组件生命周期
        public override void Initialize(NPC npc)
        {
            base.Initialize(npc);
            
            // 设置默认值
            _followOffset = Vector2.Zero;
            _orbitAngle = Main.rand.NextFloat(0f, MathHelper.TwoPi);
        }

        public override void AI()
        {
            _stateTimer += 1f / 60f; // 假设60FPS

            // 检查主人是否有效
            if (!HasValidMaster)
            {
                HandleNoMaster();
                return;
            }

            // 根据当前状态执行AI
            switch (_currentState)
            {
                case FollowerState.Following:
                    HandleFollowingState();
                    break;
                case FollowerState.Orbiting:
                    HandleOrbitingState();
                    break;
                case FollowerState.Attacking:
                    HandleAttackingState();
                    break;
                case FollowerState.Returning:
                    HandleReturningState();
                    break;
                case FollowerState.Idle:
                    HandleIdleState();
                    break;
            }
        }
        #endregion

        #region 状态处理方法
        /// <summary>
        /// 处理没有主人的情况
        /// </summary>
        private void HandleNoMaster()
        {
            // 逐渐减速
            NPC.velocity *= _deceleration;
            
            // 可以添加消失逻辑
            if (NPC.velocity.Length() < 0.1f)
            {
                SetState(FollowerState.Idle);
            }
        }

        /// <summary>
        /// 处理跟随状态
        /// </summary>
        private void HandleFollowingState()
        {
            Vector2 targetPosition = _master.Center + _followOffset;
            Vector2 direction = targetPosition - NPC.Center;
            float distance = direction.Length();

            if (distance > _followDistance)
            {
                // 需要移动到主人附近
                direction.Normalize();
                
                // 计算期望速度
                float speedMultiplier = Math.Min(distance / _followDistance, 2f);
                Vector2 desiredVelocity = direction * _maxSpeed * speedMultiplier;
                
                // 平滑加速
                NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, _acceleration);
            }
            else
            {
                // 在跟随范围内，减速
                NPC.velocity *= _deceleration;
                
                // 如果启用了环绕移动，切换到环绕状态
                if (_useOrbitMovement && distance < _followDistance * 0.5f)
                {
                    SetState(FollowerState.Orbiting);
                }
            }
        }

        /// <summary>
        /// 处理环绕状态
        /// </summary>
        private void HandleOrbitingState()
        {
            if (!_useOrbitMovement)
            {
                SetState(FollowerState.Following);
                return;
            }

            // 更新环绕角度
            _orbitAngle += _orbitSpeed * (1f / 60f);
            if (_orbitAngle > MathHelper.TwoPi)
                _orbitAngle -= MathHelper.TwoPi;

            // 计算环绕位置
            Vector2 orbitCenter = _master.Center + _followOffset;
            Vector2 targetPosition = orbitCenter + new Vector2(
                (float)Math.Cos(_orbitAngle) * _orbitRadius,
                (float)Math.Sin(_orbitAngle) * _orbitRadius
            );

            // 移动到环绕位置
            Vector2 direction = targetPosition - NPC.Center;
            float distance = direction.Length();

            if (distance > 10f)
            {
                direction.Normalize();
                NPC.velocity = Vector2.Lerp(NPC.velocity, direction * _maxSpeed, _acceleration);
            }
            else
            {
                NPC.velocity *= _deceleration;
            }

            // 检查是否应该退出环绕状态
            float distanceToMaster = Vector2.Distance(NPC.Center, _master.Center);
            if (distanceToMaster > _followDistance * 2f)
            {
                SetState(FollowerState.Following);
            }
        }

        /// <summary>
        /// 处理攻击状态
        /// </summary>
        private void HandleAttackingState()
        {
            // 攻击状态的具体逻辑由子类或其他组件实现
            // 这里只提供基础的状态管理
            
            // 攻击持续一定时间后返回跟随状态
            if (_stateTimer > 3f) // 3秒后返回
            {
                SetState(FollowerState.Returning);
            }
        }

        /// <summary>
        /// 处理返回状态
        /// </summary>
        private void HandleReturningState()
        {
            // 快速返回到主人身边
            Vector2 targetPosition = _master.Center + _followOffset;
            Vector2 direction = targetPosition - NPC.Center;
            float distance = direction.Length();

            if (distance > _followDistance * 0.5f)
            {
                direction.Normalize();
                NPC.velocity = direction * _maxSpeed * 1.5f; // 返回时速度更快
            }
            else
            {
                SetState(FollowerState.Following);
            }
        }

        /// <summary>
        /// 处理待机状态
        /// </summary>
        private void HandleIdleState()
        {
            // 逐渐减速到停止
            NPC.velocity *= 0.95f;
            
            // 如果找到了主人，切换到跟随状态
            if (HasValidMaster)
            {
                SetState(FollowerState.Following);
            }
        }
        #endregion

        #region 公共方法
        /// <summary>
        /// 设置状态
        /// </summary>
        /// <param name="newState">新状态</param>
        public void SetState(FollowerState newState)
        {
            if (_currentState != newState)
            {
                _currentState = newState;
                _stateTimer = 0f;
                OnStateChanged(newState);
            }
        }

        /// <summary>
        /// 设置主人
        /// </summary>
        /// <param name="master">主人NPC</param>
        /// <param name="offset">跟随偏移</param>
        public void SetMaster(NPC master, Vector2 offset = default)
        {
            _master = master;
            _followOffset = offset;
            
            if (HasValidMaster)
            {
                SetState(FollowerState.Following);
            }
        }

        /// <summary>
        /// 命令攻击目标
        /// </summary>
        /// <param name="target">攻击目标</param>
        public void AttackTarget(Entity target)
        {
            if (target != null)
            {
                SetState(FollowerState.Attacking);
                // 这里可以设置攻击目标等信息
            }
        }

        /// <summary>
        /// 获取到主人的距离
        /// </summary>
        /// <returns>距离值</returns>
        public float GetDistanceToMaster()
        {
            if (!HasValidMaster)
                return float.MaxValue;
            
            return Vector2.Distance(NPC.Center, _master.Center);
        }

        /// <summary>
        /// 获取目标跟随位置
        /// </summary>
        /// <returns>目标位置</returns>
        public Vector2 GetTargetFollowPosition()
        {
            if (!HasValidMaster)
                return NPC.Center;
            
            return _master.Center + _followOffset;
        }
        #endregion

        #region 虚方法
        /// <summary>
        /// 状态改变时的回调
        /// </summary>
        /// <param name="newState">新状态</param>
        protected virtual void OnStateChanged(FollowerState newState)
        {
            // 子类可以重写此方法来处理状态改变
        }
        #endregion
    }
}
