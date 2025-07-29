using System;
using System.Collections.Generic;

namespace Luxcinder.Engine.Core.DataStructures
{
    /// <summary>
    /// 黑板数据系统 - 类型安全的键值对数据存储，供组件之间共享数据
    /// </summary>
    public class Blackboard
    {
        private readonly Dictionary<string, object> _data = new();

        /// <summary>
        /// 向黑板中添加或更新一个键值对
        /// </summary>
        /// <typeparam name="T">值的类型</typeparam>
        /// <param name="key">键</param>
        /// <param name="value">值</param>
        /// <exception cref="ArgumentException">当键为空或null时抛出</exception>
        public void Set<T>(string key, T value)
        {
            if (string.IsNullOrEmpty(key))
                throw new ArgumentException("键不能为空或null", nameof(key));

            _data[key] = value;
        }

        /// <summary>
        /// 从黑板中获取一个值，如果键不存在或类型不匹配则返回默认值
        /// </summary>
        /// <typeparam name="T">期望的值类型</typeparam>
        /// <param name="key">键</param>
        /// <param name="defaultValue">默认值</param>
        /// <returns>获取到的值或默认值</returns>
        public T Get<T>(string key, T defaultValue = default)
        {
            if (string.IsNullOrEmpty(key))
                return defaultValue;

            if (_data.TryGetValue(key, out var value))
            {
                try
                {
                    // 尝试直接转换
                    if (value is T directCast)
                        return directCast;

                    // 尝试使用 Convert.ChangeType 进行类型转换
                    if (value != null && typeof(T) != typeof(object))
                    {
                        var convertedValue = Convert.ChangeType(value, typeof(T));
                        return (T)convertedValue;
                    }
                }
                catch
                {
                    // 转换失败，返回默认值
                }
            }

            return defaultValue;
        }

        /// <summary>
        /// 尝试从黑板中获取一个值，使用标准的 TryGetValue 模式
        /// </summary>
        /// <typeparam name="T">期望的值类型</typeparam>
        /// <param name="key">键</param>
        /// <param name="value">输出参数，获取到的值</param>
        /// <returns>如果成功获取并转换了值则返回 true，否则返回 false</returns>
        public bool TryGet<T>(string key, out T value)
        {
            value = default;

            if (string.IsNullOrEmpty(key))
                return false;

            if (_data.TryGetValue(key, out var rawValue))
            {
                try
                {
                    // 尝试直接转换
                    if (rawValue is T directCast)
                    {
                        value = directCast;
                        return true;
                    }

                    // 尝试使用 Convert.ChangeType 进行类型转换
                    if (rawValue != null && typeof(T) != typeof(object))
                    {
                        var convertedValue = Convert.ChangeType(rawValue, typeof(T));
                        value = (T)convertedValue;
                        return true;
                    }
                }
                catch
                {
                    // 转换失败
                }
            }

            return false;
        }

        /// <summary>
        /// 检查黑板中是否存在指定的键
        /// </summary>
        /// <param name="key">键</param>
        /// <returns>如果键存在则返回 true，否则返回 false</returns>
        public bool Has(string key)
        {
            if (string.IsNullOrEmpty(key))
                return false;

            return _data.ContainsKey(key);
        }

        /// <summary>
        /// 从黑板中移除一个键
        /// </summary>
        /// <param name="key">要移除的键</param>
        /// <returns>如果成功移除则返回 true，否则返回 false</returns>
        public bool Remove(string key)
        {
            if (string.IsNullOrEmpty(key))
                return false;

            return _data.Remove(key);
        }

        /// <summary>
        /// 清空整个黑板
        /// </summary>
        public void Clear()
        {
            _data.Clear();
        }

        /// <summary>
        /// 获取黑板中存储的键值对数量
        /// </summary>
        public int Count => _data.Count;

        /// <summary>
        /// 获取黑板中所有的键
        /// </summary>
        public IEnumerable<string> Keys => _data.Keys;
    }
}
