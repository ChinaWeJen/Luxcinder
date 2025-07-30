using System;
using System.Collections.Generic;
using System.Linq;

namespace Luxcinder.Engine.Core.ECS
{
    /// <summary>
    /// 原型类 - 表示一组组件类型的集合
    /// 用于ECS系统中对实体进行分类和高效查询
    /// </summary>
    public class Archetype : IEquatable<Archetype>
    {
        /// <summary>
        /// 组件类型集合
        /// </summary>
        public HashSet<Type> ComponentTypes { get; }

        /// <summary>
        /// 原型的哈希码，用于快速比较和字典查找
        /// </summary>
        private readonly int _hashCode;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="componentTypes">组件类型数组</param>
        public Archetype(params Type[] componentTypes)
        {
            if (componentTypes == null)
                throw new ArgumentNullException(nameof(componentTypes));

            ComponentTypes = new HashSet<Type>(componentTypes);
            _hashCode = ComputeHashCode();
        }

        /// <summary>
        /// 从组件类型集合构造原型
        /// </summary>
        /// <param name="componentTypes">组件类型集合</param>
        public Archetype(IEnumerable<Type> componentTypes)
        {
            if (componentTypes == null)
                throw new ArgumentNullException(nameof(componentTypes));

            ComponentTypes = new HashSet<Type>(componentTypes);
            _hashCode = ComputeHashCode();
        }

        /// <summary>
        /// 检查此原型是否包含指定的组件类型
        /// </summary>
        /// <param name="componentType">要检查的组件类型</param>
        /// <returns>如果包含则返回true</returns>
        public bool HasComponent(Type componentType)
        {
            return ComponentTypes.Contains(componentType);
        }

        /// <summary>
        /// 检查此原型是否包含指定的组件类型
        /// </summary>
        /// <typeparam name="T">要检查的组件类型</typeparam>
        /// <returns>如果包含则返回true</returns>
        public bool HasComponent<T>()
        {
            return ComponentTypes.Contains(typeof(T));
        }

        /// <summary>
        /// 检查此原型是否包含另一个原型的所有组件类型
        /// </summary>
        /// <param name="other">要检查的原型</param>
        /// <returns>如果包含所有组件类型则返回true</returns>
        public bool Contains(Archetype other)
        {
            if (other == null)
                return false;

            return other.ComponentTypes.All(type => ComponentTypes.Contains(type));
        }

        /// <summary>
        /// 检查此原型是否与指定的组件类型集合匹配
        /// </summary>
        /// <param name="requiredTypes">必需的组件类型</param>
        /// <returns>如果匹配则返回true</returns>
        public bool Matches(IEnumerable<Type> requiredTypes)
        {
            if (requiredTypes == null)
                return true;

            return requiredTypes.All(type => ComponentTypes.Contains(type));
        }

        /// <summary>
        /// 计算哈希码
        /// </summary>
        /// <returns>哈希码</returns>
        private int ComputeHashCode()
        {
            unchecked
            {
                int hash = 17;
                foreach (var type in ComponentTypes.OrderBy(t => t.FullName))
                {
                    hash = hash * 31 + type.GetHashCode();
                }
                return hash;
            }
        }

        #region IEquatable<Archetype> 实现

        /// <summary>
        /// 检查两个原型是否相等
        /// </summary>
        /// <param name="other">要比较的原型</param>
        /// <returns>如果相等则返回true</returns>
        public bool Equals(Archetype other)
        {
            if (other == null)
                return false;

            if (ReferenceEquals(this, other))
                return true;

            if (_hashCode != other._hashCode)
                return false;

            return ComponentTypes.SetEquals(other.ComponentTypes);
        }

        /// <summary>
        /// 检查与另一个对象是否相等
        /// </summary>
        /// <param name="obj">要比较的对象</param>
        /// <returns>如果相等则返回true</returns>
        public override bool Equals(object obj)
        {
            return Equals(obj as Archetype);
        }

        /// <summary>
        /// 获取哈希码
        /// </summary>
        /// <returns>哈希码</returns>
        public override int GetHashCode()
        {
            return _hashCode;
        }

        #endregion

        /// <summary>
        /// 转换为字符串表示
        /// </summary>
        /// <returns>字符串表示</returns>
        public override string ToString()
        {
            var typeNames = ComponentTypes.Select(t => t.Name).OrderBy(name => name);
            return $"Archetype[{string.Join(", ", typeNames)}]";
        }

        #region 静态方法

        /// <summary>
        /// 创建空原型
        /// </summary>
        /// <returns>空原型</returns>
        public static Archetype Empty => new Archetype();

        /// <summary>
        /// 从单个组件类型创建原型
        /// </summary>
        /// <typeparam name="T">组件类型</typeparam>
        /// <returns>原型</returns>
        public static Archetype Of<T>()
        {
            return new Archetype(typeof(T));
        }

        /// <summary>
        /// 从两个组件类型创建原型
        /// </summary>
        /// <typeparam name="T1">第一个组件类型</typeparam>
        /// <typeparam name="T2">第二个组件类型</typeparam>
        /// <returns>原型</returns>
        public static Archetype Of<T1, T2>()
        {
            return new Archetype(typeof(T1), typeof(T2));
        }

        /// <summary>
        /// 从三个组件类型创建原型
        /// </summary>
        /// <typeparam name="T1">第一个组件类型</typeparam>
        /// <typeparam name="T2">第二个组件类型</typeparam>
        /// <typeparam name="T3">第三个组件类型</typeparam>
        /// <returns>原型</returns>
        public static Archetype Of<T1, T2, T3>()
        {
            return new Archetype(typeof(T1), typeof(T2), typeof(T3));
        }

        #endregion
    }
}
