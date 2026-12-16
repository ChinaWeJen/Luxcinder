using System;
using System.Reflection;
using Luxcinder.Systems.Vowrose;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus : IVowroseBullseyeAnchor
{
    // —— 誓约靶心锚点（2026-11-19）——
    // 本 Boss 只有"眼睛"那个圆能受击（IntersectsHitCircle），躯干只是贴图；
    // 不实现这个接口的话靶心会按 NPC.Hitbox 随机撒到躯干上，远程永远射不中。
    Vector2 IVowroseBullseyeAnchor.BullseyeAnchorCenter =>
        NPC.Center + new Vector2(BossDrawOffsetX + HitCircleOffsetX, BossDrawOffsetY + HitCircleOffsetY);

    float IVowroseBullseyeAnchor.BullseyeAnchorRadius => HitCircleRadius * NPC.scale;

    /// <summary>
    /// 克盾/日耀冲刺用：把本体的冲刺碰撞箱收成眼睛圆的外接矩形。
    /// 其他 NPC 原样返回。
    /// </summary>
    internal static Rectangle GetDashCollisionRect(NPC npc)
    {
        if (npc is null || !npc.active || npc.type != ModContent.NPCType<NightmaresNucleus>())
            return npc?.getRect() ?? Rectangle.Empty;

        Vector2 center = npc.Center
            + new Vector2(BossDrawOffsetX, BossDrawOffsetY)
            + new Vector2(HitCircleOffsetX, HitCircleOffsetY);
        float radius = HitCircleRadius * npc.scale;
        int size = Math.Max(2, (int)MathF.Round(radius * 2f));
        return new Rectangle(
            (int)MathF.Round(center.X - size * 0.5f),
            (int)MathF.Round(center.Y - size * 0.5f),
            size,
            size);
    }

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
        // 四角接力：本体隐入黑暗，整段时间不可受击（设计案 §3）
        if (IsRelayLaserActive)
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
        // 四角接力：本体隐入黑暗，整段时间不可受击（设计案 §3）
        if (IsRelayLaserActive)
            return false;

        return IntersectsHitCircle(hitbox) ? null : false;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        if (target == null || !target.active)
            return false;
        // 隐没期间不该靠"看不见的本体"撞人
        if (IsRelayLaserActive)
            return false;

        return IntersectsHitCircle(target.Hitbox);
    }
}
