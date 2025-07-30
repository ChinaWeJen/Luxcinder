using System;
using Luxcinder.Engine.Core.Components;
using Luxcinder.Engine.Core.Messaging.Events;
using Terraria;
using CoreEntity = Luxcinder.Engine.Core.Entity;

namespace Luxcinder.Engine.Systems.AI
{
    /// <summary>
    /// 生命值监视组件 - 负责监控NPC的生命值状态并更新到黑板
    /// </summary>
    public class HealthMonitorComponent : ComponentBase
    {
        /// <summary>
        /// 更新优先级，设置为较高优先级以确保生命值数据及时更新
        /// </summary>
        public override int UpdatePriority => 10;

        /// <summary>
        /// 初始化组件
        /// </summary>
        /// <param name="entity">要附加到的Entity</param>
        public override void Initialize(CoreEntity entity)
        {
            base.Initialize(entity);

            // 订阅伤害事件
            Entity.InstanceEventBus.Subscribe<DamageTakenEvent>(OnDamageTaken);
        }

        /// <summary>
        /// 每帧更新生命值数据到黑板
        /// </summary>
        public override void AI()
        {
            if (NPC == null)
                return;

            // 获取当前生命值和最大生命值
            int currentLife = NPC.life;
            int maxLife = NPC.lifeMax;

            // 计算生命值百分比
            float healthPercentage = maxLife > 0 ? (float)currentLife / maxLife : 0f;

            // 更新到黑板
            Entity.Blackboard.Set("HealthPercentage", healthPercentage);
            Entity.Blackboard.Set("CurrentLife", currentLife);
            Entity.Blackboard.Set("MaxLife", maxLife);

            // 计算生命值损失百分比（用于阶段切换等逻辑）
            float healthLossPercentage = 1f - healthPercentage;
            Entity.Blackboard.Set("HealthLossPercentage", healthLossPercentage);

            // 设置生命值状态标记
            Entity.Blackboard.Set("IsLowHealth", healthPercentage < 0.3f);
            Entity.Blackboard.Set("IsCriticalHealth", healthPercentage < 0.1f);
            Entity.Blackboard.Set("IsNearDeath", healthPercentage < 0.05f);
        }

        /// <summary>
        /// 处理伤害事件，更新黑板状态
        /// </summary>
        /// <param name="e">伤害事件数据</param>
        private void OnDamageTaken(DamageTakenEvent e)
        {
            // 更新受伤时间
            Entity.Blackboard.Set("LastDamageTime", (float)Main.GameUpdateCount / 60f);
            Entity.Blackboard.Set("ShowDamageEffects", true);

            // 根据累计伤害设置愤怒等级
            // 这里可以根据具体需求调整逻辑
            if (e.DamageDone > 0)
            {
                // 基于伤害值的简单愤怒等级计算
                float damageRatio = (float)e.DamageDone / 100f; // 假设100为基准伤害
                if (damageRatio > 0.5f)
                {
                    Entity.Blackboard.Set("ShowAngerEffects", true);
                    float currentBerserkLevel = Entity.Blackboard.Get<float>("BerserkLevel", 0f);
                    Entity.Blackboard.Set("BerserkLevel", Math.Max(currentBerserkLevel, damageRatio * 0.3f));
                }
            }
        }

        /// <summary>
        /// 组件销毁时的清理
        /// </summary>
        public override void OnKill()
        {
            // 取消订阅事件总线事件
            Entity.InstanceEventBus.Unsubscribe<DamageTakenEvent>(OnDamageTaken);

            base.OnKill();
        }
    }
}
