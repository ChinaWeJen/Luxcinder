#nullable enable
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Functions.MissionSystem.Core;
using Terraria;
using Terraria.ID;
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
                .Condition(new WorldFlagItemTurnInCondition(nameof(LuxcinderWorld.siayHelpBookEncyclopediaTurnedIn), ModContent.ItemType<Encyclopedia>(), 1))
                .Condition(new WorldFlagItemTurnInCondition(nameof(LuxcinderWorld.siayHelpBookScienceTechTurnedIn), ModContent.ItemType<ScienceTechnologyANDInnovation>(), 1))
                .Condition(new WorldFlagItemTurnInCondition(nameof(LuxcinderWorld.siayHelpBookSurvivalGuideTurnedIn), ModContent.ItemType<SurvivalGuide>(), 1))
                .Build(),
            null
        );

        MissionRegistry.RegisterMission(SiayMissions.Tower, () => new MissionBuilder()
                .Id(SiayMissions.Tower)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Tower.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Tower.Description"))
                .Condition(new WorldFlagCondition(
                    nameof(LuxcinderWorld.dimLightSanctuaryPlaced),
                    mod.GetLocalization($"{npcInternalName}.Missions.Tower.Condition").Key))
                .Build(),
            player =>
            {
                if (player == null)
                    return;

                // 阶段 3 对话里原本通过脚本 give_item 发放；多人模式下改为“任务奖励”统一由服务器发放。
                player.QuickSpawnItem(player.GetSource_GiftOrReward(), ModContent.ItemType<IceDagger>(), 1);
            }
        );

        MissionRegistry.RegisterMission(SiayMissions.Chase, () => new MissionBuilder()
                .Id(SiayMissions.Chase)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Chase.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Chase.Description"))
                // 世界邪恶类型二选一：
                // - 腐化世界：击败 梦魇核心（NightmareCore）
                // - 猩红世界：击败 血肉祭牙（FleshSacrificedFang）
                .Condition(new WorldEvilWorldFlagCondition(
                    corruptionFlagName: nameof(LuxcinderWorld.downedNightmareCore),
                    crimsonFlagName: nameof(LuxcinderWorld.downedFleshSacrificedFang),
                    descriptionKey: mod.GetLocalization($"{npcInternalName}.Missions.Chase.Condition").Key))
                .Build(),
            player =>
            {
                if (player == null)
                    return;

                // 阶段 4 对话：递给玩家恢复药剂（多人模式下由服务器发放）
                player.QuickSpawnItem(player.GetSource_GiftOrReward(), ItemID.GreaterHealingPotion, 2);
            }
        );

        MissionRegistry.RegisterMission(SiayMissions.Shimmer, () => new MissionBuilder()
                .Id(SiayMissions.Shimmer)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Shimmer.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Shimmer.Description"))
                .Condition(new BiomeCondition("Shimmer"))
                .Build(),
            player =>
            {
                if (player == null)
                    return;

                // 阶段 5 对话“归还吊坠”：这里收口为“真正交付任务物品”，避免联机客户端脚本改背包导致不同步。
                player.ConsumeItem(ModContent.ItemType<Lostancientpendant>());
            }
        );
    }
}

