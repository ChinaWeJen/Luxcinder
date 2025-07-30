using Luxcinder.Engine.Core.Components;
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
    }
}
