using Terraria;

namespace Luxcinder.Engine.Core.Messaging.Events
{
    /// <summary>
    /// 玩家受到伤害事件
    /// 当玩家受到来自此敌人的伤害时发布此事件
    /// </summary>
    public class PlayerDamagedEvent : IEvent
    {
        /// <summary>
        /// 受伤的玩家
        /// </summary>
        public Player Player { get; set; }

        /// <summary>
        /// 造成的伤害值
        /// </summary>
        public int Damage { get; set; }

        /// <summary>
        /// 伤害类型（可选）
        /// </summary>
        public string DamageType { get; set; }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="player">受伤的玩家</param>
        /// <param name="damage">伤害值</param>
        /// <param name="damageType">伤害类型</param>
        public PlayerDamagedEvent(Player player, int damage, string damageType = null)
        {
            Player = player;
            Damage = damage;
            DamageType = damageType;
        }
    }
}
