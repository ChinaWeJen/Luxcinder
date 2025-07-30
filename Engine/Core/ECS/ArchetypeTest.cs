using System;
using System.Linq;
using Luxcinder.Engine.Components.AI;
using Luxcinder.Engine.Core.Messaging;

namespace Luxcinder.Engine.Core.ECS
{
    /// <summary>
    /// ECS重构测试类
    /// 验证Archetype、RequiresAttribute和事件系统的正确性
    /// </summary>
    public static class ArchetypeTest
    {
        /// <summary>
        /// 运行所有ECS相关测试
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine("开始 ECS 重构测试...");
            
            TestArchetypeBasics();
            TestArchetypeEquality();
            TestArchetypeMatching();
            TestRequiresAttribute();
            TestGlobalEventBus();
            
            Console.WriteLine("ECS 重构测试完成！");
        }

        /// <summary>
        /// 测试Archetype基本功能
        /// </summary>
        private static void TestArchetypeBasics()
        {
            Console.WriteLine("测试 Archetype 基本功能...");
            
            // 创建原型
            var archetype = new Archetype(typeof(AIComponent), typeof(string));
            
            // 测试组件检查
            if (archetype.HasComponent<AIComponent>() && archetype.HasComponent<string>())
            {
                Console.WriteLine("✓ Archetype 基本功能测试通过");
            }
            else
            {
                Console.WriteLine("✗ Archetype 基本功能测试失败");
            }
        }

        /// <summary>
        /// 测试Archetype相等性
        /// </summary>
        private static void TestArchetypeEquality()
        {
            Console.WriteLine("测试 Archetype 相等性...");
            
            var archetype1 = new Archetype(typeof(AIComponent), typeof(string));
            var archetype2 = new Archetype(typeof(string), typeof(AIComponent)); // 顺序不同
            var archetype3 = new Archetype(typeof(AIComponent));
            
            if (archetype1.Equals(archetype2) && !archetype1.Equals(archetype3))
            {
                Console.WriteLine("✓ Archetype 相等性测试通过");
            }
            else
            {
                Console.WriteLine("✗ Archetype 相等性测试失败");
            }
        }

        /// <summary>
        /// 测试Archetype匹配
        /// </summary>
        private static void TestArchetypeMatching()
        {
            Console.WriteLine("测试 Archetype 匹配...");
            
            var fullArchetype = new Archetype(typeof(AIComponent), typeof(string), typeof(int));
            var partialArchetype = new Archetype(typeof(AIComponent), typeof(string));
            
            if (fullArchetype.Contains(partialArchetype) && !partialArchetype.Contains(fullArchetype))
            {
                Console.WriteLine("✓ Archetype 匹配测试通过");
            }
            else
            {
                Console.WriteLine("✗ Archetype 匹配测试失败");
            }
        }

        /// <summary>
        /// 测试RequiresAttribute
        /// </summary>
        private static void TestRequiresAttribute()
        {
            Console.WriteLine("测试 RequiresAttribute...");
            
            var attr = new RequiresAttribute(typeof(AIComponent), typeof(string));
            var archetype = attr.GetArchetype();
            
            if (archetype.HasComponent<AIComponent>() && archetype.HasComponent<string>())
            {
                Console.WriteLine("✓ RequiresAttribute 测试通过");
            }
            else
            {
                Console.WriteLine("✗ RequiresAttribute 测试失败");
            }
        }

        /// <summary>
        /// 测试GlobalEventBus
        /// </summary>
        private static void TestGlobalEventBus()
        {
            Console.WriteLine("测试 GlobalEventBus...");
            
            bool eventReceived = false;
            
            // 订阅事件
            GlobalEventBus.Subscribe<EventBusTest.TestEvent>(evt => {
                eventReceived = true;
            });
            
            // 发布事件
            GlobalEventBus.Publish(new EventBusTest.TestEvent("Global Test"));
            
            if (eventReceived)
            {
                Console.WriteLine("✓ GlobalEventBus 测试通过");
            }
            else
            {
                Console.WriteLine("✗ GlobalEventBus 测试失败");
            }
            
            // 清理
            GlobalEventBus.Clear();
        }
    }
}
