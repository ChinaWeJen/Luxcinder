#nullable enable
using System;
using Luxcinder.Content.Players;
using Luxcinder.Content.Tiles.Building.DimLightStoneTabletA;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Functions.Features.MemoryExchange;

public enum MemoryRedeemResult : byte
{
    Success,
    UnknownExchange,
    Unavailable,
    AlreadyRedeemed,
    MissingClue,
    InvalidTablet,
}

public static class MemoryExchangeService
{
    public static MemoryRedeemResult TryRedeem(Player player, string exchangeId, int tileX, int tileY)
    {
        if (player == null || !player.active || !MemoryExchangeRegistry.TryGet(exchangeId, out MemoryExchangeDefinition definition))
            return MemoryRedeemResult.UnknownExchange;
        if (!IsValidTabletInteraction(player, tileX, tileY))
            return MemoryRedeemResult.InvalidTablet;
        if (!definition.CanAppearFor(player))
            return MemoryRedeemResult.Unavailable;
        RaniaMemoryPlayer memoryPlayer = player.GetModPlayer<RaniaMemoryPlayer>();
        if (memoryPlayer.HasReconstructed(exchangeId))
            return MemoryRedeemResult.AlreadyRedeemed;
        if (definition.ClueItemTypes.Any(type => !player.HasItem(type)))
            return MemoryRedeemResult.MissingClue;

        if (!memoryPlayer.MarkReconstructed(exchangeId))
            return MemoryRedeemResult.AlreadyRedeemed;

        player.QuickSpawnItem(player.GetSource_GiftOrReward(), definition.FragmentItemType, definition.FragmentItemStack);
        return MemoryRedeemResult.Success;
    }

    public static bool IsValidTabletInteraction(Player player, int tileX, int tileY)
    {
        if (!DimLightStoneTablet.TryGetTopLeft(tileX, tileY, out Point topLeft))
            return false;
        return DimLightStoneTablet.DistanceToBounds(topLeft, player.Center) <= DimLightStoneTablet.InteractionRangePixels;
    }

}
