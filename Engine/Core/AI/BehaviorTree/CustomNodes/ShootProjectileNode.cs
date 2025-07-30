using Luxcinder.Engine.Components.AI;
using Luxcinder.Engine.Core.AI.Intents;
using Terraria;

namespace Luxcinder.Engine.Core.BehaviorTree.CustomNodes
{
    public class ShootProjectileNode : Node
    {
        private readonly AIComponent _aiComponent;
        private readonly ShootProjectileIntent _intentToFire;

        // 我们将所有参数直接传递给意图的构造函数
        public ShootProjectileNode(NPC npc, AIComponent aiComponent, int projectileType, float speed, int damage,
            System.Func<Vector2> spawnPosition = null, System.Func<Vector2> targetPosition = null, float knockback = 0f,
            bool useSyncedRand = false, int randSeedAiIndex = 0, float randomAngleOffset = 0f)
        {
            _aiComponent = aiComponent;

            // 节点创建时就构建好了意图模板
            _intentToFire = new ShootProjectileIntent(projectileType, speed, damage, npc, spawnPosition, targetPosition,
                knockback, useSyncedRand, randSeedAiIndex, randomAngleOffset);
        }

        public override NodeState Evaluate()
        {
            if (_aiComponent == null)
            {
                return NodeState.Failure;
            }

            // 决策：发出射击意图
            _aiComponent.CurrentIntent = _intentToFire;

            // 射击是一个瞬时动作，所以我们假设意图被发出后，这一帧的决策就成功了。
            // 执行系统将在同一帧或下一帧处理这个意图。
            return NodeState.Success;
        }
    }
}
