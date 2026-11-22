using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang;

public sealed class BloodiedThornDamage : GlobalProjectile
{
    internal const float RangedMarker = 12345f;

    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation)
        => entity.type == ProjectileID.SharpTears;

    public override void OnSpawn(Projectile projectile, IEntitySource source) => ApplyDamageType(projectile);

    public override bool PreAI(Projectile projectile)
    {
        ApplyDamageType(projectile);
        return true;
    }

    private static void ApplyDamageType(Projectile projectile)
    {
        // ai[2] travels in the vanilla projectile packet; SharpTears does not use it.
        if (projectile.ai[2] == RangedMarker)
            projectile.DamageType = DamageClass.Ranged;
    }
}
