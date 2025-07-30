using System;

namespace Luxcinder.Engine.Core.Messaging
{
    /// <summary>
    /// 全局事件总线
    /// 用于跨系统的事件通信，特别是EngineGNPC与EngineSystem之间的通信
    /// </summary>
    public static class GlobalEventBus
    {
        /// <summary>
        /// 全局事件总线实例
        /// </summary>
        private static readonly EventBus _instance = new EventBus();

        /// <summary>
        /// 获取全局事件总线实例
        /// </summary>
        public static EventBus Instance => _instance;

        /// <summary>
        /// 订阅指定类型的事件
        /// </summary>
        /// <typeparam name="T">事件类型</typeparam>
        /// <param name="handler">事件处理器</param>
        public static void Subscribe<T>(Action<T> handler) where T : IEvent
        {
            _instance.Subscribe(handler);
        }

        /// <summary>
        /// 取消订阅指定类型的事件
        /// </summary>
        /// <typeparam name="T">事件类型</typeparam>
        /// <param name="handler">事件处理器</param>
        public static void Unsubscribe<T>(Action<T> handler) where T : IEvent
        {
            _instance.Unsubscribe(handler);
        }

        /// <summary>
        /// 发布指定类型的事件
        /// </summary>
        /// <typeparam name="T">事件类型</typeparam>
        /// <param name="eventInstance">要发布的事件实例</param>
        public static void Publish<T>(T eventInstance) where T : IEvent
        {
            _instance.Publish(eventInstance);
        }

        /// <summary>
        /// 清除所有订阅者（主要用于测试和清理）
        /// </summary>
        public static void Clear()
        {
            _instance.Clear();
        }
    }
}
