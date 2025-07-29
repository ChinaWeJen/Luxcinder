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
        /// 存储事件类型到订阅者委托列表的映射
        /// </summary>
        private readonly Dictionary<Type, List<Delegate>> _subscribers = new();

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
            
            // 如果字典中不存在该事件类型，创建新的委托列表
            if (!_subscribers.ContainsKey(eventType))
            {
                _subscribers[eventType] = new List<Delegate>();
            }
            
            // 将处理器添加到对应事件类型的委托列表中
            _subscribers[eventType].Add(handler);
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
                List<Delegate> handlers = _subscribers[eventType];
                
                // 尝试移除指定的处理器
                bool removed = handlers.Remove(handler);
                
                // 如果列表为空，移除整个条目以节省内存
                if (handlers.Count == 0)
                {
                    _subscribers.Remove(eventType);
                }
                
                return removed;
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
                List<Delegate> handlers = _subscribers[eventType];
                
                // 遍历所有订阅者并调用其处理器
                // 使用 ToArray() 创建副本以避免在迭代过程中修改集合的问题
                foreach (Delegate handler in handlers.ToArray())
                {
                    try
                    {
                        // 使用 DynamicInvoke 调用处理器
                        handler.DynamicInvoke(eventInstance);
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
        }

        /// <summary>
        /// 获取指定事件类型的订阅者数量
        /// </summary>
        /// <typeparam name="T">事件类型</typeparam>
        /// <returns>订阅者数量</returns>
        public int GetSubscriberCount<T>() where T : IEvent
        {
            Type eventType = typeof(T);
            return _subscribers.ContainsKey(eventType) ? _subscribers[eventType].Count : 0;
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
            return _subscribers.ContainsKey(eventType) && _subscribers[eventType].Count > 0;
        }
    }
}
