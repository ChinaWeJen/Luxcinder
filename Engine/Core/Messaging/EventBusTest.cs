using System;
using System.Collections.Generic;

namespace Luxcinder.Engine.Core.Messaging
{
    /// <summary>
    /// EventBus 性能优化测试类
    /// 用于验证多播委托优化后的功能正确性
    /// </summary>
    public static class EventBusTest
    {
        // 测试事件类型
        public class TestEvent : IEvent
        {
            public string Message { get; set; }
            public int Value { get; set; }
            
            public TestEvent(string message, int value = 0)
            {
                Message = message;
                Value = value;
            }
        }

        // 测试结果收集器
        private static List<string> _testResults = new List<string>();
        
        /// <summary>
        /// 运行所有测试
        /// </summary>
        public static void RunAllTests()
        {
            _testResults.Clear();
            
            Console.WriteLine("开始 EventBus 性能优化测试...");
            
            TestBasicSubscribeAndPublish();
            TestMultipleSubscribers();
            TestUnsubscribe();
            TestSubscriberCount();
            TestHasSubscribers();
            TestClear();
            TestPerformance();
            
            Console.WriteLine($"测试完成！共执行 {_testResults.Count} 个测试");
            foreach (var result in _testResults)
            {
                Console.WriteLine(result);
            }
        }
        
        /// <summary>
        /// 测试基本的订阅和发布功能
        /// </summary>
        private static void TestBasicSubscribeAndPublish()
        {
            var eventBus = new EventBus();
            bool eventReceived = false;
            string receivedMessage = "";
            
            // 订阅事件
            eventBus.Subscribe<TestEvent>(evt => {
                eventReceived = true;
                receivedMessage = evt.Message;
            });
            
            // 发布事件
            eventBus.Publish(new TestEvent("Hello World"));
            
            if (eventReceived && receivedMessage == "Hello World")
            {
                _testResults.Add("✓ 基本订阅和发布测试通过");
            }
            else
            {
                _testResults.Add("✗ 基本订阅和发布测试失败");
            }
        }
        
        /// <summary>
        /// 测试多个订阅者
        /// </summary>
        private static void TestMultipleSubscribers()
        {
            var eventBus = new EventBus();
            int callCount = 0;
            
            // 添加多个订阅者
            eventBus.Subscribe<TestEvent>(evt => callCount++);
            eventBus.Subscribe<TestEvent>(evt => callCount++);
            eventBus.Subscribe<TestEvent>(evt => callCount++);
            
            // 发布事件
            eventBus.Publish(new TestEvent("Multi Test"));
            
            if (callCount == 3)
            {
                _testResults.Add("✓ 多订阅者测试通过");
            }
            else
            {
                _testResults.Add($"✗ 多订阅者测试失败，期望调用3次，实际调用{callCount}次");
            }
        }
        
        /// <summary>
        /// 测试取消订阅
        /// </summary>
        private static void TestUnsubscribe()
        {
            var eventBus = new EventBus();
            int callCount = 0;
            
            Action<TestEvent> handler1 = evt => callCount++;
            Action<TestEvent> handler2 = evt => callCount++;
            
            // 订阅两个处理器
            eventBus.Subscribe(handler1);
            eventBus.Subscribe(handler2);
            
            // 发布事件，应该调用2次
            eventBus.Publish(new TestEvent("Before Unsubscribe"));
            
            if (callCount != 2)
            {
                _testResults.Add($"✗ 取消订阅测试失败，订阅后期望调用2次，实际调用{callCount}次");
                return;
            }
            
            // 取消订阅一个处理器
            bool unsubscribed = eventBus.Unsubscribe(handler1);
            
            if (!unsubscribed)
            {
                _testResults.Add("✗ 取消订阅测试失败，Unsubscribe 返回 false");
                return;
            }
            
            callCount = 0;
            
            // 再次发布事件，应该只调用1次
            eventBus.Publish(new TestEvent("After Unsubscribe"));
            
            if (callCount == 1)
            {
                _testResults.Add("✓ 取消订阅测试通过");
            }
            else
            {
                _testResults.Add($"✗ 取消订阅测试失败，取消订阅后期望调用1次，实际调用{callCount}次");
            }
        }
        
        /// <summary>
        /// 测试订阅者数量统计
        /// </summary>
        private static void TestSubscriberCount()
        {
            var eventBus = new EventBus();
            
            // 初始应该为0
            if (eventBus.GetSubscriberCount<TestEvent>() != 0)
            {
                _testResults.Add("✗ 订阅者数量测试失败，初始数量不为0");
                return;
            }
            
            // 添加订阅者
            eventBus.Subscribe<TestEvent>(evt => { });
            eventBus.Subscribe<TestEvent>(evt => { });
            
            if (eventBus.GetSubscriberCount<TestEvent>() == 2)
            {
                _testResults.Add("✓ 订阅者数量测试通过");
            }
            else
            {
                _testResults.Add($"✗ 订阅者数量测试失败，期望2个，实际{eventBus.GetSubscriberCount<TestEvent>()}个");
            }
        }
        
        /// <summary>
        /// 测试是否有订阅者
        /// </summary>
        private static void TestHasSubscribers()
        {
            var eventBus = new EventBus();
            
            // 初始应该没有订阅者
            if (eventBus.HasSubscribers<TestEvent>())
            {
                _testResults.Add("✗ HasSubscribers 测试失败，初始状态应该为 false");
                return;
            }
            
            // 添加订阅者
            eventBus.Subscribe<TestEvent>(evt => { });
            
            if (eventBus.HasSubscribers<TestEvent>())
            {
                _testResults.Add("✓ HasSubscribers 测试通过");
            }
            else
            {
                _testResults.Add("✗ HasSubscribers 测试失败，添加订阅者后应该为 true");
            }
        }
        
        /// <summary>
        /// 测试清除功能
        /// </summary>
        private static void TestClear()
        {
            var eventBus = new EventBus();
            
            // 添加订阅者
            eventBus.Subscribe<TestEvent>(evt => { });
            
            // 清除
            eventBus.Clear();
            
            if (!eventBus.HasSubscribers<TestEvent>() && eventBus.GetSubscriberCount<TestEvent>() == 0)
            {
                _testResults.Add("✓ Clear 测试通过");
            }
            else
            {
                _testResults.Add("✗ Clear 测试失败，清除后仍有订阅者");
            }
        }
        
        /// <summary>
        /// 性能测试（简单对比）
        /// </summary>
        private static void TestPerformance()
        {
            var eventBus = new EventBus();
            const int subscriberCount = 100;
            const int publishCount = 1000;
            
            // 添加多个订阅者
            for (int i = 0; i < subscriberCount; i++)
            {
                eventBus.Subscribe<TestEvent>(evt => { /* 空处理器 */ });
            }
            
            // 测量发布性能
            var startTime = DateTime.Now;
            
            for (int i = 0; i < publishCount; i++)
            {
                eventBus.Publish(new TestEvent($"Performance Test {i}"));
            }
            
            var elapsed = DateTime.Now - startTime;
            
            _testResults.Add($"✓ 性能测试完成：{subscriberCount}个订阅者，{publishCount}次发布，耗时{elapsed.TotalMilliseconds:F2}ms");
        }
    }
}
