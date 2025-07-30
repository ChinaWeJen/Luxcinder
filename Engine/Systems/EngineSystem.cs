using Microsoft.Xna.Framework;
using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Engine.Core;
using Luxcinder.Engine.Components.AI; // For AIComponent
using Luxcinder.Engine.Core.AI.Intents; // For Intents

namespace Luxcinder.Engine.Systems
{
    public class EngineSystem : ModSystem
    {
        // 在这里注册你的所有系统
        private MovementSystem _movementSystem;
        // private ShootingSystem _shootingSystem; // 示例

        public override void Load()
        {
            // 初始化系统，可以从配置文件读取参数
            _movementSystem = new MovementSystem(0.1f, 0.01f, 1.0f);
            // _shootingSystem = new ShootingSystem();
        }

        public override void Unload()
        {
            _movementSystem = null;
            // _shootingSystem = null;
        }

        // 这个方法由 EngineGNPC.PostAI 调用
        public void PostUpdateNPC(NPC npc)
        {
            var aiComponent = npc.GetGlobalNPC<EngineGNPC>().GetComponent<AIComponent>();
            if (aiComponent == null)
                return;

            // 按顺序更新所有系统
            // 创建一个简单的 GameTime 对象用于系统更新
            var gameTime = new GameTime(TimeSpan.FromTicks(Main.GameUpdateCount), TimeSpan.FromTicks(1));
            _movementSystem.Update(npc, aiComponent, gameTime);

            // 在这里处理射击意图
            if (aiComponent.CurrentIntent is ShootProjectileIntent shootIntent)
            {
                // 为简洁起见，我们直接在这里执行。
                // 未来可以将其移至独立的 ShootingSystem.
                ExecuteShootIntent(npc, shootIntent);
                // 意图执行后立即清除，因为它是一个瞬时动作。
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
