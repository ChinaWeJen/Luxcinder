using Luxcinder.Functions.Features.Missions.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Missions.Runtime;

internal static class MissionOperationFeedback
{
    public static void Report(string operation, string id, int player, MissionOperationResult result)
    {
        if (result.Succeeded) return;
        ModContent.GetInstance<Luxcinder>().Logger.Warn(
            $"[Mission] {operation} rejected: mission={id}, player={player}, code={result.Code}, detail={result.Detail}");
        const string key = "Mods.Luxcinder.MissionSystem.OperationRejected";
        if (Main.netMode == NetmodeID.Server && player >= 0 && player < Main.maxPlayers)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(key), Color.Orange, player);
        else if (Main.netMode == NetmodeID.SinglePlayer)
            Main.NewText(Language.GetTextValue(key), Color.Orange);
    }
}
