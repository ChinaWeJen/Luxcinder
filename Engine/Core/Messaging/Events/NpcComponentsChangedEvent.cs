using System;
using Terraria;

namespace Luxcinder.Engine.Core.Messaging.Events
{
    /// <summary>
    /// NPC组件变更事件
    /// 当NPC的组件被添加或移除时发布此事件
    /// 用于通知EngineSystem更新原型缓存
    /// </summary>
    public struct NpcComponentsChangedEvent : IEvent
    {
        /// <summary>
        /// 发生组件变更的NPC
        /// </summary>
        public readonly NPC Npc;

        /// <summary>
        /// 变更的组件类型
        /// </summary>
        public readonly Type ComponentType;

        /// <summary>
        /// 是否为添加操作（true=添加，false=移除）
        /// </summary>
        public readonly bool IsAdded;

        /// <summary>
        /// 事件发生的时间戳
        /// </summary>
        public readonly DateTime Timestamp;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="npc">发生组件变更的NPC</param>
        /// <param name="componentType">变更的组件类型</param>
        /// <param name="isAdded">是否为添加操作</param>
        public NpcComponentsChangedEvent(NPC npc, Type componentType, bool isAdded)
        {
            Npc = npc ?? throw new ArgumentNullException(nameof(npc));
            ComponentType = componentType ?? throw new ArgumentNullException(nameof(componentType));
            IsAdded = isAdded;
            Timestamp = DateTime.UtcNow;
        }

        /// <summary>
        /// 转换为字符串表示
        /// </summary>
        /// <returns>字符串表示</returns>
        public override string ToString()
        {
            var action = IsAdded ? "添加" : "移除";
            return $"NpcComponentsChangedEvent: NPC[{Npc.whoAmI}] {action} {ComponentType.Name}";
        }
    }
}
