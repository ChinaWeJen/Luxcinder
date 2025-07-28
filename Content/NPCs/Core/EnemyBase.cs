using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Core.Components;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs
{
    public abstract class EnemyBase : ModNPC
    {
        private readonly Dictionary<Type, IComponent> _components = new Dictionary<Type, IComponent>();

        // 目标玩家
        public Player TargetPlayer
        {
            get
            {
                if (NPC.target >= 0 && NPC.target < Main.maxPlayers)
                    return Main.player[NPC.target];
                return null;
            }
        }

        public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
        {
            InitializeComponents();
        }

        public virtual void InitializeComponents() { }

        public T AddComponent<T>() where T : IComponent, new()
        {
            var componentType = typeof(T);
            var component = new T();
            component.Initialize(NPC);
            _components[componentType] = component;
            return component;
        }

        public T GetComponent<T>() where T : class, IComponent
        {
            var componentType = typeof(T);
            return _components.TryGetValue(componentType, out var component) ? component as T : null;
        }

        public bool HasComponent<T>() where T : class, IComponent
        {
            return _components.ContainsKey(typeof(T));
        }

        public bool RemoveComponent<T>() where T : class, IComponent
        {
            return _components.Remove(typeof(T));
        }

        public override void AI()
        {
            foreach (var component in _components.Values)
            {
                component.Update();
            }
        }

        public override void PostAI()
        {
            // 应用动画组件的抖动效果（在所有其他更新之后）
            var animationComponent = GetComponent<AnimationComponent>();
            if (animationComponent != null)
            {
                NPC.position += animationComponent.ShakeOffset;
            }
        }

        // 确保有目标
        public void TargetIfRequired(bool faceTarget = false)
        {
            if (!NPC.HasValidTarget)
            {
                NPC.TargetClosest(faceTarget);
            }
        }

        // 播放声音
        public void PlaySound(SoundStyle sound)
        {
            if (Main.netMode != NetmodeID.Server)
            {
                SoundEngine.PlaySound(sound, NPC.Center);
            }
        }

        // 动画帧更新
        public override void FindFrame(int frameHeight)
        {
            NPC.frameCounter++;
            if (NPC.frameCounter >= 10)
            {
                NPC.frameCounter = 0;
                NPC.frame.Y = (NPC.frame.Y + frameHeight) % (Main.npcFrameCount[NPC.type] * frameHeight);
            }
        }
    }
}