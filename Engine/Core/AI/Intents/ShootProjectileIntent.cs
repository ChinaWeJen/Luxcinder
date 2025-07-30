using Microsoft.Xna.Framework;
using System;
using Terraria;

namespace Luxcinder.Engine.Core.AI.Intents
{
    public class ShootProjectileIntent : IIntent
    {
        public Func<Vector2> SpawnPositionFunc { get; }
        public Func<Vector2> TargetPositionFunc { get; }
        public int ProjectileType { get; }
        public float Speed { get; }
        public int Damage { get; }
        public float Knockback { get; }
        public bool UseSyncedRand { get; }
        public int RandSeedAiIndex { get; }
        public float RandomAngleOffset { get; }

        public ShootProjectileIntent(int projectileType, float speed, int damage, NPC npc, Func<Vector2> spawnPosition = null, Func<Vector2> targetPosition = null, float knockback = 0f, bool useSyncedRand = false, int randSeedAiIndex = 0, float randomAngleOffset = 0f)
        {
            ProjectileType = projectileType;
            Speed = speed;
            Damage = damage;
            Knockback = knockback;
            UseSyncedRand = useSyncedRand;
            RandSeedAiIndex = randSeedAiIndex;
            RandomAngleOffset = randomAngleOffset;
            SpawnPositionFunc = spawnPosition ?? (() => npc.Center);
            TargetPositionFunc = targetPosition ?? (() => Main.player[npc.target].Center);
        }
    }
}
