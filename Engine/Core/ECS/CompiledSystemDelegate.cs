using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Engine.Core.ECS
{
    /// <summary>
    /// 编译后的系统委托
    /// 包含系统的Update方法调用委托和相关元数据
    /// </summary>
    public class CompiledSystemDelegate
    {
        /// <summary>
        /// 编译后的Update方法委托
        /// 参数：(NPC npc, GameTime gameTime, object[] components)
        /// </summary>
        public Action<NPC, GameTime, object[]> UpdateDelegate { get; set; }

        /// <summary>
        /// 系统所需的组件类型数组，按RequiresAttribute中的顺序排列
        /// </summary>
        public Type[] ComponentTypes { get; set; }

        /// <summary>
        /// 系统名称，用于调试和错误报告
        /// </summary>
        public string SystemName { get; set; }

        /// <summary>
        /// 是否使用组件注入模式
        /// true: 使用新的组件注入Update方法
        /// false: 回退到传统的Update(NPC, GameTime)方法
        /// </summary>
        public bool UsesComponentInjection { get; set; }

        /// <summary>
        /// 传统模式的Update方法委托（向后兼容）
        /// </summary>
        public Action<NPC, GameTime> LegacyUpdateDelegate { get; set; }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="systemName">系统名称</param>
        public CompiledSystemDelegate(string systemName)
        {
            SystemName = systemName;
            ComponentTypes = new Type[0];
            UsesComponentInjection = false;
        }

        /// <summary>
        /// 调用系统的Update方法
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <param name="gameTime">游戏时间</param>
        /// <param name="components">组件数组（仅在组件注入模式下使用）</param>
        public void Invoke(NPC npc, GameTime gameTime, object[] components = null)
        {
            try
            {
                if (UsesComponentInjection)
                {
                    if (UpdateDelegate == null)
                        throw new InvalidOperationException($"系统 {SystemName} 的组件注入委托未初始化");
                    
                    if (components == null || components.Length != ComponentTypes.Length)
                        throw new ArgumentException($"系统 {SystemName} 需要 {ComponentTypes.Length} 个组件，但提供了 {components?.Length ?? 0} 个");

                    UpdateDelegate(npc, gameTime, components);
                }
                else
                {
                    if (LegacyUpdateDelegate == null)
                        throw new InvalidOperationException($"系统 {SystemName} 的传统委托未初始化");

                    LegacyUpdateDelegate(npc, gameTime);
                }
            }
            catch (Exception ex)
            {
                // 包装异常以提供更好的调试信息
                throw new SystemExecutionException($"执行系统 {SystemName} 时发生错误", ex);
            }
        }

        /// <summary>
        /// 转换为字符串表示
        /// </summary>
        /// <returns>字符串表示</returns>
        public override string ToString()
        {
            var mode = UsesComponentInjection ? "组件注入" : "传统模式";
            var componentInfo = ComponentTypes.Length > 0 
                ? $", 组件: [{string.Join(", ", Array.ConvertAll(ComponentTypes, t => t.Name))}]"
                : "";
            
            return $"CompiledSystemDelegate[{SystemName}, {mode}{componentInfo}]";
        }
    }

    /// <summary>
    /// 系统执行异常
    /// </summary>
    public class SystemExecutionException : Exception
    {
        public SystemExecutionException(string message) : base(message) { }
        public SystemExecutionException(string message, Exception innerException) : base(message, innerException) { }
    }
}
