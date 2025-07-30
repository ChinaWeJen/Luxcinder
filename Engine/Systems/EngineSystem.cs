using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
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

        public override void Load()
        {
            // 初始化数据结构
            _npcSystems = new List<INpcSystem>();
            _systemArchetypes = new Dictionary<INpcSystem, Archetype>();
            _archetypeCache = new Dictionary<Archetype, List<NPC>>();
            _npcArchetypes = new Dictionary<int, Archetype>();

            // 注册所有系统
            _npcSystems.Add(new MovementSystem(0.1f, 0.01f, 1.0f));
            _npcSystems.Add(new ShootingSystem());

            // 分析系统依赖并构建原型映射
            BuildSystemArchetypes();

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

            _npcSystems = null;
            _systemArchetypes = null;
            _archetypeCache = null;
            _npcArchetypes = null;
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

            // 遍历所有系统，只处理匹配的NPC
            foreach (var system in _npcSystems)
            {
                var requiredArchetype = _systemArchetypes.GetValueOrDefault(system);

                if (requiredArchetype == null)
                {
                    // 没有RequiresAttribute的系统，处理所有活跃NPC（向后兼容）
                    ProcessAllActiveNpcs(system, gameTime);
                }
                else
                {
                    // 有RequiresAttribute的系统，只处理匹配的NPC
                    ProcessMatchingNpcs(system, requiredArchetype, gameTime);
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
        /// <param name="system">系统实例</param>
        /// <param name="gameTime">游戏时间</param>
        private void ProcessAllActiveNpcs(INpcSystem system, GameTime gameTime)
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (npc.active)
                {
                    system.Update(npc, gameTime);
                }
            }
        }

        /// <summary>
        /// 处理匹配特定原型的NPC
        /// </summary>
        /// <param name="system">系统实例</param>
        /// <param name="requiredArchetype">所需的原型</param>
        /// <param name="gameTime">游戏时间</param>
        private void ProcessMatchingNpcs(INpcSystem system, Archetype requiredArchetype, GameTime gameTime)
        {
            if (!_archetypeCache.TryGetValue(requiredArchetype, out var npcList))
                return;

            // 处理匹配的NPC列表
            foreach (var npc in npcList)
            {
                if (npc.active)
                {
                    system.Update(npc, gameTime);
                }
            }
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
