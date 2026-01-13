#nullable enable
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Functions.MissionSystem.Core;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Siay;

public static class SiayMissions
{
    public const string Help = "Siay_Help";
    public const string Tower = "Siay_Tower";
    public const string Chase = "Siay_ChaseFlash";
    public const string Shimmer = "Siay_Shimmer";
}

public sealed class SiayMissionsSystem : ModSystem
{
    public override void OnModLoad() => Register(Mod);

    private static void Register(Mod mod)
    {
        if (mod == null)
            return;

        const string npcInternalName = nameof(Siay);

        MissionRegistry.RegisterMission(SiayMissions.Help, () => new MissionBuilder()
                .Id(SiayMissions.Help)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.First_Books.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.First_Books.Description"))
                .Condition(new ItemCollectCondition(ModContent.ItemType<Encyclopedia>(), 1))
                .Condition(new ItemCollectCondition(ModContent.ItemType<ScienceTechnologyANDInnovation>(), 1))
                .Condition(new ItemCollectCondition(ModContent.ItemType<SurvivalGuide>(), 1))
                .Build(),
            null
        );

        MissionRegistry.RegisterMission(SiayMissions.Tower, () => new MissionBuilder()
                .Id(SiayMissions.Tower)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Tower.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Tower.Description"))
                .Condition(new WorldFlagCondition("deepLightTowerPlaced", $"{npcInternalName}.Missions.Tower.Condition"))
                .Build(),
            null
        );

        MissionRegistry.RegisterMission(SiayMissions.Chase, () => new MissionBuilder()
                .Id(SiayMissions.Chase)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Chase.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Chase.Description"))
                .Condition(new WorldFlagCondition("downedNightmareCore", $"{npcInternalName}.Missions.Chase.Condition"))
                .Build(),
            null
        );

        MissionRegistry.RegisterMission(SiayMissions.Shimmer, () => new MissionBuilder()
                .Id(SiayMissions.Shimmer)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Shimmer.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Shimmer.Description"))
                .Condition(new BiomeCondition("Shimmer"))
                .Build(),
            null
        );
    }
}

