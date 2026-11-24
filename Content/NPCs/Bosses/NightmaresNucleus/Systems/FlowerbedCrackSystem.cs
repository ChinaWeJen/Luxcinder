using System;
using Microsoft.Xna.Framework;
using Terraria;
using Luxcinder.Content.Effects;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;

/// <summary>
/// 记录"刚在花丛里"，用于判断死亡是否由花丛毒造成；
/// 判定成立时触发 Noxus 式三角碎屏（<see cref="NoxusScreenShatter"/>）。
/// <para>旧的 Voronoi 裂纹/碎屏已删除。</para>
/// </summary>
public sealed class FlowerbedPoisonPlayer : ModPlayer
{
    private int _insideTicks;

    /// <summary>花丛系统每帧命中时调用。</summary>
    internal void MarkInside() => _insideTicks = 45;

    public override void PostUpdate()
    {
        if (_insideTicks > 0)
            _insideTicks--;
    }

    public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        // 必须是"刚踩在花丛里 + 身上有花丛挂的酸性毒液"
        if (_insideTicks <= 0 || !Player.HasBuff(BuffID.Venom))
            return;

        Vector2 focus = Player.Center;
        ScreenShakeSystem.ShakeAt(focus, 6f, 1600f);
        SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.05f, Pitch = -0.18f }, focus);
    }
}
