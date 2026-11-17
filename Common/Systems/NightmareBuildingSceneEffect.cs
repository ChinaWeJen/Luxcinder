#nullable enable
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>
/// 梦魇建筑场景音乐：建筑范围内用 Environment 优先级压过洞穴/腐地音乐；
/// Boss 战（Boss 优先级）仍会正常盖过它。
/// </summary>
internal sealed class NightmareBuildingSceneEffect : ModSceneEffect
{
    public override SceneEffectPriority Priority => SceneEffectPriority.Environment;

    public override int Music => NightmareBuildingMusicSystem.MusicSlot;

    public override bool IsSceneEffectActive(Player player)
        => NightmareBuildingMusicSystem.IsPlayerInRange(player);
}
