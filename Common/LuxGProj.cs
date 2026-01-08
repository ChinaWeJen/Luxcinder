using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Common;

public class LuxGProj : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    public bool NoIchorDebuff;

    public override void OnHitPlayer(Projectile projectile, Player target, Player.HurtInfo info)
    {
        if (!NoIchorDebuff)
            return;

        // 保险：某些弹幕会在原始逻辑里再次补 buff，因此同时给 2 tick 的清除窗口
        target.ClearBuff(BuffID.Ichor);
        LuxModPlayer mp = target.GetModPlayer<LuxModPlayer>();
        mp.SuppressIchorTicks = Math.Max(mp.SuppressIchorTicks, 2);
    }
}
