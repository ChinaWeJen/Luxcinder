#nullable enable
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Content.NPCs.TownNPCs.Siay;
using Luxcinder.Functions.Features.Missions.API;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Vanilla;

public sealed class GuideDialogueGlobalNPC : GlobalNPC
{
    private const string LonelyCourageKey = "Mods.Luxcinder.VanillaGuide.Chat.LonelyCourage";
    private const string SylviaWritingKey = "Mods.Luxcinder.VanillaGuide.Chat.SylviaWriting";
    private const string SylviaGrantedKey = "Mods.Luxcinder.VanillaGuide.Chat.SylviaGranted";
    private const string SylviaReminderKey = "Mods.Luxcinder.VanillaGuide.Chat.SylviaReminder";

    private const float InteractionRange = 500f;

    public override void GetChat(NPC npc, ref string chat)
    {
        if (npc.type == NPCID.Guide && Main.rand.NextBool(8))
            chat = Language.GetTextValue(LonelyCourageKey);
    }

    public override bool PreChatButtonClicked(NPC npc, bool firstButton)
    {
        if (!firstButton || !CanDiscussSylvia(npc))
            return true;

        if (LuxcinderWorld.sylviaGuideHandbookIssued || LuxcinderWorld.siayHelpBookSurvivalGuideTurnedIn)
        {
            Main.npcChatText = Language.GetTextValue(SylviaReminderKey);
            return false;
        }

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            Main.npcChatText = Language.GetTextValue(SylviaWritingKey);
            LuxNet.RequestGuideHandbook(ModContent.GetInstance<Luxcinder>(), npc.whoAmI);
            return false;
        }

        GuideHandbookIssueResult result = TryIssueHandbook(Main.LocalPlayer, npc);
        ApplyIssueResult(npc.whoAmI, result);
        return false;
    }

    internal static GuideHandbookIssueResult TryIssueHandbook(Player player, NPC guide)
    {
        if (player == null || !player.active || guide == null || !guide.active || guide.type != NPCID.Guide)
            return GuideHandbookIssueResult.Unavailable;

        if (Vector2.DistanceSquared(player.Center, guide.Center) > InteractionRange * InteractionRange)
            return GuideHandbookIssueResult.Unavailable;

        if (!MissionAPI.IsAccepted(SiayMissions.Help) || MissionAPI.IsCompleted(SiayMissions.Help))
            return GuideHandbookIssueResult.Unavailable;

        if (LuxcinderWorld.sylviaGuideHandbookIssued || LuxcinderWorld.siayHelpBookSurvivalGuideTurnedIn)
            return GuideHandbookIssueResult.AlreadyIssued;

        int handbookType = ModContent.ItemType<SurvivalGuide>();
        bool alreadyOwned = player.HasItem(handbookType);
        if (!alreadyOwned)
            player.QuickSpawnItem(player.GetSource_GiftOrReward(), handbookType, 1);

        LuxcinderWorld.sylviaGuideHandbookIssued = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);

        return alreadyOwned
            ? GuideHandbookIssueResult.AlreadyOwned
            : GuideHandbookIssueResult.Granted;
    }

    internal static void ApplyIssueResult(int guideWhoAmI, GuideHandbookIssueResult result)
    {
        if (guideWhoAmI < 0 || guideWhoAmI >= Main.maxNPCs || Main.LocalPlayer.talkNPC != guideWhoAmI)
            return;

        Main.npcChatText = result switch
        {
            GuideHandbookIssueResult.Granted or GuideHandbookIssueResult.AlreadyOwned =>
                Language.GetTextValue(SylviaGrantedKey),
            _ => Language.GetTextValue(SylviaReminderKey),
        };
    }

    private static bool CanDiscussSylvia(NPC npc)
    {
        return npc != null
            && npc.active
            && npc.type == NPCID.Guide
            && MissionAPI.IsAccepted(SiayMissions.Help)
            && !MissionAPI.IsCompleted(SiayMissions.Help);
    }
}

internal enum GuideHandbookIssueResult : byte
{
    Granted,
    AlreadyOwned,
    AlreadyIssued,
    Unavailable,
}
