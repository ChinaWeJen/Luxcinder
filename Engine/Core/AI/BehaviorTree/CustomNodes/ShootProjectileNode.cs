using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Engine.Core.BehaviorTree.CustomNodes
{
    public class ShootProjectileNode : Node
    {
        private readonly NPC _npc;
        private readonly Func<Vector2> _spawnPosition;
        private readonly Func<Vector2> _targetPosition;
        private readonly int _projectileType;
        private readonly float _speed;
        private readonly int _damage;
        private readonly float _knockback;
        private readonly bool _useSyncedRand;
        private readonly int _randSeedAiIndex;
        private readonly float _randomAngleOffset;

        public ShootProjectileNode(NPC npc, int projectileType, float speed, int damage,
            Func<Vector2> spawnPosition = null, Func<Vector2> targetPosition = null, float knockback = 0f,
            bool useSyncedRand = false, int randSeedAiIndex = 0, float randomAngleOffset = 0f)
        {
            _npc = npc;
            _projectileType = projectileType;
            _speed = speed;
            _damage = damage;
            _spawnPosition = spawnPosition ?? (() => _npc.Center);
            _targetPosition = targetPosition ?? (() => Main.player[_npc.target].Center);
            _knockback = knockback;
            _useSyncedRand = useSyncedRand;
            _randSeedAiIndex = randSeedAiIndex;
            _randomAngleOffset = randomAngleOffset;
        }

        public override NodeState Evaluate()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                return NodeState.Success;
            }

            Vector2 spawnPos = _spawnPosition();
            Vector2 targetPos = _targetPosition();
            Vector2 direction = (targetPos - spawnPos).SafeNormalize(Vector2.UnitX);
            Vector2 velocity = direction * _speed;

            if (_useSyncedRand)
            {
                float seed = (_randSeedAiIndex < 4) ? _npc.ai[_randSeedAiIndex] : _npc.localAI[_randSeedAiIndex - 4];
                var localRand = new Random((int)seed);
                float randomAngle = (float)(localRand.NextDouble() * 2 - 1) * _randomAngleOffset;
                velocity = velocity.RotatedBy(randomAngle);
            }

            Projectile.NewProjectile(_npc.GetSource_FromAI(), spawnPos, velocity, _projectileType, _damage, _knockback, Main.myPlayer);
            return NodeState.Success;
        }
    }
}
