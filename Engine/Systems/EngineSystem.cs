using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Engine.Core.Systems;

namespace Luxcinder.Engine.Systems
{
    /// <summary>
    /// 引擎系统调度器，负责统一管理和调度所有 NPC 系统
    /// </summary>
    public class EngineSystem : ModSystem
    {
        private List<INpcSystem> _npcSystems;

        public override void Load()
        {
            // 初始化系统列表
            _npcSystems = new List<INpcSystem>();

            // 注册所有系统
            _npcSystems.Add(new MovementSystem(0.1f, 0.01f, 1.0f));
            _npcSystems.Add(new ShootingSystem());
        }

        public override void Unload()
        {
            _npcSystems?.Clear();
            _npcSystems = null;
        }

        /// <summary>
        /// 统一调度所有 NPC 系统的更新
        /// </summary>
        public override void PostUpdateNPCs()
        {
            if (_npcSystems == null)
                return;

            // 创建一个简单的 GameTime 对象用于系统更新
            var gameTime = new GameTime(TimeSpan.FromTicks(Main.GameUpdateCount), TimeSpan.FromTicks(1));

            // 遍历所有活跃的 NPC
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active)
                    continue;

                // 对每个 NPC 运行所有系统
                foreach (var system in _npcSystems)
                {
                    system.Update(npc, gameTime);
                }
            }
        }
    }
}
