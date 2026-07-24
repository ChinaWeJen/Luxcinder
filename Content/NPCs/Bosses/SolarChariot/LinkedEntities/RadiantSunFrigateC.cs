using Luxcinder.Content.Projectiles.Bosses.SolarChariot;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot.LinkedEntities;

public sealed class RadiantSunFrigateC : RadiantSunFrigateBase
{
    protected override int EscortWidth => 82;
    protected override int EscortHeight => 50;
    protected override int EscortLife => 1400;
    protected override int EscortDamage => 50;
    protected override int EscortDefense => 28;
    protected override int FormationDuration => 235;
    protected override int WindupDuration => 42;
    protected override int FiringDuration => 30;
    protected override int RecoverDuration => 52;

    protected override float AttackAdvance => 340f;
    protected override float AttackLaneSpacing => 230f;
    protected override float AttackVerticalBias => 20f;

    protected override bool IsFiringTick(int tick)
        => tick == 1 || tick == 7 || tick == 13 || tick == 19 || tick == 25;

    protected override void FireVolley(Player target, int tick)
    {
        int shotIndex = (tick - 1) / 6;
        float speed = 11.5f + shotIndex * 0.45f;
        float sweep = (shotIndex - 2) * 0.105f;
        Vector2 direction = GetAimDirection(target, speed, maximumLeadTicks: 24f).RotatedBy(sweep);
        Vector2 muzzle = NPC.Center + direction * (NPC.width * 0.46f);
        SpawnProjectile<PB>(muzzle, direction * speed, damageFactor: 0.58f, knockback: 1.8f);
    }
}
