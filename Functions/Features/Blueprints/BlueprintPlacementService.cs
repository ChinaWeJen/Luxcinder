using System;
using Microsoft.Xna.Framework;
using Luxcinder.Content.Tiles.Block;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Luxcinder.Functions.Features.Blueprints;

internal static class BlueprintPlacementService
{
    internal const int SearchRangeTiles = 50;

    public static bool TryFindFoundationPlacement(
        BlueprintDefinition definition,
        Player player,
        out Point topLeft,
        out Point placeOrigin,
        out bool blocked)
    {
        topLeft = default;
        placeOrigin = default;
        blocked = true;

        if (definition == null || player == null || !player.active)
            return false;

        int width = definition.WidthTiles;
        int height = definition.HeightTiles;
        int playerTileX = (int)(player.Center.X / 16f);
        int playerTileY = (int)(player.Center.Y / 16f);
        int foundationType = ModContent.TileType<BlueprintFoundation1>();

        int minX = Math.Max(0, playerTileX - SearchRangeTiles);
        int maxX = Math.Min(Main.maxTilesX - width, playerTileX + SearchRangeTiles);
        int minY = Math.Max(0, playerTileY - SearchRangeTiles);
        int maxY = Math.Min(Main.maxTilesY - 1, playerTileY + SearchRangeTiles);

        bool found = false;
        float bestDistanceSquared = float.MaxValue;
        int bestStartX = 0;
        int bestY = 0;
        float maxDistanceSquared = SearchRangeTiles * SearchRangeTiles;

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (!IsFoundationRow(foundationType, x, y, width))
                    continue;

                float centerX = x + (width - 1) * 0.5f;
                float dx = centerX - playerTileX;
                float dy = y - playerTileY;
                float distanceSquared = dx * dx + dy * dy;
                if (distanceSquared > maxDistanceSquared || distanceSquared >= bestDistanceSquared)
                    continue;

                bestDistanceSquared = distanceSquared;
                bestStartX = x;
                bestY = y;
                found = true;
            }
        }

        if (!found)
            return false;

        int topY = bestY - height;
        if (topY < 0 || bestStartX + width > Main.maxTilesX || topY + height > Main.maxTilesY)
            return false;

        topLeft = new Point(bestStartX, topY);
        blocked = IsAreaBlocked(topLeft.X, topLeft.Y, width, height);
        placeOrigin = GetPlaceOrigin(definition, topLeft);
        return true;
    }

    public static bool TryBuild(Player player, string blueprintId)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return false;
        if (player == null || !player.active)
            return false;
        if (!BlueprintAPI.IsUnlocked(blueprintId))
            return false;
        if (!BlueprintRegistry.TryGet(blueprintId, out BlueprintDefinition definition))
            return false;
        if (!definition.EvaluateBuild(player).CanExecute)
            return false;

        return definition.BuildAction.TryExecute(definition, player);
    }

    internal static bool TryPlaceOnFoundation(BlueprintDefinition definition, Player player)
    {
        if (!TryFindFoundationPlacement(definition, player, out Point topLeft, out Point origin, out bool blocked) || blocked)
            return false;
        if (!WorldGen.PlaceObject(origin.X, origin.Y, definition.TileType))
            return false;

        StrangeConstructionAnimationSystem.Register(definition, topLeft);
        definition.NotifyBuilt(origin);
        int size = Math.Max(definition.WidthTiles, definition.HeightTiles);
        WorldGen.SquareTileFrame(origin.X, origin.Y, true);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, origin.X, origin.Y, size);

        return true;
    }

    private static bool IsFoundationRow(int tileType, int startX, int y, int width)
    {
        for (int i = 0; i < width; i++)
        {
            Tile tile = Main.tile[startX + i, y];
            if (tile == null || !tile.HasTile || tile.TileType != tileType)
                return false;
        }

        return true;
    }

    private static bool IsAreaBlocked(int left, int top, int width, int height)
    {
        for (int x = left; x < left + width; x++)
        {
            for (int y = top; y < top + height; y++)
            {
                if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                    return true;

                Tile tile = Main.tile[x, y];
                if (tile != null && tile.HasTile)
                    return true;
            }
        }

        return false;
    }

    private static Point GetPlaceOrigin(BlueprintDefinition definition, Point topLeft)
    {
        int originX = definition.WidthTiles / 2;
        int originY = definition.HeightTiles - 1;
        TileObjectData data = TileObjectData.GetTileData(definition.TileType, 0);
        if (data != null)
        {
            originX = data.Origin.X;
            originY = data.Origin.Y;
        }

        return new Point(topLeft.X + originX, topLeft.Y + originY);
    }
}
