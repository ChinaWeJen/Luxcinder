using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Engine.Systems;
using Luxcinder.Engine.Core.Messaging;
using Luxcinder.Engine.Core.Messaging.Events;

namespace Luxcinder.Engine.Core
{
    public class EngineGNPC : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        private Dictionary<Type, object> _components;

        #region 组件管理
        public T AddComponent<T>(T component) where T : class
        {
            return AddComponent(component, null);
        }

        public T AddComponent<T>(T component, NPC npc) where T : class
        {
            _components ??= new Dictionary<Type, object>();

            bool isNewComponent = !_components.ContainsKey(typeof(T));
            _components[typeof(T)] = component;

            // 如果是新组件且提供了NPC实例，发布组件添加事件
            if (isNewComponent && npc != null)
            {
                GlobalEventBus.Publish(new NpcComponentsChangedEvent(npc, typeof(T), true));
            }

            return component;
        }

        public T GetComponent<T>() where T : class
        {
            if (_components == null)
                return null;
            return _components.TryGetValue(typeof(T), out var component) ? (T)component : null;
        }

        public object GetComponent(Type componentType)
        {
            if (_components == null)
                return null;
            return _components.TryGetValue(componentType, out var component) ? component : null;
        }

        public bool HasComponent<T>() where T : class
        {
            return _components != null && _components.ContainsKey(typeof(T));
        }

        public bool HasComponent(Type componentType)
        {
            return _components != null && _components.ContainsKey(componentType);
        }

        public bool RemoveComponent<T>() where T : class
        {
            return RemoveComponent(typeof(T), null);
        }

        public bool RemoveComponent<T>(NPC npc) where T : class
        {
            return RemoveComponent(typeof(T), npc);
        }

        public bool RemoveComponent(Type componentType)
        {
            return RemoveComponent(componentType, null);
        }

        public bool RemoveComponent(Type componentType, NPC npc)
        {
            if (_components == null || !_components.ContainsKey(componentType))
                return false;

            _components.Remove(componentType);

            // 如果提供了NPC实例，发布组件移除事件
            if (npc != null)
            {
                GlobalEventBus.Publish(new NpcComponentsChangedEvent(npc, componentType, false));
            }

            return true;
        }

        /// <summary>
        /// 获取此NPC当前拥有的所有组件类型
        /// </summary>
        /// <returns>组件类型集合</returns>
        public IEnumerable<Type> GetComponentTypes()
        {
            return _components?.Keys ?? Enumerable.Empty<Type>();
        }
        #endregion

        // PostAI 钩子已不再需要，因为 EngineSystem 现在使用 PostUpdateNPCs 统一调度
    }
}
