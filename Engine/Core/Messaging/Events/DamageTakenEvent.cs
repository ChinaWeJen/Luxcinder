using Terraria;

namespace Luxcinder.Engine.Core.Messaging.Events
{
    /// <summary>
    /// 伤害受到事件 - 当Boss受到伤害时发布
    /// 用于解耦伤害跟踪组件和AI控制器组件之间的依赖关系
    /// </summary>
    public struct DamageTakenEvent : IEvent
    {
        /// <summary>
        /// 造成伤害的玩家（可能为null，如果是累积伤害触发）
        /// </summary>
        public readonly Player Player;

        /// <summary>
        /// 造成的伤害值
        /// </summary>
        public readonly int DamageDone;

        /// <summary>
        /// 击中信息（可能为null，如果是累积伤害触发）
        /// </summary>
        public readonly NPC.HitInfo HitInfo;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="player">造成伤害的玩家</param>
        /// <param name="damageDone">造成的伤害值</param>
        /// <param name="hitInfo">击中信息</param>
        public DamageTakenEvent(Player player, int damageDone, NPC.HitInfo hitInfo)
        {
            Player = player;
            DamageDone = damageDone;
            HitInfo = hitInfo;
        }

        /// <summary>
        /// 用于累积伤害触发的构造函数（无具体玩家和击中信息）
        /// </summary>
        /// <param name="damageDone">累积的伤害值</param>
        public DamageTakenEvent(int damageDone)
        {
            Player = null;
            DamageDone = damageDone;
            HitInfo = default;
        }
    }
}
