using Microsoft.Xna.Framework;
using System;
using Terraria;
using Terraria.ID;
using Luxcinder.Engine.Core;
using Luxcinder.Engine.Core.Systems;
using Luxcinder.Engine.Core.ECS;
using Luxcinder.Engine.Components.AI;
using Luxcinder.Engine.Core.AI.Intents;

namespace Luxcinder.Engine.Systems
{
    /// <summary>
    /// 射击系统，处理所有与射击相关的意图
    /// </summary>
    [Requires(typeof(AIComponent))]
    public class ShootingSystem : INpcSystem
    {
        public void Update(NPC npc, GameTime gameTime)
        {
            var aiComponent = npc.GetGlobalNPC<EngineGNPC>().GetComponent<AIComponent>();
            if (aiComponent == null)
                return;

            // 检查是否有射击意图
            if (aiComponent.CurrentIntent is ShootProjectileIntent shootIntent)
            {
                ExecuteShootIntent(npc, shootIntent);
                // 意图执行后立即清除，因为它是一个瞬时动作
                aiComponent.CurrentIntent = null;
            }
        }

        private void ExecuteShootIntent(NPC npc, ShootProjectileIntent intent)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            Vector2 spawnPos = intent.SpawnPositionFunc();
            Vector2 targetPos = intent.TargetPositionFunc();
            Vector2 direction = (targetPos - spawnPos).SafeNormalize(Vector2.UnitX);
            Vector2 velocity = direction * intent.Speed;

            if (intent.UseSyncedRand)
            {
                float seed = (intent.RandSeedAiIndex < 4) ? npc.ai[intent.RandSeedAiIndex] : npc.localAI[intent.RandSeedAiIndex - 4];
                var localRand = new Random((int)seed);
                float randomAngle = (float)(localRand.NextDouble() * 2 - 1) * intent.RandomAngleOffset;
                velocity = velocity.RotatedBy(randomAngle);
            }

            Projectile.NewProjectile(npc.GetSource_FromAI(), spawnPos, velocity, intent.ProjectileType, intent.Damage, intent.Knockback, Main.myPlayer);
        }
    }
}
