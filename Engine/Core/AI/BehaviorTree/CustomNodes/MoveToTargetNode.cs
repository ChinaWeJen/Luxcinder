using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Engine.Core.BehaviorTree.CustomNodes
{
    // This is a conceptual node. It assumes a MovementComponent exists.
    // We will create MovementComponent in a later step. For now, this sets up the structure.
    public class MoveToTargetNode : Node
    {
        private readonly NPC _npc;
        private readonly Func<Vector2> _targetPosition;
        private readonly float _arrivalThreshold;
        // private readonly MovementComponent _movement; // Assumes GetComponent<MovementComponent>() exists

        public MoveToTargetNode(NPC npc, Func<Vector2> targetPosition, float arrivalThreshold = 16f)
        {
            _npc = npc;
            _targetPosition = targetPosition;
            _arrivalThreshold = arrivalThreshold;
            // _movement = _npc.GetComponent<MovementComponent>(); // How it would work
        }

        public override NodeState Evaluate()
        {
            // if (_movement == null) return NodeState.Failure;

            Vector2 target = _targetPosition();
            // _movement.SetTarget(target); // Tell component where to go

            if (Vector2.DistanceSquared(_npc.Center, target) < _arrivalThreshold * _arrivalThreshold)
            {
                return NodeState.Success;
            }

            // For now, let's use simple velocity to make it compile
            Vector2 direction = (target - _npc.Center).SafeNormalize(Vector2.Zero);
            _npc.velocity = direction * 8f; // Placeholder speed

            return NodeState.Running;
        }
    }
}
