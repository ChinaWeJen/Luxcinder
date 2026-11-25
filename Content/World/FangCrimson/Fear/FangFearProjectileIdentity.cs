using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.FangCrimson.Fear;

/// <summary>Single-player projectile identity can equal a recycled slot; receipts need a spawn generation.</summary>
public sealed class FangFearProjectileIdentity : GlobalProjectile
{
    private static ulong next;
    public override bool InstancePerEntity => true;
    internal ulong Generation { get; private set; }
    public override void OnSpawn(Projectile projectile, IEntitySource source) => Generation = ++next;
}
