using Luxcinder.Engine.Core.Components;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Engine.Core.DataStructures
{
    /// <summary>
    /// 黑板系统使用示例组件
    /// 展示如何在组件中使用黑板进行数据共享
    /// </summary>
    public class BlackboardExampleComponent : ComponentBase
    {
        public override int UpdatePriority => 50;

        public override void AI()
        {
            // 示例1: 从黑板获取目标玩家
            var targetPlayer = Owner.Blackboard.Get<Player>("Target");
            if (targetPlayer != null)
            {
                // 计算到目标的距离
                float distanceToTarget = Vector2.Distance(NPC.Center, targetPlayer.Center);
                
                // 将距离信息存入黑板，供其他组件使用
                Owner.Blackboard.Set("DistanceToTarget", distanceToTarget);
                
                // 根据距离设置愤怒状态
                bool isAngry = distanceToTarget < 200f;
                Owner.Blackboard.Set("IsAngry", isAngry);
            }

            // 示例2: 检查黑板中是否存在特定数据
            if (Owner.Blackboard.Has("LastAttackTime"))
            {
                var lastAttackTime = Owner.Blackboard.Get<float>("LastAttackTime");
                var currentTime = Main.GameUpdateCount / 60f; // 转换为秒
                
                // 如果距离上次攻击超过3秒，可以再次攻击
                if (currentTime - lastAttackTime > 3f)
                {
                    Owner.Blackboard.Set("CanAttack", true);
                }
            }
            else
            {
                // 首次运行，设置初始攻击时间
                Owner.Blackboard.Set("LastAttackTime", Main.GameUpdateCount / 60f);
                Owner.Blackboard.Set("CanAttack", true);
            }

            // 示例3: 使用 TryGet 模式安全获取数据
            if (Owner.Blackboard.TryGet<bool>("IsAngry", out bool angry) && angry)
            {
                // 愤怒状态下的行为
                NPC.damage = (int)(NPC.defDamage * 1.5f); // 增加伤害
                
                // 设置愤怒持续时间
                Owner.Blackboard.Set("AngerDuration", 5f); // 5秒愤怒时间
            }
            else
            {
                // 正常状态
                NPC.damage = NPC.defDamage;
            }

            // 示例4: 管理临时状态
            if (Owner.Blackboard.TryGet<float>("AngerDuration", out float angerDuration))
            {
                angerDuration -= 1f / 60f; // 减少愤怒时间
                
                if (angerDuration <= 0f)
                {
                    // 愤怒时间结束，移除相关状态
                    Owner.Blackboard.Remove("IsAngry");
                    Owner.Blackboard.Remove("AngerDuration");
                }
                else
                {
                    Owner.Blackboard.Set("AngerDuration", angerDuration);
                }
            }

            // 示例5: 存储复杂数据类型
            var currentPosition = NPC.Center;
            Owner.Blackboard.Set("CurrentPosition", currentPosition);
            
            // 获取上一帧的位置来计算移动方向
            var lastPosition = Owner.Blackboard.Get<Vector2>("LastPosition", currentPosition);
            var movementDirection = (currentPosition - lastPosition).SafeNormalize(Vector2.Zero);
            Owner.Blackboard.Set("MovementDirection", movementDirection);
            Owner.Blackboard.Set("LastPosition", currentPosition);
        }

        public override void OnKill()
        {
            // 清理黑板数据（可选，因为NPC死亡时整个实例都会被销毁）
            Owner.Blackboard.Clear();
        }
    }

    /// <summary>
    /// 另一个示例组件，展示如何读取其他组件写入的黑板数据
    /// </summary>
    public class BlackboardReaderComponent : ComponentBase
    {
        public override int UpdatePriority => 100; // 较低优先级，在其他组件之后执行

        public override void AI()
        {
            // 读取其他组件设置的数据
            var distanceToTarget = Owner.Blackboard.Get<float>("DistanceToTarget", float.MaxValue);
            var isAngry = Owner.Blackboard.Get<bool>("IsAngry", false);
            var canAttack = Owner.Blackboard.Get<bool>("CanAttack", false);

            // 基于黑板数据做出决策
            if (canAttack && distanceToTarget < 100f)
            {
                // 执行攻击逻辑
                PerformAttack();
                
                // 更新攻击时间
                Owner.Blackboard.Set("LastAttackTime", Main.GameUpdateCount / 60f);
                Owner.Blackboard.Set("CanAttack", false);
            }

            // 根据愤怒状态调整行为
            if (isAngry)
            {
                // 愤怒时更积极地追击
                var movementDirection = Owner.Blackboard.Get<Vector2>("MovementDirection");
                NPC.velocity += movementDirection * 0.5f;
            }
        }

        private void PerformAttack()
        {
            // 攻击逻辑实现
            // 这里只是示例，实际攻击逻辑会更复杂
        }
    }
}
