using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang;

public sealed class BloodiedThornDamage : GlobalProjectile
{
    internal const float RangedMarker = 12345f;

    /// <summary>血荆棘额外滞留帧数（2026-12-12 DxP）。</summary>
    private const int ExtraLingerFrames = 20;

    /// <summary>原版 SharpTears 满尺寸阶段起点：ai[0] &lt; 20 是长大，30 开始淡出，35 消失。</summary>
    private const float GrowEndAge = 20f;

    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation)
        => entity.type == ProjectileID.SharpTears;

    public override void OnSpawn(Projectile projectile, IEntitySource source) => ApplyDamageType(projectile);

    public override bool PreAI(Projectile projectile)
    {
        ApplyDamageType(projectile);
        ApplyExtraLinger(projectile);
        return true;
    }

    /// <summary>
    /// 只处理我们血箭生成的血荆棘：满尺寸之后把 vanilla 的年龄自增抵掉，
    /// 让 ai[0] 停在 20 上 20 帧（保持当前外观），之后恢复原版长大→淡出→消失的时间线。
    /// </summary>
    private static void ApplyExtraLinger(Projectile projectile)
    {
        if (projectile.ai[2] != RangedMarker)
            return;

        if (projectile.localAI[1] >= ExtraLingerFrames || projectile.ai[0] < GrowEndAge)
            return;

        projectile.localAI[1] += 1f;
        projectile.ai[0] -= 1f; // 抵消本帧 AI 末尾的 +1
    }

    private static void ApplyDamageType(Projectile projectile)
    {
        // ai[2] travels in the vanilla projectile packet; SharpTears does not use it.
        if (projectile.ai[2] == RangedMarker)
            projectile.DamageType = DamageClass.Ranged;
    }
}
