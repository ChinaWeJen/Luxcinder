using System.Runtime.CompilerServices;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>
/// 梦魇核心（<see cref="Content.NPCs.Bosses.NightmaresNucleus.NightmaresNucleus"/>）或血肉祭牙
/// （<see cref="Content.NPCs.Bosses.FleshSacrificedFang.FleshSacrificedFang"/>）在场时，
/// 临时关闭 LuxSR 的物块环境光遮蔽（<c>TileAOEffect</c>，即贴墙/墙角体积阴影）。
/// <para>
/// 这块场地的花丛烟雾是加法特效，而 TileAO 会按 tileTarget 的轮廓给整屏压暗；
/// Boss 在场直接关掉 AO 最省事，Boss 消失/退世界后恢复原值（不覆盖 LuxSR 自己的开关）。
/// 写法仿 <see cref="LuxSRWeatherSuppression"/>：<c>[JITWhenModsEnabled("LuxSR")]</c> + <c>ModLoader.HasMod</c>。
/// </para>
/// </summary>
public sealed class LuxSRTileAOSuppression : ModSystem
{
    private static bool _suppressed;
    private static bool _savedEnabled = true;
    private static float _savedStrength = 0.45f;

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        bool bossPresent = !Main.gameMenu && IsSuppressionBossPresent();
        Apply(bossPresent);
    }

    public override void OnWorldUnload() => Apply(false);

    public override void Unload()
    {
        Apply(false);
        _suppressed = false;
    }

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
        SetTileAOSuppressedLuxSR(suppress);
    }

    [JITWhenModsEnabled("LuxSR")]
    private static void SetTileAOSuppressedLuxSR(bool suppress)
    {
        if (suppress)
        {
            _savedEnabled = LuxSR.Common.Graphics.Post.TileAOEffect.Enabled;
            _savedStrength = LuxSR.Common.Graphics.Post.TileAOEffect.Strength;
            LuxSR.Common.Graphics.Post.TileAOEffect.Strength = 0f;
            LuxSR.Common.Graphics.Post.TileAOEffect.Enabled = false;
        }
        else
        {
            LuxSR.Common.Graphics.Post.TileAOEffect.Enabled = _savedEnabled;
            LuxSR.Common.Graphics.Post.TileAOEffect.Strength = _savedStrength;
        }
    }
}
