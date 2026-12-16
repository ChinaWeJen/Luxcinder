#nullable enable
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Functions.Features.Blueprints;
using Luxcinder.Functions.Features.Missions.API;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Content.DialogueSystem.RaniaDialogue;
using Luxcinder.Content.Tiles.Building.StoryRuins;
using Luxcinder.Content.World.OlympusRange;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania;

public static class RaniaMissions
{
    public const string ChapterOne = "Rania_Chapter1";
    public const string Help = "Rania_Help";
    public const string Tower = "Rania_Tower";
    public const string Chase = "Rania_ChaseFlash";
    public const string Shimmer = "Rania_Shimmer";
    internal const string CurrentPlayableEndpoint = Shimmer;
}

public sealed class RaniaMissionsSystem : ModSystem
{
    private static string DescribeStandaloneRuin(RuinsSiteId id, Player player)
    {
        if (player == null || OlympusRangeWorldSystem.TryGetRegion(out _, out _))
            return string.Empty;

        if (!RuinsRestorationWorldSystem.TryGetSite(id, out RuinsSiteState site))
            return global::Luxcinder.Configs.LuxcinderWorldGenConfig.Instance.EnableOlympusRange &&
                SubworldLibrary.SubworldSystem.Current == null
                ? Language.GetTextValue("Mods.Luxcinder.OlympusVoyage.RuinsHint")
                : string.Empty;

        RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
        int dx = site.TopLeft.X + info.Width / 2 - (int)(player.Center.X / 16f);
        int dy = site.TopLeft.Y + info.Height - (int)(player.Center.Y / 16f);
        return Language.GetTextValue("Mods.Luxcinder.Rania.Missions.First_Books.StandaloneRuin",
            System.Math.Abs(dx), Language.GetTextValue("Mods.Luxcinder.Rania.Missions.First_Books." + (dx < 0 ? "West" : "East")),
            System.Math.Abs(dy), Language.GetTextValue("Mods.Luxcinder.Rania.Missions.First_Books." + (dy < 0 ? "Up" : "Down")));
    }

    public override void OnModLoad()
    {
        Register(Mod);
        RaniaStoryFlow.RegisterAccessRules();
        global::Luxcinder.Content.MainDialogueSystem.Runtime.DialogueAPI.OnDialogueReachedEnd += OnDialogueReachedEnd;
    }

    public override void Unload()
        => global::Luxcinder.Content.MainDialogueSystem.Runtime.DialogueAPI.OnDialogueReachedEnd -= OnDialogueReachedEnd;

    private static void OnDialogueReachedEnd(global::Luxcinder.Content.MainDialogueSystem.Core.DialogueScript script, NPC npc)
    {
        if (npc?.ModNPC is Rania && script != null)
            RaniaDialogueService.OnDialogueCompleted(script.SourcePath);
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        // 为已经接取任务的旧世界补齐蓝图；新任务由注册表奖励立即解锁。
        if (MissionAPI.IsAccepted(RaniaMissions.Tower) &&
            !BlueprintAPI.IsUnlocked(BlueprintIds.DimLightSanctuary))
        {
            BlueprintAPI.Unlock(BlueprintIds.DimLightSanctuary, announce: false);
        }

        if (MissionAPI.IsAccepted(RaniaMissions.Shimmer) &&
            !BlueprintAPI.IsUnlocked(BlueprintIds.DimLightStoneTablet))
        {
            BlueprintAPI.Unlock(BlueprintIds.DimLightStoneTablet, announce: false);
        }

        if (MissionAPI.IsAccepted(RaniaMissions.Help) &&
            !BlueprintAPI.IsUnlocked(BlueprintIds.RestoredRuins1))
        {
            BlueprintAPI.Unlock(BlueprintIds.RestoredRuins1, announce: false);
        }
    }

    private static void Register(Mod mod)
    {
        if (mod == null)
            return;

        const string npcInternalName = nameof(Rania);
        MissionRegistry.RegisterChapter(
            RaniaMissions.ChapterOne,
            mod.GetLocalization($"{npcInternalName}.Missions.ChapterOne.Title"),
            order: 1);

        MissionRegistry.RegisterMission(RaniaMissions.Help, () => new MissionBuilder()
                .Id(RaniaMissions.Help)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.First_Books.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.First_Books.Description"))
                .Chapter(RaniaMissions.ChapterOne, 1)
                .Condition(new WorldFlagItemTurnInCondition(nameof(LuxcinderWorld.raniaHelpBookEncyclopediaTurnedIn),
                    ModContent.ItemType<EndlessFairytale>(), 1, static player => DescribeStandaloneRuin(RuinsSiteId.AncientRomanGate, player)))
                .Condition(new WorldFlagItemTurnInCondition(nameof(LuxcinderWorld.raniaHelpBookScienceTechTurnedIn),
                    ModContent.ItemType<ReversedPrayer>(), 1, static player => DescribeStandaloneRuin(RuinsSiteId.FateEntrustedStatue, player)))
                .Condition(new WorldFlagItemTurnInCondition(nameof(LuxcinderWorld.raniaHelpBookSurvivalGuideTurnedIn),
                    ModContent.ItemType<StrandedLogbook>(), 1, static player => DescribeStandaloneRuin(RuinsSiteId.SpeechlessSeaRuins, player)))
                .Build(),
            null,
            blueprintsOnAccepted: new[] { BlueprintIds.RestoredRuins1 }
        );

        MissionRegistry.RegisterMission(RaniaMissions.Tower, () => new MissionBuilder()
                .Id(RaniaMissions.Tower)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Tower.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Tower.Description"))
                .Chapter(RaniaMissions.ChapterOne, 2)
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

        MissionRegistry.RegisterMission(RaniaMissions.Chase, () => new MissionBuilder()
                .Id(RaniaMissions.Chase)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Chase.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Chase.Description"))
                .Chapter(RaniaMissions.ChapterOne, 3)
                // 世界邪恶二选一：腐化世界击败梦魇之核，猩红世界击败血肉祭牙。
                .Condition(new WorldEvilWorldFlagCondition(
                    corruptionFlagName: nameof(LuxcinderWorld.downedNightmaresNucleus),
                    crimsonFlagName: nameof(LuxcinderWorld.downedFleshSacrificedFang),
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

        MissionRegistry.RegisterMission(RaniaMissions.Shimmer, () => new MissionBuilder()
                .Id(RaniaMissions.Shimmer)
                .Name(mod.GetLocalization($"{npcInternalName}.Missions.Shimmer.Title"))
                .Description(mod.GetLocalization($"{npcInternalName}.Missions.Shimmer.Description"))
                .Chapter(RaniaMissions.ChapterOne, 4)
                .Condition(new ItemCollectCondition(ModContent.ItemType<Lostancientpendant>(), 1))
                .Condition(new RaniaShimmerPurificationCondition())
                .DistributedTurnIn(false)
                .Build(),
            null,
            blueprintsOnAccepted: new[] { BlueprintIds.DimLightStoneTablet }
        );
    }
}
