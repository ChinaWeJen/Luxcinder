using Luxcinder.Content.Players;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles;

public sealed class RottingFearGlobalProjectile : GlobalProjectile
{
    public override void OnHitPlayer(Projectile projectile, Player target, Player.HurtInfo info)
    {
        if (projectile.ModProjectile is not IRottingFearLaser)
            return;

        RottingFearPlayer.TryApplyFromLaser(target, projectile);
    }
}
