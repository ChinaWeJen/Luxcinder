using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Engine.Core;
using Luxcinder.Engine.Core.Components;
using Luxcinder.Engine.Core.DataStructures;
using Luxcinder.Engine.Core.Messaging;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Engine.Core.Components
{
    public abstract class EnemyBase : ModNPC
    {
        private readonly List<IComponent> _components = new();
        private bool _isComponentListDirty = false;

        /// <summary>
        /// 内部Entity实例，用于与新的组件架构兼容
        /// </summary>
        private Entity _entity;

        /// <summary>
        /// 每个 EnemyBase 实例的独立事件总线，避免不同实例间的事件串扰
        /// </summary>
        public EventBus InstanceEventBus => _entity?.InstanceEventBus ?? new EventBus();

        /// <summary>
        /// 每个 EnemyBase 实例的独立黑板，用于组件间的数据共享
        /// </summary>
        public Blackboard Blackboard => _entity?.Blackboard ?? new Blackboard();

        /// <summary>
        /// 构造函数，初始化内部Entity
        /// </summary>
        public EnemyBase()
        {
            _entity = new Entity(this);
        }

        public sealed override void OnSpawn(IEntitySource source)
        {
            InitializeComponents();
            EnsureComponentOrder();
            foreach (var component in _components)
            {
                component.OnSpawn(source);
            }
            PostOnSpawn(source);
        }

        public virtual void InitializeComponents() { }
        public virtual void PostOnSpawn(IEntitySource source) { }

        public T AddComponent<T>() where T : class, IComponent, new()
        {
            // 检查是否已存在相同类型的组件
            if (HasComponent<T>())
            {
                // 返回现有组件
                return GetComponent<T>();
            }

            var component = new T();
            component.Initialize(_entity);
            _components.Add(component);
            _isComponentListDirty = true;
            return component;
        }

        public T GetComponent<T>() where T : class, IComponent
        {
            return _components.FirstOrDefault(c => c is T) as T;
        }

        public bool HasComponent<T>() where T : class, IComponent => _components.Any(c => c is T);

        public bool RemoveComponent<T>() where T : class, IComponent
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

        public sealed override void AI()
        {
            if (!NPC.HasValidTarget)
            {
                NPC.TargetClosest(true);
            }

            // 将目标信息存入黑板，供组件使用
            if (NPC.target >= 0 && NPC.target < Main.maxPlayers)
            {
                Blackboard.Set("Target", Main.player[NPC.target]);
            }

            EnsureComponentOrder();
            foreach (var component in _components)
            {
                component.AI();
            }
            // 允许子类在组件AI之后执行额外逻辑
            CustomAI();
        }

        public virtual void CustomAI() { }

        public sealed override void PostAI()
        {
            EnsureComponentOrder();
            foreach (var component in _components)
            {
                component.PostAI();
            }
        }

        public sealed override void OnKill()
        {
            foreach (var component in _components)
            {
                component.OnKill();
            }
        }

        public sealed override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            EnsureComponentOrder();
            foreach (var component in _components)
            {
                component.OnHitByItem(player, item, hit, damageDone);
            }
        }

        public sealed override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            EnsureComponentOrder();
            foreach (var component in _components)
            {
                component.OnHitByProjectile(projectile, hit, damageDone);
            }
        }

        public sealed override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            EnsureComponentOrder();
            foreach (var component in _components)
            {
                component.PostDraw(spriteBatch, screenPos, drawColor);
            }

            // 提供虚方法供子类重写
            PostDrawHook(spriteBatch, screenPos, drawColor);
        }

        /// <summary>
        /// PostDraw 钩子方法，供子类重写以添加自定义渲染逻辑
        /// </summary>
        /// <param name="spriteBatch">SpriteBatch 实例</param>
        /// <param name="screenPos">屏幕位置偏移</param>
        /// <param name="drawColor">绘制颜色</param>
        public virtual void PostDrawHook(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) { }

        // FindFrame 现在应该由一个专门的 AnimationComponent 来处理
        // 如果没有动画组件，可以提供一个默认的简单实现，或者留空让具体NPC实现
        public override void FindFrame(int frameHeight)
        {
            // 默认行为可以留空，或由AnimationComponent接管
        }
    }
}