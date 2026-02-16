#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal static class AncientDeepLightPortalBossBattle
{
    private static int BossType => ModContent.NPCType<Content.NPCs.Bosses.GolemScorpion.GolemScorpion>();

    public static bool CanStart() => !NPC.AnyNPCs(BossType);

    public static bool TryStartAfterRepair(Player player, Point topLeft)
    {
        if (player == null || !player.active)
            return false;

        // 权威：只允许单人/服务器生成 Boss
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return false;

        if (!CanStart())
            return false;

        Vector2 portalCenter = AncientDeepLightPortalShared.GetWorldCenterFromTopLeft(topLeft);
        Vector2 spawnPos = portalCenter + new Vector2(Main.rand.Next(-220, 220), Main.rand.Next(-120, 40));

        int npcIndex = NPC.NewNPC(player.GetSource_FromThis(), (int)spawnPos.X, (int)spawnPos.Y, BossType);
        if (npcIndex >= 0 && npcIndex < Main.maxNPCs && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npcIndex);

        const string msg = "传送门的裂隙在修复的瞬间轰鸣作响——有什么东西被唤醒了。";
        Color color = Color.MediumPurple;
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(msg), color);
        else
            Main.NewText(msg, color);

        return true;
    }
}

