using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Luxcinder.Engine.Components.AI;
using Luxcinder.Engine.Components.Test;
using Luxcinder.Engine.Core.Systems;
using Luxcinder.Engine.Systems.Test;

namespace Luxcinder.Engine.Core.ECS
{
    /// <summary>
    /// 组件注入功能测试类
    /// 验证新的组件参数注入机制的正确性
    /// </summary>
    public static class ComponentInjectionTest
    {
        /// <summary>
        /// 运行所有组件注入测试
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine("开始组件注入测试...");
            
            TestCompiledSystemDelegate();
            TestSystemDelegateCreation();
            TestComponentInjectionExecution();
            TestLegacySystemCompatibility();
            
            Console.WriteLine("组件注入测试完成！");
        }

        /// <summary>
        /// 测试CompiledSystemDelegate基本功能
        /// </summary>
        private static void TestCompiledSystemDelegate()
        {
            Console.WriteLine("测试 CompiledSystemDelegate 基本功能...");
            
            var compiledDelegate = new CompiledSystemDelegate("TestSystem");
            compiledDelegate.ComponentTypes = new Type[] { typeof(AIComponent), typeof(TransformComponent) };
            compiledDelegate.UsesComponentInjection = true;
            
            if (compiledDelegate.SystemName == "TestSystem" && 
                compiledDelegate.ComponentTypes.Length == 2 &&
                compiledDelegate.UsesComponentInjection)
            {
                Console.WriteLine("✓ CompiledSystemDelegate 基本功能测试通过");
            }
            else
            {
                Console.WriteLine("✗ CompiledSystemDelegate 基本功能测试失败");
            }
        }

        /// <summary>
        /// 测试系统委托创建
        /// </summary>
        private static void TestSystemDelegateCreation()
        {
            Console.WriteLine("测试系统委托创建...");
            
            try
            {
                // 创建一个测试系统
                var testSystem = new TestMovementSystem();
                
                // 验证系统有正确的RequiresAttribute
                var requiresAttr = testSystem.GetType().GetCustomAttributes(typeof(RequiresAttribute), true)
                    .FirstOrDefault() as RequiresAttribute;
                
                if (requiresAttr != null && requiresAttr.ComponentTypes.Length == 2)
                {
                    Console.WriteLine("✓ 系统委托创建测试通过");
                }
                else
                {
                    Console.WriteLine("✗ 系统委托创建测试失败 - RequiresAttribute不正确");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ 系统委托创建测试失败 - 异常: {ex.Message}");
            }
        }

        /// <summary>
        /// 测试组件注入执行
        /// </summary>
        private static void TestComponentInjectionExecution()
        {
            Console.WriteLine("测试组件注入执行...");
            
            try
            {
                // 创建模拟的NPC和组件
                var mockNpc = CreateMockNPC();
                var gameTime = new GameTime();
                
                // 创建组件实例
                var transform = new TransformComponent(Vector2.Zero);
                var velocity = new VelocityComponent(Vector2.One);
                
                // 创建测试系统
                var testSystem = new TestMovementSystem();
                
                // 直接调用Update方法验证参数注入
                var initialPosition = transform.Position;
                testSystem.Update(mockNpc, gameTime, transform, velocity);
                
                // 验证组件状态是否被正确修改
                if (transform.Position != initialPosition)
                {
                    Console.WriteLine("✓ 组件注入执行测试通过");
                }
                else
                {
                    Console.WriteLine("✗ 组件注入执行测试失败 - 组件状态未被修改");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ 组件注入执行测试失败 - 异常: {ex.Message}");
            }
        }

        /// <summary>
        /// 测试传统系统兼容性
        /// </summary>
        private static void TestLegacySystemCompatibility()
        {
            Console.WriteLine("测试传统系统兼容性...");
            
            try
            {
                // 创建一个没有RequiresAttribute的传统系统
                var legacySystem = new LegacyTestSystem();
                
                // 验证系统没有RequiresAttribute
                var requiresAttr = legacySystem.GetType().GetCustomAttributes(typeof(RequiresAttribute), true)
                    .FirstOrDefault() as RequiresAttribute;
                
                if (requiresAttr == null)
                {
                    Console.WriteLine("✓ 传统系统兼容性测试通过");
                }
                else
                {
                    Console.WriteLine("✗ 传统系统兼容性测试失败 - 意外的RequiresAttribute");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ 传统系统兼容性测试失败 - 异常: {ex.Message}");
            }
        }

        /// <summary>
        /// 创建模拟的NPC用于测试
        /// </summary>
        /// <returns>模拟的NPC实例</returns>
        private static NPC CreateMockNPC()
        {
            // 注意：这是一个简化的模拟，实际使用中需要完整的NPC初始化
            var npc = new NPC();
            npc.SetDefaults(1); // 使用默认的NPC类型
            return npc;
        }

        /// <summary>
        /// 传统测试系统（用于兼容性测试）
        /// </summary>
        private class LegacyTestSystem : INpcSystem
        {
            public void Update(NPC npc, GameTime gameTime)
            {
                // 传统的Update方法实现
                // 这个方法应该能够通过传统模式的委托调用
            }
        }
    }
}
