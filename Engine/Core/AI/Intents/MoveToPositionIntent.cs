using Microsoft.Xna.Framework;

namespace Luxcinder.Engine.Core.AI.Intents
{
    public class MoveToPositionIntent : IIntent
    {
        public Vector2 TargetPosition { get; }
        public float Speed { get; }
        public float ArrivalThreshold { get; }

        public MoveToPositionIntent(Vector2 targetPosition, float speed, float arrivalThreshold = 16f)
        {
            TargetPosition = targetPosition;
            Speed = speed;
            ArrivalThreshold = arrivalThreshold;
        }
    }
}
