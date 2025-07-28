using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Core.Components
{
    /// <summary>
    /// Boss黑板 - 用于存储所有Boss共享状态的数据容器
    /// 提供AI组件和视觉组件之间的解耦通信机制
    /// </summary>
    public class BossBlackboard
    {
        #region 攻击状态
        /// <summary>
        /// 是否正在蓄力
        /// </summary>
        public bool IsCharging { get; set; }

        /// <summary>
        /// 是否正在冲刺
        /// </summary>
        public bool IsRushing { get; set; }

        /// <summary>
        /// 是否正在施放技能
        /// </summary>
        public bool IsCasting { get; set; }

        /// <summary>
        /// 是否正在传送
        /// </summary>
        public bool IsTeleporting { get; set; }

        /// <summary>
        /// 是否处于无敌状态
        /// </summary>
        public bool IsInvulnerable { get; set; }
        #endregion

        #region 状态强度
        /// <summary>
        /// 狂暴等级 (0.0 到 1.0)
        /// 用于控制动画速度、特效强度等
        /// </summary>
        public float BerserkLevel { get; set; }

        /// <summary>
        /// 蓄力进度 (0.0 到 1.0)
        /// 用于显示蓄力动画和特效
        /// </summary>
        public float ChargeProgress { get; set; }

        /// <summary>
        /// 生命值百分比 (0.0 到 1.0)
        /// 用于触发不同生命值阶段的视觉效果
        /// </summary>
        public float HealthPercentage { get; set; }
        #endregion

        #region 方向和目标
        /// <summary>
        /// 瞄准方向
        /// 用于控制Boss朝向和弹幕发射方向
        /// </summary>
        public Vector2 AimDirection { get; set; }

        /// <summary>
        /// 目标位置
        /// 用于移动动画和预测性视觉效果
        /// </summary>
        public Vector2 TargetPosition { get; set; }

        /// <summary>
        /// 移动速度
        /// 用于控制移动相关的动画效果
        /// </summary>
        public Vector2 MovementVelocity { get; set; }
        #endregion

        #region 阶段信息
        /// <summary>
        /// 当前阶段ID
        /// </summary>
        public int CurrentPhase { get; set; }

        /// <summary>
        /// 当前攻击模式ID
        /// </summary>
        public string CurrentAttackId { get; set; }

        /// <summary>
        /// 阶段转换进度 (0.0 到 1.0)
        /// 用于阶段转换时的视觉效果
        /// </summary>
        public float PhaseTransitionProgress { get; set; }
        #endregion

        #region 视觉效果控制
        /// <summary>
        /// 是否应该显示愤怒特效
        /// </summary>
        public bool ShowAngerEffects { get; set; }

        /// <summary>
        /// 是否应该显示受伤特效
        /// </summary>
        public bool ShowDamageEffects { get; set; }

        /// <summary>
        /// 特效强度倍数
        /// </summary>
        public float EffectIntensity { get; set; } = 1.0f;

        /// <summary>
        /// 自定义颜色调制
        /// </summary>
        public Color ColorTint { get; set; } = Color.White;
        #endregion

        #region 时间信息
        /// <summary>
        /// 当前攻击开始时间
        /// </summary>
        public float AttackStartTime { get; set; }

        /// <summary>
        /// 上次受伤时间
        /// </summary>
        public float LastDamageTime { get; set; }

        /// <summary>
        /// 阶段开始时间
        /// </summary>
        public float PhaseStartTime { get; set; }
        #endregion

        #region 构造函数
        /// <summary>
        /// 创建Boss黑板实例
        /// </summary>
        public BossBlackboard()
        {
            Reset();
        }
        #endregion

        #region 公共方法
        /// <summary>
        /// 重置所有状态到默认值
        /// </summary>
        public void Reset()
        {
            // 攻击状态
            IsCharging = false;
            IsRushing = false;
            IsCasting = false;
            IsTeleporting = false;
            IsInvulnerable = false;

            // 状态强度
            BerserkLevel = 0f;
            ChargeProgress = 0f;
            HealthPercentage = 1f;

            // 方向和目标
            AimDirection = Vector2.UnitX;
            TargetPosition = Vector2.Zero;
            MovementVelocity = Vector2.Zero;

            // 阶段信息
            CurrentPhase = 0;
            CurrentAttackId = string.Empty;
            PhaseTransitionProgress = 0f;

            // 视觉效果控制
            ShowAngerEffects = false;
            ShowDamageEffects = false;
            EffectIntensity = 1.0f;
            ColorTint = Color.White;

            // 时间信息
            AttackStartTime = -1f;
            LastDamageTime = -1f;
            PhaseStartTime = -1f;
        }

        /// <summary>
        /// 更新生命值百分比
        /// </summary>
        /// <param name="currentLife">当前生命值</param>
        /// <param name="maxLife">最大生命值</param>
        public void UpdateHealthPercentage(int currentLife, int maxLife)
        {
            HealthPercentage = maxLife > 0 ? (float)currentLife / maxLife : 0f;
        }

        /// <summary>
        /// 设置瞄准目标
        /// </summary>
        /// <param name="from">起始位置</param>
        /// <param name="to">目标位置</param>
        public void SetAimTarget(Vector2 from, Vector2 to)
        {
            AimDirection = (to - from).SafeNormalize(Vector2.UnitX);
            TargetPosition = to;
        }

        /// <summary>
        /// 开始攻击
        /// </summary>
        /// <param name="attackId">攻击ID</param>
        /// <param name="currentTime">当前时间</param>
        public void StartAttack(string attackId, float currentTime)
        {
            CurrentAttackId = attackId;
            AttackStartTime = currentTime;
        }

        /// <summary>
        /// 结束攻击
        /// </summary>
        public void EndAttack()
        {
            CurrentAttackId = string.Empty;
            AttackStartTime = -1f;
            IsCharging = false;
            IsRushing = false;
            IsCasting = false;
            IsTeleporting = false;
            ChargeProgress = 0f;
        }

        /// <summary>
        /// 进入新阶段
        /// </summary>
        /// <param name="phaseId">阶段ID</param>
        /// <param name="currentTime">当前时间</param>
        public void EnterPhase(int phaseId, float currentTime)
        {
            CurrentPhase = phaseId;
            PhaseStartTime = currentTime;
            PhaseTransitionProgress = 0f;

            // 重置攻击状态
            EndAttack();
        }

        /// <summary>
        /// 记录受伤
        /// </summary>
        /// <param name="currentTime">当前时间</param>
        public void OnTakeDamage(float currentTime)
        {
            LastDamageTime = currentTime;
            ShowDamageEffects = true;
        }
        #endregion

        #region 调试信息
        /// <summary>
        /// 获取当前状态的调试字符串
        /// </summary>
        /// <returns>调试信息</returns>
        public override string ToString()
        {
            return $"BossBlackboard[Phase:{CurrentPhase}, Attack:{CurrentAttackId}, " +
                   $"Charging:{IsCharging}, Rushing:{IsRushing}, Health:{HealthPercentage:P1}]";
        }
        #endregion
    }
}
