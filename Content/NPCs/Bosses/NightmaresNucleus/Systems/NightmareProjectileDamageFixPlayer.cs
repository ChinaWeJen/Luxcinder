using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;

/// <summary>
/// 引擎在敌对弹幕命中玩家时会把 <c>Projectile.damage</c> 先过 <c>Main.DamageVar</c>（±15%），
/// 再无条件 ×2（<c>Projectile.Damage_EVP</c> 传给 <c>Player.Hurt</c> 的 Damage）。
/// 本 Boss 的弹幕伤害已经由 <see cref="Luxcinder.Content.NPCs.Core.NPCUtils.DifficultyValue"/> 按难度写死为最终基础值，
/// 这里对本命名空间的弹幕把 <c>SourceDamage</c> 乘 0.5，恰好抵消引擎的 ×2；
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

        modifiers.SourceDamage *= 0.5f;
    }
}
