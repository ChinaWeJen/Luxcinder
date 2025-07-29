using System;
using System.Collections.Generic;
using Luxcinder.Engine.Core.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Engine.Core.Components
{
    public abstract class EnemyBase : ModNPC
    {
        private readonly Dictionary<Type, IComponent> _components = new();

        public Player TargetPlayer
        {
            get
            {
                if (NPC.target >= 0 && NPC.target < Main.maxPlayers)
                    return Main.player[NPC.target];
                return null;
            }
        }

        public sealed override void OnSpawn(IEntitySource source)
        {
            InitializeComponents();
            foreach (var component in _components.Values)
            {
                component.OnSpawn(source);
            }
            PostOnSpawn(source);
        }

        public virtual void InitializeComponents() { }
        public virtual void PostOnSpawn(IEntitySource source) { }

        public T AddComponent<T>() where T : IComponent, new()
        {
            var componentType = typeof(T);
            if (_components.ContainsKey(componentType))
            {
                // 可以选择抛出异常或返回现有组件
                return (T)_components[componentType];
            }
            var component = new T();
            component.Initialize(NPC);
            _components[componentType] = component;
            return component;
        }

        public T GetComponent<T>() where T : class, IComponent
        {
            return _components.TryGetValue(typeof(T), out var component) ? component as T : null;
        }

        public bool HasComponent<T>() where T : class, IComponent => _components.ContainsKey(typeof(T));

        public bool RemoveComponent<T>() where T : class, IComponent => _components.Remove(typeof(T));

        public sealed override void AI()
        {
            if (!NPC.HasValidTarget)
            {
                NPC.TargetClosest(true);
            }

            foreach (var component in _components.Values)
            {
                component.AI();
            }
            // 允许子类在组件AI之后执行额外逻辑
            CustomAI();
        }

        public virtual void CustomAI() { }

        public sealed override void PostAI()
        {
            foreach (var component in _components.Values)
            {
                component.PostAI();
            }
        }

        public sealed override void OnKill()
        {
            foreach (var component in _components.Values)
            {
                component.OnKill();
            }
        }

        public sealed override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            foreach (var component in _components.Values)
            {
                component.OnHitByItem(player, item, hit, damageDone);
            }
        }

        public sealed override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            foreach (var component in _components.Values)
            {
                component.OnHitByProjectile(projectile, hit, damageDone);
            }
        }

        public sealed override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            foreach (var component in _components.Values)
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