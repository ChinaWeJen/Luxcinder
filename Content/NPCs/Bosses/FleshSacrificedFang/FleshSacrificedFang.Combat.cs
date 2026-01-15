#nullable enable
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private int _vulnerableTicks;
    private float _vulnerableDamageMultiplier = 1f;

    private bool _hideHealthBar;
    private bool _contactDamageEnabled = true;

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        return _contactDamageEnabled;
    }

    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position)
    {
        return _hideHealthBar ? false : null;
    }

    public override void ModifyHitByItem(Player player, Item item, ref NPC.HitModifiers modifiers)
    {
        if (_vulnerableTicks > 0 && _vulnerableDamageMultiplier > 1f)
            modifiers.FinalDamage *= _vulnerableDamageMultiplier;
    }

    public override void ModifyHitByProjectile(Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        if (_vulnerableTicks > 0 && _vulnerableDamageMultiplier > 1f)
            modifiers.FinalDamage *= _vulnerableDamageMultiplier;
    }

    private void UpdateVulnerability()
    {
        if (_vulnerableTicks > 0)
        {
            _vulnerableTicks--;
            if (_vulnerableTicks <= 0)
                _vulnerableDamageMultiplier = 1f;
        }
        else
        {
            _vulnerableDamageMultiplier = 1f;
        }
    }

    private void ApplyVulnerability(int ticks, float damageMultiplier)
    {
        _vulnerableTicks = Math.Max(_vulnerableTicks, Math.Max(0, ticks));
        _vulnerableDamageMultiplier = MathHelper.Clamp(damageMultiplier, 1f, 5f);
    }
}

