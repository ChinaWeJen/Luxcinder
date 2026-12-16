using System.Runtime.CompilerServices;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>
/// 梦魇核心（<see cref="Content.NPCs.Bosses.NightmaresNucleus.NightmaresNucleus"/>）或血肉祭牙
/// （<see cref="Content.NPCs.Bosses.FleshSacrificedFang.FleshSacrificedFang"/>）在场时，
/// 临时把 LuxSR 的太阳体积光（<c>SunCorona</c>）强度置 0。
/// <para>
/// 体积光的逐像素遮挡用的是捕获到的场景亮度（<c>SunCorona.fx</c> 的 occludeMask），
/// 花丛烟雾这类加法特效会把暗场顶亮、把体积光阴影擦掉；Boss 在场直接关掉整段体积光最省事，
/// Boss 消失/退世界后恢复原值（不覆盖 LuxSR 自己的开关）。
/// </para>
/// </summary>
public sealed class LuxSRVolumetricSuppression : ModSystem
{
    private static bool _suppressed;
    private static bool _savedEnabled = true;
    private static float _savedStrength = 1f;

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        bool bossPresent = !Main.gameMenu && IsSuppressionBossPresent();
        Apply(bossPresent);
    }

    public override void OnWorldUnload() => Apply(false);

    private static bool IsSuppressionBossPresent()
    {
        int nightmareType = ModContent.NPCType<Content.NPCs.Bosses.NightmaresNucleus.NightmaresNucleus>();
        int fangType = ModContent.NPCType<Content.NPCs.Bosses.FleshSacrificedFang.FleshSacrificedFang>();

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active)
                continue;
            if (npc.type == nightmareType || npc.type == fangType)
                return true;
        }

        return false;
    }

    private static void Apply(bool suppress)
    {
        if (!ModLoader.HasMod("LuxSR"))
            return;
        if (suppress == _suppressed)
            return;

        _suppressed = suppress;
        SetVolumetricSuppressedLuxSR(suppress);
    }

    [JITWhenModsEnabled("LuxSR")]
    private static void SetVolumetricSuppressedLuxSR(bool suppress)
    {
        if (suppress)
        {
            _savedEnabled = LuxSR.Common.Graphics.Post.SunCoronaEffect.Enabled;
            _savedStrength = LuxSR.Common.Graphics.Post.SunCoronaEffect.Strength;
            LuxSR.Common.Graphics.Post.SunCoronaEffect.Strength = 0f;
        }
        else
        {
            LuxSR.Common.Graphics.Post.SunCoronaEffect.Enabled = _savedEnabled;
            LuxSR.Common.Graphics.Post.SunCoronaEffect.Strength = _savedStrength;
        }
    }
}
