using System;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Core.BossPhysics;

/// <summary>
/// A small semi-implicit fluid integrator for hovering bodies.
/// All values use Terraria's pixel-per-tick units. It applies forces only;
/// Terraria remains responsible for advancing the NPC and resolving tiles.
/// </summary>
public readonly struct BossFluidProfile
{
    public float Gravity { get; }
    public float Buoyancy { get; }
    public float AirDrag { get; }
    public float FluidDrag { get; }
    public float SpringStrength { get; }
    public float SpringDamping { get; }
    public float MaxSpeed { get; }

    public BossFluidProfile(float gravity, float buoyancy, float airDrag, float fluidDrag,
        float springStrength, float springDamping, float maxSpeed)
    {
        Gravity = Math.Max(0f, gravity);
        Buoyancy = Math.Max(0f, buoyancy);
        AirDrag = Math.Clamp(airDrag, 0f, 1f);
        FluidDrag = Math.Clamp(fluidDrag, 0f, 1f);
        SpringStrength = Math.Max(0f, springStrength);
        SpringDamping = Math.Max(0f, springDamping);
        MaxSpeed = Math.Max(0f, maxSpeed);
    }
}

public static class BossFluidPhysics
{
    /// <summary>
    /// Applies gravity, buoyancy, spring force and quadratic-like drag in one
    /// stable step. The spring target is the body's desired center of mass.
    /// </summary>
    public static void Integrate(NPC npc, Vector2 targetCenter, in BossFluidProfile profile)
    {
        float submerged = Collision.WetCollision(npc.position, npc.width, npc.height) ? 1f : 0f;
        Vector2 displacement = targetCenter - npc.Center;
        Vector2 acceleration = new Vector2(0f, profile.Gravity - profile.Buoyancy * submerged)
            + displacement * profile.SpringStrength
            - npc.velocity * profile.SpringDamping;

        float drag = Math.Clamp(profile.AirDrag + (profile.FluidDrag - profile.AirDrag) * submerged, 0f, 1f);
        npc.velocity = PhysicsMotion2D.ApplyLinearDamping(npc.velocity + acceleration, drag);

        if (profile.MaxSpeed > 0f && npc.velocity.LengthSquared() > profile.MaxSpeed * profile.MaxSpeed)
            npc.velocity = PhysicsMotion2D.ClampMagnitude(npc.velocity, profile.MaxSpeed);
    }
}
