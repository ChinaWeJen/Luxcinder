using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Core.Physics;

public static class PhysicsProjectile2D
{
    private const float MinimumSpeedSquared = 1e-6f;

    /// <summary>Apply one game-tick of acceleration, exponential drag, speed limiting, and optional facing.</summary>
    public static void Update(Projectile projectile, in PhysicsProfile2D profile, float deltaTicks = 1f)
    {
        ArgumentNullException.ThrowIfNull(projectile);
        projectile.velocity = PhysicsMotion2D.IntegrateVelocity(
            projectile.velocity,
            profile.Acceleration,
            profile.DragRate,
            deltaTicks,
            profile.MaxSpeed);

        if (profile.AlignRotationToVelocity && projectile.velocity.LengthSquared() > MinimumSpeedSquared)
            projectile.rotation = projectile.velocity.ToRotation() + profile.RotationOffset;
    }

    /// <summary>Resolve an axis-aligned tile impact from inside ModProjectile.OnTileCollide.</summary>
    /// <returns>True when the projectile should die, following tModLoader's OnTileCollide contract.</returns>
    public static bool OnTileCollide(Projectile projectile, Vector2 oldVelocity, in PhysicsProfile2D profile)
    {
        ArgumentNullException.ThrowIfNull(projectile);
        Vector2 allowedVelocity = projectile.velocity;
        bool hit = PhysicsMotion2D.ResolveAxisAlignedCollision(
            ref projectile.velocity,
            allowedVelocity,
            oldVelocity,
            profile.Restitution,
            profile.SurfaceFriction);

        if (!hit || profile.Restitution <= 0f || projectile.velocity.LengthSquared() <= MinimumSpeedSquared)
            return true;

        projectile.netUpdate = true;
        return false;
    }
}
