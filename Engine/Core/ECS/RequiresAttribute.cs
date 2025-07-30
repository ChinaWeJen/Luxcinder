using System;

namespace Luxcinder.Engine.Core.ECS
{
    /// <summary>
    /// 系统依赖声明特性
    /// 用于声明一个系统需要哪些组件类型才能处理NPC
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
    public class RequiresAttribute : Attribute
    {
        /// <summary>
        /// 系统所需的组件类型数组
        /// </summary>
        public Type[] ComponentTypes { get; }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="componentTypes">系统所需的组件类型</param>
        public RequiresAttribute(params Type[] componentTypes)
        {
            ComponentTypes = componentTypes ?? throw new ArgumentNullException(nameof(componentTypes));
        }

        /// <summary>
        /// 获取此特性对应的原型
        /// </summary>
        /// <returns>原型对象</returns>
        public Archetype GetArchetype()
        {
            return new Archetype(ComponentTypes);
        }
    }
}
