using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Engine.Systems;

namespace Luxcinder.Engine.Core
{
    public class EngineGNPC : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        private Dictionary<Type, object> _components;

        #region 组件管理
        public T AddComponent<T>(T component) where T : class
        {
            _components ??= new Dictionary<Type, object>();
            _components[typeof(T)] = component;
            return component;
        }

        public T GetComponent<T>() where T : class
        {
            if (_components == null)
                return null;
            return _components.TryGetValue(typeof(T), out var component) ? (T)component : null;
        }

        public bool HasComponent<T>() where T : class
        {
            return _components != null && _components.ContainsKey(typeof(T));
        }
        #endregion

        // PostAI 钩子已不再需要，因为 EngineSystem 现在使用 PostUpdateNPCs 统一调度
    }
}
