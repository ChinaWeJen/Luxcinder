using System;
using Terraria;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;

/// <summary>
/// 引擎对敌对弹幕命中玩家叠加了两层额外倍率：
/// <list type="number">
/// <item><c>Projectile.Damage_EVP</c>：<c>Projectile.damage</c> 先过 <c>Main.DamageVar</c>（±15%），再 ×2；</item>
/// <item><c>CombinedHooks.ModifyHitByProjectile</c>：再 × <c>Main.GameModeInfo.EnemyDamageMultiplier</c>
/// （经典 1 / 专家 2 / 大师 3，旅途模式按难度滑块）。</item>
/// </list>
/// 本 Boss 的伤害已经由 <see cref="Luxcinder.Content.NPCs.Core.NPCUtils.DifficultyValue"/> 按难度写死为最终基础值，
/// 这里在 <c>ModPlayer.ModifyHurt</c>（位于上述两层之后）把本命名空间弹幕的 <c>SourceDamage</c>
/// 乘 <c>0.5 / EnemyDamageMultiplier</c>，把两层一起抵消，只保留原版 ±15% 浮动。
/// 直接调用 <c>player.Hurt</c> 的攻击（花藤、腐影轰炸等）不经过弹幕通道，不受影响。
/// </summary>
public sealed class NightmareProjectileDamageFixPlayer : ModPlayer
{
    private const string ProjectileNamespace = "Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles";

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (modifiers.PvP || Player.dead)
            return;
        if (!modifiers.DamageSource.TryGetCausingEntity(out Entity source))
            return;
        if (source is not Projectile projectile || projectile.ModProjectile is null)
            return;

        string? ns = projectile.ModProjectile.GetType().Namespace;
        if (ns != ProjectileNamespace)
            return;

        modifiers.SourceDamage *= 0.5f / DifficultyMultiplier();
    }

    /// <summary>与 <c>CombinedHooks.ModifyHitByProjectile</c> 相同的难度倍率。</summary>
    private static float DifficultyMultiplier()
    {
        float multiplier = Main.GameModeInfo.EnemyDamageMultiplier;
        if (Main.GameModeInfo.IsJourneyMode)
        {
            CreativePowers.DifficultySliderPower power = CreativePowerManager.Instance.GetPower<CreativePowers.DifficultySliderPower>();
            if (power is not null && power.GetIsUnlocked())
                multiplier = power.StrengthMultiplierToGiveNPCs;
        }

        return multiplier > 0f ? multiplier : 1f;
    }
}
