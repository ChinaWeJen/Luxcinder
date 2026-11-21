using Luxcinder.Content.NPCs.Bosses;
using Terraria;
using Terraria.ID;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.FangCrimson.Fear;

/// <summary>A dodgeable committed silk shot brings wall campers into the forelegs' physical reach.</summary>
public sealed class FangFearSilk : ModProjectile
{
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FleshSacrificedFang;
    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.WebSpit;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.hostile = true; Projectile.friendly = false; Projectile.tileCollide = false;
        Projectile.ignoreWater = true; Projectile.penetrate = 1; Projectile.timeLeft = 100;
    }
    public override void AI()
    {
        if (!FangFearSystem.Running) { Projectile.Kill(); return; }
        Projectile.rotation += .06f;
        if (Projectile.timeLeft < 12) Projectile.alpha += 20;
    }
    public override void OnHitPlayer(Player target, Player.HurtInfo info) => target.GetModPlayer<FangFearPlayer>().SilkHit();
}

/// <summary>Single-player projectile identity can equal a recycled slot; receipts need a spawn generation.</summary>
public sealed class FangFearProjectileIdentity : GlobalProjectile
{
    private static ulong next;
    public override bool InstancePerEntity => true;
    internal ulong Generation { get; private set; }
    public override void OnSpawn(Projectile projectile, IEntitySource source) => Generation = ++next;
}
