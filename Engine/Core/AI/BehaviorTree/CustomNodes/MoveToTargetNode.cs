using System;
using Luxcinder.Engine.Components.AI;
using Luxcinder.Engine.Core.AI.Intents;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Engine.Core.BehaviorTree.CustomNodes
{
    public class MoveToTargetNode : Node
    {
        private readonly NPC _npc;
        private readonly AIComponent _aiComponent;
        private readonly Func<Vector2> _targetPositionProvider;
        private readonly float _speed;
        private readonly float _arrivalThreshold;

        public MoveToTargetNode(NPC npc, AIComponent aiComponent, Func<Vector2> targetPositionProvider, float speed, float arrivalThreshold = 16f)
        {
            _npc = npc;
            _aiComponent = aiComponent;
            _targetPositionProvider = targetPositionProvider;
            _speed = speed;
            _arrivalThreshold = arrivalThreshold;
        }

        public override NodeState Evaluate()
        {
            if (_aiComponent == null)
            {
                return NodeState.Failure;
            }

            Vector2 target = _targetPositionProvider();

            // 决策：如果已经到达，则成功。否则，发出移动意图。
            if (Vector2.DistanceSquared(_npc.Center, target) < _arrivalThreshold * _arrivalThreshold)
            {
                // 清除意图，防止移动系统继续执行旧意图
                if (_aiComponent.CurrentIntent is MoveToPositionIntent)
                    _aiComponent.CurrentIntent = null;
                return NodeState.Success;
            }

            // 生成意图，而不是直接执行
            _aiComponent.CurrentIntent = new MoveToPositionIntent(target, _speed, _arrivalThreshold);

            return NodeState.Running;
        }
    }
}
