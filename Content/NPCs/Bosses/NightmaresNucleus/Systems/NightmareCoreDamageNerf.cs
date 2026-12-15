using System;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;

/// <summary>
/// 梦魇核心战伤害统一削减：
/// 核心本体 / 核心召唤物还活着时，敌对 NPC 与敌对弹幕的**基础伤害** × 0.2（-80%）。
/// <para>
/// 作用在 <see cref="Player.HurtModifiers.SourceDamage"/>（防御前的基础伤害），
/// 不是 <see cref="Player.HurtModifiers.FinalDamage"/>（防御后的最终伤害）。
/// 环境伤害、PvP、玩家自己的弹幕不受影响。
/// </para>
/// </summary>
public sealed class NightmareCoreDamageNerf : ModPlayer
{
    private const float DamageMultiplier = 0.2f;
    private const string NpcNamespace = "Luxcinder.Content.NPCs.Bosses.NightmaresNucleus";
    private const string ProjectileNamespace = "Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles";

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (Player.whoAmI != Main.myPlayer || Player.dead)
            return;

        // PvP、玩家自己的弹幕、环境伤害不碰。
        if (modifiers.PvP)
            return;

        // 只削敌对实体造成的伤害；没有来源实体的环境伤害保持原样。
        if (!modifiers.DamageSource.TryGetCausingEntity(out Entity source))
            return;

        bool hostile = source switch
        {
            NPC npc => npc.active && !npc.friendly && !npc.townNPC,
            Projectile projectile => projectile.active && projectile.hostile,
            _ => false
        };

        if (!hostile)
            return;

        // 核心战期间所有怪物攻击都削；核心死后残留的核心弹幕/召唤物也削。
        if (!IsNightmareCoreActive() && !IsNightmareCoreSource(source))
            return;

        modifiers.SourceDamage *= DamageMultiplier;
    }

    private static bool IsNightmareCoreActive()
    {
        int bossType = ModContent.NPCType<NightmaresNucleus>();
        int coreType = ModContent.NPCType<NightmaresNucleusSummon>();
        return NPC.AnyNPCs(bossType) || NPC.AnyNPCs(coreType);
    }

    private static bool IsNightmareCoreSource(Entity source)
    {
        string? ns = source switch
        {
            NPC npc => npc.ModNPC?.GetType().Namespace,
            Projectile projectile => projectile.ModProjectile?.GetType().Namespace,
            _ => null
        };

        return ns is not null
            && (ns.StartsWith(NpcNamespace, StringComparison.Ordinal)
                || ns.StartsWith(ProjectileNamespace, StringComparison.Ordinal));
    }
}
