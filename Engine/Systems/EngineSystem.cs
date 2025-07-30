using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Engine.Core.Systems;
using Luxcinder.Engine.Core.ECS;
using Luxcinder.Engine.Core.Messaging;
using Luxcinder.Engine.Core.Messaging.Events;
using Luxcinder.Engine.Core;

namespace Luxcinder.Engine.Systems
{
    /// <summary>
    /// 引擎系统调度器，负责统一管理和调度所有 NPC 系统
    /// 使用数据驱动的ECS模型，按原型分组NPC以提高性能
    /// </summary>
    public class EngineSystem : ModSystem
    {
        private List<INpcSystem> _npcSystems;

        /// <summary>
        /// 系统到其所需原型的映射
        /// </summary>
        private Dictionary<INpcSystem, Archetype> _systemArchetypes;

        /// <summary>
        /// 原型到匹配NPC列表的缓存
        /// </summary>
        private Dictionary<Archetype, List<NPC>> _archetypeCache;

        /// <summary>
        /// NPC到其当前原型的映射，用于快速更新缓存
        /// </summary>
        private Dictionary<int, Archetype> _npcArchetypes;

        /// <summary>
        /// 系统到编译委托的映射，用于高性能的方法调用
        /// </summary>
        private Dictionary<INpcSystem, CompiledSystemDelegate> _systemDelegates;

        public override void Load()
        {
            // 初始化数据结构
            _npcSystems = new List<INpcSystem>();
            _systemArchetypes = new Dictionary<INpcSystem, Archetype>();
            _archetypeCache = new Dictionary<Archetype, List<NPC>>();
            _npcArchetypes = new Dictionary<int, Archetype>();
            _systemDelegates = new Dictionary<INpcSystem, CompiledSystemDelegate>();

            // 注册所有系统
            _npcSystems.Add(new MovementSystem(0.1f, 0.01f, 1.0f));
            _npcSystems.Add(new ShootingSystem());

            // 分析系统依赖并构建原型映射
            BuildSystemArchetypes();

            // 构建系统委托
            BuildSystemDelegates();

            // 订阅组件变更事件
            GlobalEventBus.Subscribe<NpcComponentsChangedEvent>(OnNpcComponentsChanged);
        }

        public override void Unload()
        {
            // 取消订阅事件
            GlobalEventBus.Unsubscribe<NpcComponentsChangedEvent>(OnNpcComponentsChanged);

            // 清理资源
            _npcSystems?.Clear();
            _systemArchetypes?.Clear();
            _archetypeCache?.Clear();
            _npcArchetypes?.Clear();
            _systemDelegates?.Clear();

            _npcSystems = null;
            _systemArchetypes = null;
            _archetypeCache = null;
            _npcArchetypes = null;
            _systemDelegates = null;
        }

        /// <summary>
        /// 统一调度所有 NPC 系统的更新
        /// 使用原型缓存优化性能，只处理系统真正关心的NPC
        /// </summary>
        public override void PostUpdateNPCs()
        {
            if (_npcSystems == null)
                return;

            // 创建一个简单的 GameTime 对象用于系统更新
            var gameTime = new GameTime(TimeSpan.FromTicks(Main.GameUpdateCount), TimeSpan.FromTicks(1));

            // 更新原型缓存（处理新激活的NPC）
            UpdateArchetypeCache();

            // 遍历所有系统，使用编译的委托进行高性能调用
            foreach (var system in _npcSystems)
            {
                var compiledDelegate = _systemDelegates.GetValueOrDefault(system);
                if (compiledDelegate == null)
                {
                    // 如果没有编译的委托，跳过此系统
                    continue;
                }

                var requiredArchetype = _systemArchetypes.GetValueOrDefault(system);

                if (requiredArchetype == null)
                {
                    // 没有RequiresAttribute的系统，处理所有活跃NPC（向后兼容）
                    ProcessAllActiveNpcsWithDelegate(compiledDelegate, gameTime);
                }
                else
                {
                    // 有RequiresAttribute的系统，只处理匹配的NPC
                    ProcessMatchingNpcsWithDelegate(compiledDelegate, requiredArchetype, gameTime);
                }
            }
        }

        #region 私有方法

        /// <summary>
        /// 构建系统到原型的映射
        /// </summary>
        private void BuildSystemArchetypes()
        {
            foreach (var system in _npcSystems)
            {
                var requiresAttr = system.GetType().GetCustomAttributes(typeof(RequiresAttribute), true)
                    .FirstOrDefault() as RequiresAttribute;

                if (requiresAttr != null)
                {
                    _systemArchetypes[system] = requiresAttr.GetArchetype();
                }
            }
        }

        /// <summary>
        /// 构建所有系统的编译委托
        /// </summary>
        private void BuildSystemDelegates()
        {
            foreach (var system in _npcSystems)
            {
                try
                {
                    var compiledDelegate = CreateSystemDelegate(system);
                    _systemDelegates[system] = compiledDelegate;
                }
                catch (Exception ex)
                {
                    // 记录错误但不中断加载过程
                    System.Diagnostics.Debug.WriteLine($"为系统 {system.GetType().Name} 创建委托时发生错误: {ex.Message}");

                    // 创建一个空的委托作为占位符
                    _systemDelegates[system] = new CompiledSystemDelegate(system.GetType().Name);
                }
            }
        }

        /// <summary>
        /// 为单个系统创建编译委托
        /// </summary>
        /// <param name="system">系统实例</param>
        /// <returns>编译后的系统委托</returns>
        private CompiledSystemDelegate CreateSystemDelegate(INpcSystem system)
        {
            var systemType = system.GetType();
            var systemName = systemType.Name;
            var compiledDelegate = new CompiledSystemDelegate(systemName);

            // 获取RequiresAttribute
            var requiresAttr = systemType.GetCustomAttributes(typeof(RequiresAttribute), true)
                .FirstOrDefault() as RequiresAttribute;

            if (requiresAttr == null)
            {
                // 没有RequiresAttribute，尝试查找传统的Update方法
                var legacyUpdateMethod = systemType.GetMethod("Update",
                    new Type[] { typeof(NPC), typeof(GameTime) });

                if (legacyUpdateMethod != null)
                {
                    // 创建传统模式的委托
                    compiledDelegate.LegacyUpdateDelegate = (Action<NPC, GameTime>)
                        Delegate.CreateDelegate(typeof(Action<NPC, GameTime>), system, legacyUpdateMethod);
                    compiledDelegate.UsesComponentInjection = false;
                }
                else
                {
                    throw new InvalidOperationException($"系统 {systemName} 既没有RequiresAttribute也没有传统的Update(NPC, GameTime)方法");
                }
            }
            else
            {
                // 有RequiresAttribute，创建组件注入委托
                var componentTypes = requiresAttr.ComponentTypes;
                compiledDelegate.ComponentTypes = componentTypes;

                // 构建Update方法的参数类型数组
                var parameterTypes = new Type[2 + componentTypes.Length];
                parameterTypes[0] = typeof(NPC);
                parameterTypes[1] = typeof(GameTime);
                Array.Copy(componentTypes, 0, parameterTypes, 2, componentTypes.Length);

                // 查找匹配的Update方法
                var updateMethod = systemType.GetMethod("Update", parameterTypes);
                if (updateMethod == null)
                {
                    throw new InvalidOperationException(
                        $"系统 {systemName} 没有匹配的Update方法。期望签名: Update(NPC, GameTime, {string.Join(", ", componentTypes.Select(t => t.Name))})");
                }

                // 使用Expression Trees创建委托
                compiledDelegate.UpdateDelegate = CreateComponentInjectionDelegate(system, updateMethod, componentTypes);
                compiledDelegate.UsesComponentInjection = true;
            }

            return compiledDelegate;
        }

        /// <summary>
        /// 使用Expression Trees创建组件注入委托
        /// </summary>
        /// <param name="system">系统实例</param>
        /// <param name="updateMethod">Update方法信息</param>
        /// <param name="componentTypes">组件类型数组</param>
        /// <returns>编译后的委托</returns>
        private Action<NPC, GameTime, object[]> CreateComponentInjectionDelegate(
            INpcSystem system, MethodInfo updateMethod, Type[] componentTypes)
        {
            // 定义参数
            var npcParam = Expression.Parameter(typeof(NPC), "npc");
            var gameTimeParam = Expression.Parameter(typeof(GameTime), "gameTime");
            var componentsParam = Expression.Parameter(typeof(object[]), "components");

            // 创建组件参数表达式
            var componentExpressions = new Expression[componentTypes.Length];
            for (int i = 0; i < componentTypes.Length; i++)
            {
                // (ComponentType)components[i]
                var indexExpression = Expression.Constant(i);
                var arrayAccessExpression = Expression.ArrayIndex(componentsParam, indexExpression);
                var castExpression = Expression.Convert(arrayAccessExpression, componentTypes[i]);
                componentExpressions[i] = castExpression;
            }

            // 创建方法调用表达式
            var allParameters = new Expression[2 + componentTypes.Length];
            allParameters[0] = npcParam;
            allParameters[1] = gameTimeParam;
            Array.Copy(componentExpressions, 0, allParameters, 2, componentTypes.Length);

            var methodCallExpression = Expression.Call(
                Expression.Constant(system),
                updateMethod,
                allParameters);

            // 编译为委托
            var lambda = Expression.Lambda<Action<NPC, GameTime, object[]>>(
                methodCallExpression,
                npcParam,
                gameTimeParam,
                componentsParam);

            return lambda.Compile();
        }

        /// <summary>
        /// 更新原型缓存，处理新激活的NPC
        /// </summary>
        private void UpdateArchetypeCache()
        {
            // 遍历所有活跃的NPC，确保它们在正确的原型缓存中
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active)
                {
                    // 移除非活跃NPC
                    RemoveNpcFromCache(npc);
                    continue;
                }

                // 获取NPC的当前原型
                var currentArchetype = GetNpcArchetype(npc);
                var cachedArchetype = _npcArchetypes.GetValueOrDefault(npc.whoAmI);

                // 如果原型发生变化，更新缓存
                if (!Equals(currentArchetype, cachedArchetype))
                {
                    RemoveNpcFromCache(npc);
                    AddNpcToCache(npc, currentArchetype);
                }
            }
        }

        /// <summary>
        /// 获取NPC的当前原型
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>NPC的原型</returns>
        private Archetype GetNpcArchetype(NPC npc)
        {
            var engineGNPC = npc.GetGlobalNPC<EngineGNPC>();
            var componentTypes = engineGNPC.GetComponentTypes().ToArray();
            return new Archetype(componentTypes);
        }

        /// <summary>
        /// 将NPC添加到原型缓存
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <param name="archetype">NPC的原型</param>
        private void AddNpcToCache(NPC npc, Archetype archetype)
        {
            _npcArchetypes[npc.whoAmI] = archetype;

            // 将NPC添加到所有匹配的原型缓存中
            foreach (var kvp in _systemArchetypes)
            {
                var requiredArchetype = kvp.Value;
                if (archetype.Contains(requiredArchetype))
                {
                    if (!_archetypeCache.ContainsKey(requiredArchetype))
                    {
                        _archetypeCache[requiredArchetype] = new List<NPC>();
                    }
                    _archetypeCache[requiredArchetype].Add(npc);
                }
            }
        }

        /// <summary>
        /// 从原型缓存中移除NPC
        /// </summary>
        /// <param name="npc">NPC实例</param>
        private void RemoveNpcFromCache(NPC npc)
        {
            if (!_npcArchetypes.ContainsKey(npc.whoAmI))
                return;

            // 从所有原型缓存中移除此NPC
            foreach (var cacheList in _archetypeCache.Values)
            {
                cacheList.RemoveAll(n => n.whoAmI == npc.whoAmI);
            }

            _npcArchetypes.Remove(npc.whoAmI);
        }

        /// <summary>
        /// 处理所有活跃NPC（用于没有RequiresAttribute的系统）
        /// </summary>
        /// <param name="compiledDelegate">编译后的系统委托</param>
        /// <param name="gameTime">游戏时间</param>
        private void ProcessAllActiveNpcsWithDelegate(CompiledSystemDelegate compiledDelegate, GameTime gameTime)
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (npc.active)
                {
                    compiledDelegate.Invoke(npc, gameTime);
                }
            }
        }

        /// <summary>
        /// 处理匹配特定原型的NPC
        /// </summary>
        /// <param name="compiledDelegate">编译后的系统委托</param>
        /// <param name="requiredArchetype">所需的原型</param>
        /// <param name="gameTime">游戏时间</param>
        private void ProcessMatchingNpcsWithDelegate(CompiledSystemDelegate compiledDelegate, Archetype requiredArchetype, GameTime gameTime)
        {
            if (!_archetypeCache.TryGetValue(requiredArchetype, out var npcList))
                return;

            // 处理匹配的NPC列表
            foreach (var npc in npcList)
            {
                if (npc.active)
                {
                    // 获取NPC的组件实例
                    var components = GetNpcComponents(npc, compiledDelegate.ComponentTypes);

                    // 调用系统的Update方法
                    compiledDelegate.Invoke(npc, gameTime, components);
                }
            }
        }

        /// <summary>
        /// 获取NPC的组件实例数组
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <param name="componentTypes">所需的组件类型</param>
        /// <returns>组件实例数组</returns>
        private object[] GetNpcComponents(NPC npc, Type[] componentTypes)
        {
            if (componentTypes.Length == 0)
                return new object[0];

            var engineGNPC = npc.GetGlobalNPC<EngineGNPC>();
            var components = new object[componentTypes.Length];

            for (int i = 0; i < componentTypes.Length; i++)
            {
                var componentType = componentTypes[i];
                var component = engineGNPC.GetComponent(componentType);

                if (component == null)
                {
                    throw new InvalidOperationException(
                        $"NPC {npc.whoAmI} 缺少必需的组件 {componentType.Name}。这表明原型缓存可能不一致。");
                }

                components[i] = component;
            }

            return components;
        }

        /// <summary>
        /// 处理NPC组件变更事件
        /// </summary>
        /// <param name="evt">组件变更事件</param>
        private void OnNpcComponentsChanged(NpcComponentsChangedEvent evt)
        {
            // 标记需要在下一帧更新此NPC的原型缓存
            // 这里我们简单地移除NPC，让UpdateArchetypeCache在下一帧重新添加
            RemoveNpcFromCache(evt.Npc);
        }

        #endregion
    }
}
