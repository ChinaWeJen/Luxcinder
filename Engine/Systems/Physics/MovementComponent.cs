using Luxcinder.Engine.Core.BehaviorTree;
using Luxcinder.Engine.Core.Components;
using Microsoft.Xna.Framework;
using Terraria;
using CoreEntity = Luxcinder.Engine.Core.Entity;

namespace Luxcinder.Engine.Systems.Physics
{
    /// <summary>
    /// 移动组件，完全封装NPC的移动逻辑，使其与BossBase解耦
    /// </summary>
    public class MovementComponent : ComponentBase
    {
        #region 私有字段
        private SecondOrderDynamics _movementController;
        private Vector2 _currentTargetPos;
        private Vector2 _velocity;
        #endregion

        #region 公共属性
        /// <summary>
        /// 当前速度（只读），用于其他组件（如动画组件）获取速度信息
        /// </summary>
        public Vector2 Velocity => _velocity;

        /// <summary>
        /// 当前目标位置（只读）
        /// </summary>
        public Vector2 CurrentTargetPos => _currentTargetPos;
        #endregion

        #region 初始化
        /// <summary>
        /// 初始化组件
        /// </summary>
        /// <param name="entity">要附加到的Entity</param>
        public override void Initialize(CoreEntity entity)
        {
            base.Initialize(entity);

            // 初始化移动控制器，使用默认参数
            _movementController = new SecondOrderDynamics(
                frequency: 2f,      // 调整频率（越高越灵敏）
                dampingRatio: 0.7f, // 阻尼比（0.7-1.0防止振荡）
                responseScale: 1f   // 响应幅度
            );

            // 用NPC当前位置初始化
            _movementController.Init(entity.ModNPC.NPC.Center);
            _currentTargetPos = entity.ModNPC.NPC.Center;
            _velocity = Vector2.Zero;
        }
        #endregion

        #region 核心更新逻辑
        /// <summary>
        /// 每帧更新移动逻辑
        /// </summary>
        public override void AI()
        {
            if (_movementController == null || NPC == null)
                return;

            // 获取时间增量
            float deltaTime = (float)Main.gameTimeCache.ElapsedGameTime.TotalSeconds;

            // 使用二阶系统更新位置
            Vector2 smoothedPos = _movementController.Update(deltaTime, _currentTargetPos);

            // 计算速度
            _velocity = (smoothedPos - NPC.Center) / deltaTime;

            // 应用新位置到NPC
            NPC.Center = smoothedPos;
        }
        #endregion

        #region 控制接口
        /// <summary>
        /// 设置移动目标点
        /// </summary>
        /// <param name="target">目标位置</param>
        public void SetTarget(Vector2 target)
        {
            _currentTargetPos = target;
        }

        /// <summary>
        /// 动态调整移动特性，用于实现冲刺、漂浮等不同效果
        /// </summary>
        /// <param name="frequency">频率（越高越灵敏）</param>
        /// <param name="dampingRatio">阻尼比（0.7-1.0防止振荡）</param>
        /// <param name="responseScale">响应幅度</param>
        public void SetDynamics(float frequency, float dampingRatio, float responseScale)
        {
            _movementController?.SetConstants(frequency, dampingRatio, responseScale);
        }

        /// <summary>
        /// 判断NPC是否已到达当前目标点的一定容差范围内
        /// </summary>
        /// <param name="tolerance">容差距离</param>
        /// <returns>是否到达目标</returns>
        public bool IsAtTarget(float tolerance = 10f)
        {
            if (NPC == null)
                return false;

            return Vector2.Distance(NPC.Center, _currentTargetPos) <= tolerance;
        }

        /// <summary>
        /// 重新初始化移动控制器的位置（用于传送等场景）
        /// </summary>
        /// <param name="position">新位置</param>
        /// <param name="velocity">初始速度（可选）</param>
        public void ResetPosition(Vector2 position, Vector2? velocity = null)
        {
            _movementController?.Init(position, velocity);
            _currentTargetPos = position;
            _velocity = velocity ?? Vector2.Zero;
            if (NPC != null)
            {
                NPC.Center = position;
            }
        }

        /// <summary>
        /// 获取到目标的距离
        /// </summary>
        /// <returns>到目标的距离</returns>
        public float GetDistanceToTarget()
        {
            if (NPC == null)
                return float.MaxValue;

            return Vector2.Distance(NPC.Center, _currentTargetPos);
        }

        /// <summary>
        /// 获取到目标的方向向量（已标准化）
        /// </summary>
        /// <returns>到目标的方向向量</returns>
        public Vector2 GetDirectionToTarget()
        {
            if (NPC == null)
                return Vector2.Zero;

            Vector2 direction = _currentTargetPos - NPC.Center;
            return direction.Length() > 0 ? Vector2.Normalize(direction) : Vector2.Zero;
        }
        #endregion
    }
}
