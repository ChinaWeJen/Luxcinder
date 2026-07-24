using Luxcinder.Content.Projectiles.Bosses.SolarChariot;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot.LinkedEntities;

public sealed class RadiantSunFrigateA : RadiantSunFrigateBase
{
    protected override int EscortWidth => 96;
    protected override int EscortHeight => 58;
    protected override int EscortLife => 2000;
    protected override int EscortDamage => 60;
    protected override int EscortDefense => 38;
    protected override int FormationDuration => 160;
    protected override int WindupDuration => 40;
    protected override int FiringDuration => 24;
    protected override int RecoverDuration => 48;

    protected override float AttackAdvance => 300f;
    protected override float AttackLaneSpacing => 280f;

    protected override bool IsFiringTick(int tick)
        => tick == 1 || tick == 9 || tick == 17;

    protected override void FireVolley(Player target, int tick)
    {
        const float speed = 14f;
        int shotIndex = (tick - 1) / 8;
        float spread = (shotIndex - 1) * 0.075f;
        Vector2 direction = GetAimDirection(target, speed, maximumLeadTicks: 22f).RotatedBy(spread);
        Vector2 muzzle = NPC.Center + direction * (NPC.width * 0.46f);
        SpawnProjectile<PA>(muzzle, direction * speed, damageFactor: 0.55f, knockback: 2f);
    }
}
