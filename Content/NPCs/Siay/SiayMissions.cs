#nullable enable
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Systems.World;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Siay;

/// <summary>
/// 把 Siay 的任务定义/注册从对话逻辑中拆出来，避免“一个文件既管任务又管对话”的雪球耦合。
/// </summary>
internal static class SiayMissions
{
    internal const string Help = "Siay_Help";
    internal const string Tower = "Siay_Tower";
    internal const string Chase = "Siay_ChaseFlash";
    internal const string Shimmer = "Siay_Shimmer";

    internal static void Register(Mod mod)
    {
        const string npcInternalName = Siay.NPCInternalName;

        MissionRegistry.RegisterMission(Help, () => new MissionBuilder()
                .Id(Help)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.First_Books.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.First_Books.Description"))
                .Condition(new ItemCollectCondition(ModContent.ItemType<Encyclopedia>(), 1))
                .Condition(new ItemCollectCondition(ModContent.ItemType<ScienceTechnologyANDInnovation>(), 1))
                .Condition(new ItemCollectCondition(ModContent.ItemType<SurvivalGuide>(), 1))
                .Build(),
            null);

        MissionRegistry.RegisterMission(Tower, () => new MissionBuilder()
                .Id(Tower)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Tower.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Tower.Description"))
                .Condition(new WorldFlagCondition(LuxWorldFlags.DeepLightTowerPlaced, $"{npcInternalName}.Missions.Tower.Condition"))
                .Build(),
            null);

        MissionRegistry.RegisterMission(Chase, () => new MissionBuilder()
                .Id(Chase)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Chase.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Chase.Description"))
                .Condition(new WorldFlagCondition(LuxWorldFlags.DownedNightmareCore, $"{npcInternalName}.Missions.Chase.Condition"))
                .Build(),
            null);

        MissionRegistry.RegisterMission(Shimmer, () => new MissionBuilder()
                .Id(Shimmer)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Shimmer.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Shimmer.Description"))
                .Condition(new BiomeCondition("Shimmer"))
                .Build(),
            null);
    }

    internal sealed class SiayMissionsSystem : ModSystem
    {
        public override void OnModLoad() => SiayMissions.Register(Mod);
    }
}
