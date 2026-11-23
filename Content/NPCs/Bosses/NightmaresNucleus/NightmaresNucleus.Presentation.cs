using Luxcinder.Content.Effects;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    /// <summary>
    /// 二阶段（50%）切换演出：白闪 + 暗角 + 停帧 + 震屏。
    /// 只在本机客户端播放（服务器调用时直接返回）。
    /// </summary>
    internal void PlaySecondPhasePresentation()
    {
        if (Main.dedServ)
            return;

        BossPresentationSystem.Flash(new Color(235, 210, 255), ticks: 6, startAlpha: 0.55f);
        BossPresentationSystem.Vignette(0.45f, ticks: 90);
        BossPresentationSystem.HitStop(NPC, ticks: 5);
        ScreenShatterSystem.Shatter(NPC.Center, strength: 1.15f, ticks: 46, shakePower: 9f);
    }
}
