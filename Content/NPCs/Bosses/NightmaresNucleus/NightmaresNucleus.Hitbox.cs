using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private bool IntersectsHitCircle(Rectangle other)
    {
        Vector2 center = NPC.Center + new Vector2(BossDrawOffsetX, BossDrawOffsetY) + new Vector2(HitCircleOffsetX, HitCircleOffsetY);
        float closestX = MathHelper.Clamp(center.X, other.Left, other.Right);
        float closestY = MathHelper.Clamp(center.Y, other.Top, other.Bottom);
        float dx = center.X - closestX;
        float dy = center.Y - closestY;
        float radius = HitCircleRadius * NPC.scale;
        return (dx * dx + dy * dy) <= (radius * radius);
    }

    private static readonly string[] PlayerMeleeRectMemberNames =
    {
        "itemRectangle",
        "ItemRectangle",
        "itemRect",
        "ItemRect",
        "itemHitbox",
        "ItemHitbox"
    };

    private static bool TryGetPlayerMeleeHitbox(Player player, out Rectangle hitbox)
    {
        Type t = typeof(Player);
        foreach (string name in PlayerMeleeRectMemberNames)
        {
            FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f != null && f.FieldType == typeof(Rectangle))
            {
                object v = f.GetValue(player);
                if (v is Rectangle r)
                {
                    hitbox = r;
                    return true;
                }
                continue;
            }

            PropertyInfo p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p != null && p.PropertyType == typeof(Rectangle) && p.GetIndexParameters().Length == 0)
            {
                object v = p.GetValue(player);
                if (v is Rectangle r)
                {
                    hitbox = r;
                    return true;
                }
            }
        }

        hitbox = default;
        return false;
    }

    public override bool? CanBeHitByProjectile(Projectile projectile)
    {
        if (projectile == null || !projectile.active)
            return null;
        if (IsAwakeningCinematicActive)
            return false;
        if (HasAliveRottenLair())
            return false;

        return IntersectsHitCircle(projectile.Hitbox) ? null : false;
    }

    public override bool? CanBeHitByItem(Player player, Item item)
    {
        Rectangle hitbox = player.Hitbox;
        if (TryGetPlayerMeleeHitbox(player, out Rectangle meleeHitbox))
            hitbox = meleeHitbox;
        if (IsAwakeningCinematicActive)
            return false;
        if (HasAliveRottenLair())
            return false;

        return IntersectsHitCircle(hitbox) ? null : false;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        if (target == null || !target.active)
            return false;

        return IntersectsHitCircle(target.Hitbox);
    }
}
