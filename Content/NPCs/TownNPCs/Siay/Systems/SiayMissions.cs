#nullable enable
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Functions.Features.Blueprints;
using Luxcinder.Functions.Features.Missions.API;
using Luxcinder.Functions.Features.Missions.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.TownNPCs.Siay;

public static class SiayMissions
{
    public const string ChapterOne = "Siay_Chapter1";
    public const string Help = "Siay_Help";
    public const string Tower = "Siay_Tower";
    public const string Chase = "Siay_ChaseFlash";
    public const string Shimmer = "Siay_Shimmer";
}

public sealed class SiayMissionsSystem : ModSystem
{
    public override void OnModLoad() => Register(Mod);

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        // 为已经接取任务的旧世界补齐蓝图；新任务由注册表奖励立即解锁。
        if (MissionAPI.IsAccepted(SiayMissions.Tower) &&
            !BlueprintAPI.IsUnlocked(BlueprintIds.DimLightSanctuary))
        {
            BlueprintAPI.Unlock(BlueprintIds.DimLightSanctuary, announce: false);
        }

        if (MissionAPI.IsAccepted(SiayMissions.Shimmer) &&
            !BlueprintAPI.IsUnlocked(BlueprintIds.DimLightStoneTablet))
        {
            BlueprintAPI.Unlock(BlueprintIds.DimLightStoneTablet, announce: false);
        }
    }

    private static void Register(Mod mod)
    {
        if (mod == null)
            return;

        const string npcInternalName = nameof(Siay);
        MissionRegistry.RegisterChapter(
            SiayMissions.ChapterOne,
            mod.GetLocalization($"{npcInternalName}.Missions.ChapterOne.Title"),
            order: 1);

        MissionRegistry.RegisterMission(SiayMissions.Help, () => new MissionBuilder()
                .Id(SiayMissions.Help)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.First_Books.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.First_Books.Description"))
                .Chapter(SiayMissions.ChapterOne, 1)
                .Condition(new WorldFlagItemTurnInCondition(nameof(LuxcinderWorld.siayHelpBookEncyclopediaTurnedIn), ModContent.ItemType<AuthorlessLogbook>(), 1))
                .Condition(new WorldFlagItemTurnInCondition(nameof(LuxcinderWorld.siayHelpBookScienceTechTurnedIn), ModContent.ItemType<ReversedPrayer>(), 1))
                .Condition(new WorldFlagItemTurnInCondition(nameof(LuxcinderWorld.siayHelpBookSurvivalGuideTurnedIn), ModContent.ItemType<UnfinishedFairyTale>(), 1))
                .Build(),
            null
        );

        MissionRegistry.RegisterMission(SiayMissions.Tower, () => new MissionBuilder()
                .Id(SiayMissions.Tower)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Tower.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Tower.Description"))
                .Chapter(SiayMissions.ChapterOne, 2)
                .Condition(new WorldFlagCondition(
                    nameof(LuxcinderWorld.dimLightSanctuaryPlaced),
                    mod.GetLocalization($"{npcInternalName}.Missions.Tower.Condition").Key))
                .Build(),
            player =>
            {
                if (player == null)
                    return;

                // 阶段 3：发放冰匕首（多人模式由服务器发放）
                player.QuickSpawnItem(player.GetSource_GiftOrReward(), ModContent.ItemType<IceDagger>(), 1);
            },
            blueprintsOnAccepted: new[] { BlueprintIds.DimLightSanctuary }
        );

        MissionRegistry.RegisterMission(SiayMissions.Chase, () => new MissionBuilder()
                .Id(SiayMissions.Chase)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Chase.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Chase.Description"))
                .Chapter(SiayMissions.ChapterOne, 3)
                // 世界邪恶二选一：腐化世界击败梦魇之核，猩红世界击败血肉祭牙。
                .Condition(new WorldEvilWorldFlagCondition(
                    corruptionFlagName: nameof(LuxcinderWorld.downedNightmaresNucleus),
                    crimsonFlagName: nameof(LuxcinderWorld.downedNightmaresNucleus),
                    descriptionKey: mod.GetLocalization($"{npcInternalName}.Missions.Chase.Condition").Key))
                .Build(),
            player =>
            {
                if (player == null)
                    return;

                // 阶段 4：发放强效恢复药剂（多人模式由服务器发放）
                player.QuickSpawnItem(player.GetSource_GiftOrReward(), ItemID.GreaterHealingPotion, 2);
            }
        );

        MissionRegistry.RegisterMission(SiayMissions.Shimmer, () => new MissionBuilder()
                .Id(SiayMissions.Shimmer)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Shimmer.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Shimmer.Description"))
                .Chapter(SiayMissions.ChapterOne, 4)
                .Condition(new ItemCollectCondition(ModContent.ItemType<Lostancientpendant>(), 1))
                .Condition(new SiayShimmerPurificationCondition(ModContent.ItemType<Lostancientpendant>()))
                .DistributedTurnIn(false)
                .Build(),
            null,
            blueprintsOnAccepted: new[] { BlueprintIds.DimLightStoneTablet }
        );
    }
}
