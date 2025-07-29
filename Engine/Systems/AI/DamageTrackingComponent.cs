using System.Collections.Generic;
using Luxcinder.Engine.Core.Components;
using Terraria;

namespace Luxcinder.Engine.Systems.AI
{
    /// <summary>
    /// 伤害跟踪组件 - 用于跟踪Boss受到的累计伤害，支持基于伤害的攻击触发条件
    /// </summary>
    public class DamageTrackingComponent : ComponentBase
    {
        #region 私有字段
        private float _damageAccumulator = 0f;
        private float _damageThreshold = 300f;
        private bool _thresholdTriggered = false;
        private float _lastResetTime = 0f;
        private readonly HashSet<float> _triggeredHealthLossThresholds = new HashSet<float>();
        #endregion

        #region 公共属性
        /// <summary>
        /// 累计受到的伤害
        /// </summary>
        public float TotalDamageTaken => _damageAccumulator;

        /// <summary>
        /// 伤害阈值
        /// </summary>
        public float DamageThreshold
        {
            get => _damageThreshold;
            set => _damageThreshold = value;
        }

        /// <summary>
        /// 是否已触发阈值
        /// </summary>
        public bool IsThresholdTriggered => _thresholdTriggered;

        /// <summary>
        /// 上次重置时间
        /// </summary>
        public float LastResetTime => _lastResetTime;
        #endregion

        #region 组件生命周期
        /// <summary>
        /// 初始化组件
        /// </summary>
        /// <param name="owner">要附加到的EnemyBase</param>
        public override void Initialize(EnemyBase owner)
        {
            base.Initialize(owner);
            Reset();
        }

        /// <summary>
        /// 当被物品击中时调用
        /// </summary>
        /// <param name="player">攻击的玩家</param>
        /// <param name="item">使用的物品</param>
        /// <param name="hit">击中信息</param>
        /// <param name="damageDone">造成的伤害</param>
        public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            RecordDamage(damageDone);
        }

        /// <summary>
        /// 当被弹幕击中时调用
        /// </summary>
        /// <param name="projectile">攻击的弹幕</param>
        /// <param name="hit">击中信息</param>
        /// <param name="damageDone">造成的伤害</param>
        public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            RecordDamage(damageDone);
        }
        #endregion

        #region 公共方法
        /// <summary>
        /// 记录受到的伤害
        /// </summary>
        /// <param name="damage">伤害值</param>
        public void RecordDamage(int damage)
        {
            _damageAccumulator += damage;

            // 检查是否达到阈值
            if (!_thresholdTriggered && _damageAccumulator >= _damageThreshold)
            {
                _thresholdTriggered = true;
                OnThresholdReached();
            }

            // 更新黑板状态
            UpdateBlackboard();
        }

        /// <summary>
        /// 检查是否达到指定的伤害阈值
        /// </summary>
        /// <param name="threshold">伤害阈值</param>
        /// <returns>是否达到阈值</returns>
        public bool HasReachedThreshold(float threshold)
        {
            return _damageAccumulator >= threshold;
        }

        /// <summary>
        /// 重置伤害计数器
        /// </summary>
        public void Reset()
        {
            _damageAccumulator = 0f;
            _thresholdTriggered = false;
            _lastResetTime = (float)Main.GameUpdateCount / 60f;
            _triggeredHealthLossThresholds.Clear(); // 清理已触发的生命值损失阈值
        }

        /// <summary>
        /// 设置新的伤害阈值并重置计数器
        /// </summary>
        /// <param name="newThreshold">新的伤害阈值</param>
        public void SetThreshold(float newThreshold)
        {
            _damageThreshold = newThreshold;
            Reset();
        }

        /// <summary>
        /// 获取伤害百分比（相对于阈值）
        /// </summary>
        /// <returns>伤害百分比（0.0-1.0+）</returns>
        public float GetDamagePercentage()
        {
            if (_damageThreshold <= 0)
                return 0f;
            return _damageAccumulator / _damageThreshold;
        }

        /// <summary>
        /// 检查是否可以触发基于伤害的攻击
        /// </summary>
        /// <param name="threshold">触发所需的伤害阈值</param>
        /// <param name="consumeDamage">是否消耗伤害值（从累积器中减去阈值）</param>
        /// <returns>是否可以触发</returns>
        public bool CanTriggerDamageBasedAttack(float threshold, bool consumeDamage = true)
        {
            // 检查累积伤害是否达到阈值
            bool canTrigger = _damageAccumulator >= threshold;

            // 如果满足条件且需要消耗伤害，则从累积器中减去阈值的值
            if (canTrigger && consumeDamage)
            {
                _damageAccumulator -= threshold;
            }

            return canTrigger;
        }

        /// <summary>
        /// 获取累计生命值损失百分比（基于最大生命值）
        /// </summary>
        /// <returns>生命值损失百分比（0.0-1.0）</returns>
        public float GetHealthLossPercentage()
        {
            if (NPC == null || NPC.lifeMax <= 0)
                return 0f;

            // 计算已损失的生命值
            int lostHealth = NPC.lifeMax - NPC.life;
            return (float)lostHealth / NPC.lifeMax;
        }

        /// <summary>
        /// 检查是否达到指定的生命值损失百分比阈值
        /// </summary>
        /// <param name="lossPercentage">生命值损失百分比阈值（0.0-1.0）</param>
        /// <returns>是否达到阈值</returns>
        public bool HasReachedHealthLossThreshold(float lossPercentage)
        {
            return GetHealthLossPercentage() >= lossPercentage;
        }

        /// <summary>
        /// 检查是否可以触发基于生命值损失的攻击（一次性触发）
        /// </summary>
        /// <param name="lossPercentage">触发所需的生命值损失百分比（0.0-1.0）</param>
        /// <returns>是否可以触发</returns>
        public bool CanTriggerOneTimeHealthLossAttack(float lossPercentage)
        {
            // 首先检查是否已经触发过这个阈值
            if (_triggeredHealthLossThresholds.Contains(lossPercentage))
            {
                return false;
            }

            // 检查是否达到生命值损失阈值
            if (GetHealthLossPercentage() >= lossPercentage)
            {
                // 标记这个阈值已经触发，防止重复触发
                _triggeredHealthLossThresholds.Add(lossPercentage);
                return true;
            }

            return false;
        }

        /// <summary>
        /// 检查是否可以触发基于生命值损失的攻击（可重复触发）
        /// </summary>
        /// <param name="lossPercentage">触发所需的生命值损失百分比（0.0-1.0）</param>
        /// <returns>是否可以触发</returns>
        public bool CanTriggerHealthLossBasedAttack(float lossPercentage)
        {
            return HasReachedHealthLossThreshold(lossPercentage);
        }
        #endregion

        #region 私有方法
        /// <summary>
        /// 当达到伤害阈值时调用
        /// </summary>
        private void OnThresholdReached()
        {
            // 可以在这里添加特殊效果，比如播放音效、显示特效等
            // 目前只是标记状态
        }

        /// <summary>
        /// 更新黑板状态
        /// </summary>
        private void UpdateBlackboard()
        {
            if (NPC?.ModNPC is EnemyBase enemyBase)
            {
                var aiController = enemyBase.GetComponent<BossAIControllerComponent>();
                var blackboard = aiController?.Blackboard;

                if (blackboard != null)
                {
                    // 更新受伤时间
                    blackboard.OnTakeDamage((float)Main.GameUpdateCount / 60f);

                    // 根据累计伤害设置愤怒等级
                    float damageRatio = GetDamagePercentage();
                    if (damageRatio > 0.5f)
                    {
                        blackboard.ShowAngerEffects = true;
                        blackboard.BerserkLevel = Math.Max(blackboard.BerserkLevel, damageRatio * 0.3f);
                    }
                }
            }
        }
        #endregion
    }
}
