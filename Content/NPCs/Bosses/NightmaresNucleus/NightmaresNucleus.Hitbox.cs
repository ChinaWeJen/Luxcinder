using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private int FinalTransitionLife => Math.Max(1, (int)(NPC.lifeMax * FinalPhaseHealthRatio));

    private bool CanTakeEncounterHit => IsEyeAwake && !_deathSequenceStarted && !NPC.dontTakeDamage && !HasAliveRottenLair()
        && (_finalTransitionCompleted || NPC.life > FinalTransitionLife);

    internal bool IntersectsHitCircle(Rectangle other)
    {
        Vector2 center = NPC.Center + new Vector2(BossDrawOffsetX + HitCircleOffsetX, BossDrawOffsetY + HitCircleOffsetY);
        float x = center.X - MathHelper.Clamp(center.X, other.Left, other.Right);
        float y = center.Y - MathHelper.Clamp(center.Y, other.Top, other.Bottom);
        float radius = HitCircleRadius * NPC.scale;
        return x * x + y * y <= radius * radius;
    }

    public override bool? CanBeHitByProjectile(Projectile projectile)
        => CanTakeEncounterHit && IntersectsHitCircle(projectile.Hitbox) ? null : false;

    public override bool? CanBeHitByItem(Player player, Item item)
        => CanTakeEncounterHit ? null : false;

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        ApplyFlowerDamageReduction(ref modifiers);
        if (!_finalTransitionCompleted)
            modifiers.SetMaxDamage(Math.Max(1, NPC.life - FinalTransitionLife));
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        cooldownSlot = ImmunityCooldownID.Bosses;
        return CanTakeEncounterHit && IntersectsHitCircle(target.Hitbox);
    }
}

public sealed class NightmareNucleusMeleeCollision : ModPlayer
{
    public override bool? CanMeleeAttackCollideWithNPC(Item item, Rectangle meleeAttackHitbox, NPC target)
        => target.ModNPC is NightmaresNucleus nucleus && !nucleus.IntersectsHitCircle(meleeAttackHitbox) ? false : null;
}
