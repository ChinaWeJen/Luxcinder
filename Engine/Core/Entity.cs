using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Luxcinder.Engine.Core.Components;
using Luxcinder.Engine.Core.DataStructures;
using Luxcinder.Engine.Core.Messaging;

namespace Luxcinder.Engine.Core
{
    /// <summary>
    /// 核心实体类 - 实体-组件模型的容器
    /// 可以被附加到任何游戏实体上，不仅仅是敌人
    /// </summary>
    public class Entity
    {
        /// <summary>
        /// 存储所有组件的私有列表
        /// </summary>
        private readonly List<IComponent> _components = new();

        /// <summary>
        /// 标记组件列表是否需要重新排序
        /// </summary>
        private bool _isComponentListDirty = false;

        /// <summary>
        /// 对 Terraria.ModLoader.ModNPC 的引用，以便组件能访问底层的NPC实例
        /// </summary>
        public ModNPC ModNPC { get; private set; }

        /// <summary>
        /// 每个实体实例的独立事件总线，避免不同实例间的事件串扰
        /// </summary>
        public EventBus InstanceEventBus { get; } = new EventBus();

        /// <summary>
        /// 每个实体实例的独立黑板，用于组件间的数据共享
        /// </summary>
        public Blackboard Blackboard { get; } = new Blackboard();

        /// <summary>
        /// 构造函数，传入 ModNPC 引用
        /// </summary>
        /// <param name="modNPC">ModNPC 实例引用</param>
        public Entity(ModNPC modNPC)
        {
            ModNPC = modNPC ?? throw new ArgumentNullException(nameof(modNPC));
        }

        /// <summary>
        /// 添加组件到实体
        /// </summary>
        /// <param name="component">要添加的组件</param>
        /// <exception cref="ArgumentNullException">当组件为null时抛出</exception>
        public void AddComponent(IComponent component)
        {
            if (component == null)
                throw new ArgumentNullException(nameof(component));

            _components.Add(component);
            _isComponentListDirty = true;
        }

        /// <summary>
        /// 获取指定类型的组件
        /// </summary>
        /// <typeparam name="T">组件类型</typeparam>
        /// <returns>找到的组件，如果不存在则返回null</returns>
        public T GetComponent<T>() where T : class, IComponent
        {
            return _components.FirstOrDefault(c => c is T) as T;
        }

        /// <summary>
        /// 检查是否存在指定类型的组件
        /// </summary>
        /// <typeparam name="T">组件类型</typeparam>
        /// <returns>如果存在返回true，否则返回false</returns>
        public bool HasComponent<T>() where T : IComponent
        {
            return _components.Any(c => c is T);
        }

        /// <summary>
        /// 移除指定类型的组件
        /// </summary>
        /// <typeparam name="T">组件类型</typeparam>
        /// <returns>如果成功移除返回true，否则返回false</returns>
        public bool RemoveComponent<T>() where T : IComponent
        {
            int removedCount = _components.RemoveAll(c => c is T);
            if (removedCount > 0)
            {
                _isComponentListDirty = true;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 初始化所有组件
        /// 遍历并调用所有组件的 Initialize(this) 方法
        /// </summary>
        public void InitializeComponents()
        {
            foreach (var component in _components)
            {
                component.Initialize(this);
            }
            EnsureComponentOrder();
        }

        /// <summary>
        /// 更新所有组件
        /// 按 UpdatePriority 排序后，调用所有组件的 AI() 方法
        /// </summary>
        public void UpdateComponents()
        {
            EnsureComponentOrder();
            foreach (var component in _components)
            {
                component.AI();
            }
        }

        /// <summary>
        /// 调用所有组件的 PostAI 方法
        /// </summary>
        public void PostAI()
        {
            EnsureComponentOrder();
            foreach (var component in _components)
            {
                component.PostAI();
            }
        }

        /// <summary>
        /// 调用所有组件的 OnKill 方法
        /// </summary>
        public void OnKill()
        {
            foreach (var component in _components)
            {
                component.OnKill();
            }
        }

        /// <summary>
        /// 调用所有组件的 OnSpawn 方法
        /// </summary>
        /// <param name="source">实体源</param>
        public void OnSpawn(IEntitySource source)
        {
            EnsureComponentOrder();
            foreach (var component in _components)
            {
                component.OnSpawn(source);
            }
        }

        /// <summary>
        /// 调用所有组件的 OnHitByItem 方法
        /// </summary>
        public void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            EnsureComponentOrder();
            foreach (var component in _components)
            {
                component.OnHitByItem(player, item, hit, damageDone);
            }
        }

        /// <summary>
        /// 调用所有组件的 OnHitByProjectile 方法
        /// </summary>
        public void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            EnsureComponentOrder();
            foreach (var component in _components)
            {
                component.OnHitByProjectile(projectile, hit, damageDone);
            }
        }

        /// <summary>
        /// 调用所有组件的 PostDraw 方法
        /// </summary>
        public void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            EnsureComponentOrder();
            foreach (var component in _components)
            {
                component.PostDraw(spriteBatch, screenPos, drawColor);
            }
        }

        /// <summary>
        /// 确保组件列表按UpdatePriority排序
        /// </summary>
        private void EnsureComponentOrder()
        {
            if (_isComponentListDirty)
            {
                _components.Sort((a, b) => a.UpdatePriority.CompareTo(b.UpdatePriority));
                _isComponentListDirty = false;
            }
        }
    }
}

/*
 *  // 在 ModNPC.SetDefaults() 中的使用示例:
 *  _entity = new Entity(this);
 *  _entity.AddComponent(new EnemyStatsComponent());
 *  _entity.AddComponent(new MovementComponent());
 *  _entity.AddComponent(new BossAIControllerComponent());
 *  _entity.InitializeComponents();
 */
