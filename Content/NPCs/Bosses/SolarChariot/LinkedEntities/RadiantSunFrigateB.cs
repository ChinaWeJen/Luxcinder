using Luxcinder.Content.Projectiles.Bosses.SolarChariot;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot.LinkedEntities;

public sealed class RadiantSunFrigateB : RadiantSunFrigateBase
{
    protected override int EscortWidth => 86;
    protected override int EscortHeight => 56;
    protected override int EscortLife => 1550;
    protected override int EscortDamage => 52;
    protected override int EscortDefense => 32;
    protected override int FormationDuration => 205;
    protected override int WindupDuration => 52;
    protected override int FiringDuration => 2;
    protected override int RecoverDuration => 60;

    protected override float AttackAdvance => 180f;
    protected override float AttackLaneSpacing => 320f;
    protected override float AttackVerticalBias => -90f;

    protected override bool IsFiringTick(int tick) => tick == 1;

    protected override void FireVolley(Player target, int tick)
    {
        const int projectileCount = 6;
        const float speed = 9.5f;
        float aimAngle = GetAimDirection(target, speed, maximumLeadTicks: 16f).ToRotation();
        float phaseOffset = Slot * MathHelper.Pi / 18f;

        for (int i = 0; i < projectileCount; i++)
        {
            Vector2 direction = (aimAngle + phaseOffset + MathHelper.TwoPi * i / projectileCount).ToRotationVector2();
            Vector2 muzzle = NPC.Center + direction * (NPC.width * 0.42f);
            SpawnProjectile<PB>(muzzle, direction * speed, damageFactor: 0.42f, knockback: 1.5f);
        }
    }
}
