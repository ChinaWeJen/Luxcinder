using System;
using System.Collections.Generic;

namespace Luxcinder.Engine.Core.Messaging
{
    /// <summary>
    /// 事件总线实例化类，负责管理事件的订阅和发布
    /// 每个 EnemyBase 实例都会拥有自己的 EventBus 实例，避免不同实例间的事件串扰
    /// </summary>
    public class EventBus
    {
        /// <summary>
        /// 存储事件类型到多播委托的映射
        /// 使用多播委托替代委托列表以提升性能，避免 DynamicInvoke 的开销
        /// </summary>
        private readonly Dictionary<Type, Delegate> _subscribers = new();

        /// <summary>
        /// 订阅指定类型的事件
        /// </summary>
        /// <typeparam name="T">事件类型，必须实现 IEvent 接口</typeparam>
        /// <param name="handler">事件处理器</param>
        public void Subscribe<T>(Action<T> handler) where T : IEvent
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            Type eventType = typeof(T);

            // 如果字典中不存在该事件类型，直接存入处理器
            if (!_subscribers.ContainsKey(eventType))
            {
                _subscribers[eventType] = handler;
            }
            else
            {
                // 如果已存在，使用 Delegate.Combine 将新的处理器添加到现有的多播委托中
                _subscribers[eventType] = Delegate.Combine(_subscribers[eventType], handler);
            }
        }

        /// <summary>
        /// 取消订阅指定类型的事件
        /// </summary>
        /// <typeparam name="T">事件类型，必须实现 IEvent 接口</typeparam>
        /// <param name="handler">要取消的事件处理器</param>
        /// <returns>如果成功取消订阅返回 true，否则返回 false</returns>
        public bool Unsubscribe<T>(Action<T> handler) where T : IEvent
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            Type eventType = typeof(T);

            // 如果字典中存在该事件类型
            if (_subscribers.ContainsKey(eventType))
            {
                Delegate currentDelegate = _subscribers[eventType];

                // 使用 Delegate.Remove 从多播委托中移除指定的处理器
                Delegate newDelegate = Delegate.Remove(currentDelegate, handler);

                // 如果移除后委托变为 null，则从字典中移除该事件类型
                if (newDelegate == null)
                {
                    _subscribers.Remove(eventType);
                }
                else
                {
                    _subscribers[eventType] = newDelegate;
                }

                // 如果委托发生了变化，说明移除成功
                return newDelegate != currentDelegate;
            }

            return false;
        }

        /// <summary>
        /// 发布指定类型的事件
        /// </summary>
        /// <typeparam name="T">事件类型，必须实现 IEvent 接口</typeparam>
        /// <param name="eventInstance">要发布的事件实例</param>
        public void Publish<T>(T eventInstance) where T : IEvent
        {
            if (eventInstance == null)
                throw new ArgumentNullException(nameof(eventInstance));

            Type eventType = typeof(T);

            // 如果字典中存在该事件类型的订阅者
            if (_subscribers.ContainsKey(eventType))
            {
                Delegate handler = _subscribers[eventType];

                try
                {
                    // 直接将委托转换为强类型的 Action<T> 并调用
                    // 这将编译成直接的方法调用，完全消除了反射带来的性能开销
                    ((Action<T>)handler)(eventInstance);
                }
                catch (Exception ex)
                {
                    // 在实际项目中，这里应该使用适当的日志系统
                    // 目前简单地忽略异常以避免一个处理器的错误影响其他处理器
                    // TODO: 添加适当的错误处理和日志记录
                    System.Diagnostics.Debug.WriteLine($"事件处理器执行时发生异常: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 获取指定事件类型的订阅者数量
        /// </summary>
        /// <typeparam name="T">事件类型</typeparam>
        /// <returns>订阅者数量</returns>
        public int GetSubscriberCount<T>() where T : IEvent
        {
            Type eventType = typeof(T);
            if (!_subscribers.ContainsKey(eventType))
                return 0;

            // 对于多播委托，通过 GetInvocationList() 获取调用列表的长度
            return _subscribers[eventType].GetInvocationList().Length;
        }

        /// <summary>
        /// 清除所有事件订阅
        /// </summary>
        public void Clear()
        {
            _subscribers.Clear();
        }

        /// <summary>
        /// 检查是否有指定类型事件的订阅者
        /// </summary>
        /// <typeparam name="T">事件类型</typeparam>
        /// <returns>如果有订阅者返回 true，否则返回 false</returns>
        public bool HasSubscribers<T>() where T : IEvent
        {
            Type eventType = typeof(T);
            return _subscribers.ContainsKey(eventType);
        }
    }
}
