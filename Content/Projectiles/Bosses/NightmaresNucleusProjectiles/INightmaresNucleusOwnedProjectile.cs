namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

public interface INightmaresNucleusOwnedProjectile
{
    int SourceBossId { get; }
    void BindToBoss(int bossId);
}
