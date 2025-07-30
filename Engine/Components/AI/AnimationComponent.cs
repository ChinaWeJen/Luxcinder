using Luxcinder.Engine.Core.Components;
using Microsoft.Xna.Framework;
using System;
using Terraria;
using CoreEntity = Luxcinder.Engine.Core.Entity;

namespace Luxcinder.Engine.Systems.AI
{
    /// <summary>
    /// 动画组件，完全封装NPC的视觉表现逻辑，包括帧动画、旋转、抖动等
    /// </summary>
    public class AnimationComponent : ComponentBase
    {
        #region 私有字段
        private float _animationSpeedMultiplier = 1.0f;
        private Vector2 _shakeOffset = Vector2.Zero;
        private float _currentShakeDuration = 0f; // 当前抖动持续时间
        private float _currentShakeIntensity = 0f; // 当前抖动强度
        private BossAIControllerComponent _bossAIController; // AI控制器引用
        #endregion

        #region 公共属性
        /// <summary>
        /// 当前动画速度倍数（只读）
        /// </summary>
        public float AnimationSpeedMultiplier => _animationSpeedMultiplier;

        /// <summary>
        /// 当前抖动偏移（只读）
        /// </summary>
        public Vector2 ShakeOffset => _shakeOffset;
        #endregion

        #region 初始化
        /// <summary>
        /// 初始化组件，获取AI控制器引用
        /// </summary>
        /// <param name="entity">要附加到的Entity</param>
        public override void Initialize(CoreEntity entity)
        {
            base.Initialize(entity);

            // 获取AI控制器引用（可选）
            _bossAIController = entity.GetComponent<BossAIControllerComponent>();
        }
        #endregion

        #region 核心更新逻辑
        /// <summary>
        /// 每帧更新动画逻辑，主要处理抖动效果和黑板响应
        /// </summary>
        public override void AI()
        {
            if (NPC == null)
                return;

            // 响应黑板状态
            RespondToBlackboard();

            // 更新动画速度倍数（从激活时的高速逐渐降回正常）
            UpdateAnimationSpeed();

            // 更新抖动效果
            UpdateShakeEffect();
        }

        /// <summary>
        /// 更新帧动画，由 BossBase 的 FindFrame 方法调用
        /// </summary>
        /// <param name="frameHeight">帧高度</param>
        /// <param name="velocity">移动速度（由调用者提供）</param>
        public void UpdateFrame(int frameHeight, Vector2 velocity = default)
        {
            if (NPC == null)
                return;

            // 倾斜动画逻辑
            UpdateTiltAnimation(velocity);

            // 精灵方向
            if (velocity.X != 0)
            {
                NPC.spriteDirection = velocity.X > 0 ? 1 : -1;
            }

            // 帧计数器更新
            NPC.frameCounter += _animationSpeedMultiplier;
            if (NPC.frameCounter >= 10f)
            {
                NPC.frameCounter = 0f;
                NPC.frame.Y = (NPC.frame.Y + frameHeight) %
                             (Main.npcFrameCount[NPC.type] * frameHeight);
            }
        }
        #endregion

        #region 私有方法
        /// <summary>
        /// 响应黑板状态，更新视觉效果
        /// </summary>
        private void RespondToBlackboard()
        {
            // 从Entity.Blackboard获取状态数据
            bool isCharging = Entity.Blackboard.Get<bool>("IsCharging", false);
            float chargeProgress = Entity.Blackboard.Get<float>("ChargeProgress", 0f);

            // 响应蓄力状态
            if (isCharging)
            {
                // 蓄力时的视觉效果
                ApplyShake(intensity: 2f * chargeProgress, durationInSeconds: 0.1f);

                // 根据蓄力进度调整动画速度
                SetAnimationSpeed(1f + chargeProgress * 2f);
            }

            // 响应冲刺状态
            bool isRushing = Entity.Blackboard.Get<bool>("IsRushing", false);
            if (isRushing)
            {
                // 冲刺时的强烈抖动
                ApplyShake(intensity: 5f, durationInSeconds: 0.2f);
                SetAnimationSpeed(3f);
            }

            // 响应施法状态
            bool isCasting = Entity.Blackboard.Get<bool>("IsCasting", false);
            if (isCasting)
            {
                // 施法时的轻微抖动
                ApplyShake(intensity: 1f, durationInSeconds: 0.05f);
            }

            // 响应狂暴等级
            float berserkLevel = Entity.Blackboard.Get<float>("BerserkLevel", 0f);
            if (berserkLevel > 0f)
            {
                // 根据狂暴等级调整动画速度
                float berserkSpeedMultiplier = 1f + berserkLevel * 1.5f;
                if (_animationSpeedMultiplier < berserkSpeedMultiplier)
                {
                    SetAnimationSpeed(berserkSpeedMultiplier);
                }
            }

            // 响应愤怒特效
            bool showAngerEffects = Entity.Blackboard.Get<bool>("ShowAngerEffects", false);
            if (showAngerEffects)
            {
                // 愤怒时的持续轻微抖动
                if (_currentShakeDuration <= 0f)
                {
                    ApplyShake(intensity: 1.5f, durationInSeconds: 0.3f);
                }
            }

            // 响应瞄准方向（更新旋转）
            Vector2 aimDirection = Entity.Blackboard.Get<Vector2>("AimDirection", Vector2.Zero);
            if (aimDirection != Vector2.Zero)
            {
                // 平滑转向瞄准方向
                float targetRotation = aimDirection.ToRotation();
                NPC.rotation = MathHelper.Lerp(NPC.rotation, targetRotation, 0.1f);
            }

            // 响应受伤效果
            bool showDamageEffects = Entity.Blackboard.Get<bool>("ShowDamageEffects", false);
            if (showDamageEffects)
            {
                // 受伤时的红色闪烁效果（这里只是示例，实际可能需要在绘制时处理）
                ApplyShake(intensity: 3f, durationInSeconds: 0.15f);

                // 重置受伤效果标志（避免持续触发）
                Entity.Blackboard.Set("ShowDamageEffects", false);
            }
        }

        /// <summary>
        /// 更新动画速度
        /// </summary>
        private void UpdateAnimationSpeed()
        {
            if (_animationSpeedMultiplier > 1.0f)
            {
                _animationSpeedMultiplier -=
                    0.05f * (float)Main.gameTimeCache.ElapsedGameTime.TotalSeconds * 60f;
                if (_animationSpeedMultiplier < 1.0f)
                    _animationSpeedMultiplier = 1.0f;
            }
        }

        /// <summary>
        /// 更新抖动效果
        /// </summary>
        private void UpdateShakeEffect()
        {
            if (_currentShakeDuration > 0f)
            {
                // 生成随机抖动偏移
                _shakeOffset = Main.rand.NextVector2Circular(_currentShakeIntensity, _currentShakeIntensity);

                // 减少持续时间
                _currentShakeDuration -= (float)Main.gameTimeCache.ElapsedGameTime.TotalSeconds;

                if (_currentShakeDuration <= 0f)
                {
                    // 抖动结束，重置偏移
                    _shakeOffset = Vector2.Zero;
                    _currentShakeDuration = 0f;
                    _currentShakeIntensity = 0f;
                }
            }
        }

        /// <summary>
        /// 更新倾斜动画
        /// </summary>
        /// <param name="velocity">移动速度</param>
        private void UpdateTiltAnimation(Vector2 velocity)
        {
            // 使用低通滤波平滑旋转角度
            float maxTiltAngle = MathHelper.ToRadians(30);
            float tiltFactor = 0.001f;
            float smoothingFactor = 0.1f; // 平滑因子，值越大过渡越平滑

            if (velocity.X != 0)
            {
                float tiltDirection = Math.Sign(velocity.X);
                float tiltMagnitude = Math.Min(Math.Abs(velocity.X) * tiltFactor, 1f);
                float targetRotation = tiltDirection * MathHelper.Lerp(0, maxTiltAngle, tiltMagnitude);

                // 使用线性插值平滑过渡
                NPC.rotation = MathHelper.Lerp(NPC.rotation, targetRotation, smoothingFactor);
            }
            else
            {
                // 平滑回归到0度
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, smoothingFactor);
            }
        }
        #endregion

        #region 公共API
        /// <summary>
        /// 应用抖动效果
        /// </summary>
        /// <param name="intensity">抖动强度</param>
        /// <param name="durationInSeconds">持续时间（秒）</param>
        public void ApplyShake(float intensity, float durationInSeconds)
        {
            _currentShakeIntensity = intensity;
            _currentShakeDuration = durationInSeconds;
        }

        /// <summary>
        /// 设置动画播放速度
        /// </summary>
        /// <param name="multiplier">速度倍数</param>
        public void SetAnimationSpeed(float multiplier)
        {
            _animationSpeedMultiplier = Math.Max(0.1f, multiplier); // 确保不会设置为0或负数
        }

        /// <summary>
        /// 重置动画状态
        /// </summary>
        public void ResetAnimation()
        {
            _animationSpeedMultiplier = 1.0f;
            _shakeOffset = Vector2.Zero;
            _currentShakeDuration = 0f;
            _currentShakeIntensity = 0f;

            if (NPC != null)
            {
                NPC.rotation = 0f;
                NPC.frameCounter = 0f;
            }
        }
        #endregion
    }
}
