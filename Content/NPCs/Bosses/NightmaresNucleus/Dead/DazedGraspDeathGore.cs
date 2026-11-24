using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Dead;

/// <summary>
/// 恍惚之握被击杀时掉落的尸块：直接拿链条自身的贴图当碎片（断开的一只手 / 一节身体 / 一截尾巴）。
/// 没做专门的血肉贴图——蠕虫类尸块在 Terraria 里本来就是原体节贴图落地。
/// </summary>
public sealed class DazedGraspHeadGore : ModGore
{
    public override string Texture =>
        "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGrasp";
}

public sealed class DazedGraspBodyGore : ModGore
{
    public override string Texture =>
        "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGraspBody";
}

public sealed class DazedGraspTailGore : ModGore
{
    public override string Texture =>
        "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGraspTail";
}
