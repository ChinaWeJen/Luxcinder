using System;
using Luxcinder.Core.ParticleSystem;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Core.Physics;

/// <summary>Optional gravity, drag, and tile-bounce behavior for custom BaseParticle effects.</summary>
public abstract class PhysicsParticle : BaseParticle
{
    private readonly PhysicsProfile2D _physics;

    public Vector2 CollisionSize { get; set; } = new(2f, 2f);
    public bool TileCollision { get; set; }
    public float AngularVelocity { get; set; }
    public float AngularDragRate { get; set; }

    protected PhysicsParticle(in PhysicsProfile2D physics) => _physics = physics;

    public override void Update()
    {
        Velocity = PhysicsMotion2D.IntegrateVelocity(Velocity, _physics.Acceleration, _physics.DragRate, 1f, _physics.MaxSpeed);
        Rotation += AngularVelocity;
        if (float.IsFinite(AngularDragRate) && AngularDragRate > 0f)
            AngularVelocity *= MathF.Exp(-AngularDragRate);
    }

    public override void Move()
    {
        if (!TileCollision)
        {
            base.Move();
            return;
        }

        if (!float.IsFinite(CollisionSize.X) || !float.IsFinite(CollisionSize.Y)
            || CollisionSize.X <= 0f || CollisionSize.Y <= 0f)
        {
            base.Move();
            return;
        }

        PhysicsCollisionResult2D result = PhysicsCollision2D.MoveAabb(
            Position,
            Velocity,
            CollisionSize,
            1f,
            _physics.Restitution,
            _physics.SurfaceFriction,
            ResolveTileCollision);
        Position = result.Position;
        Velocity = result.Velocity;
    }

    private static Vector2 ResolveTileCollision(Vector2 topLeft, Vector2 displacement, int width, int height)
        => Collision.TileCollision(topLeft, displacement, width, height);
}
