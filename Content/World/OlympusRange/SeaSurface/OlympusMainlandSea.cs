using Luxcinder.Configs;
using Luxcinder.Content.Vehicles.Boats;
using SubworldLibrary;
using Terraria.IO;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusMainlandSea
{
    private const int ApproachTiles = 220;
    private const int TileSize = 16;
    private const int HullHalfWidth = 24;
    private const int DeckMotionClearance = 5;
    internal const float SurfaceTolerance = TileSize;
    private static WorldFileData _projectedCoastWorld;
    private static uint _projectedCoastSample;
    private static float? _projectedCoastWaterline;

    private static bool MainlandEnabled =>
        SubworldSystem.Current == null && LuxcinderWorldGenConfig.Instance.EnableOlympusRange;

    internal static bool IsEastOcean(int tileX) => OlympusMainWorld.Active
        ? tileX >= OlympusMainWorld.SeaStart - 320 && tileX < OlympusMainWorld.SeaStart
        : MainlandEnabled && tileX >= Main.maxTilesX - ApproachTiles;

    internal static float GateX => OlympusMainWorld.Active
        ? OlympusMainWorld.SeaStart * TileSize : OlympusVoyage.EastBoundary - 36 * TileSize;
    internal static bool NearGate(Player player) => IsNearEastOcean(player) &&
        player.Center.X >= GateX - 70 * TileSize;

    internal static bool IsNearEastOcean(Player player) => IsEastOcean((int)(player.Center.X / TileSize)) &&
        player.Center.Y < (Main.worldSurface + 120d) * TileSize;

    internal static bool TryGetRiderWaterline(Player player, out float waterline)
    {
        float expected = player.Bottom.Y + BoatMount.DeckHeightAboveWater;
        int row = (int)(expected / TileSize);
        return TryGetSurface(player.Center.X, row - 1, row + 1, out waterline) &&
            waterline >= expected - SurfaceTolerance && waterline <= player.Bottom.Y + BoatMount.KeelBelowDeck &&
            IsHullAfloat(player, player.Center.X, waterline);
    }

    internal static bool TryGetContactWaterline(Player player, float hullClearance, out float waterline)
    {
        float keel = player.Bottom.Y + hullClearance;
        int top = (int)(player.Top.Y / TileSize);
        int bottom = (int)(keel / TileSize);
        float x = player.Center.X;
        if (!TryGetSurface(x, top, bottom, out waterline) || waterline > keel || !IsHullAfloat(player, x, waterline))
            return false;

        Vector2 rider = new(x, waterline - BoatMount.DeckHeightAboveWater - Player.defaultHeight * .5f);
        return Collision.CanHitLine(player.Center, 1, 1, rider, 1, 1);
    }

    internal static float GetHullClearanceBelow(Player player)
    {
        var probe = new Vector2(player.position.X, player.Bottom.Y - 1f);
        float clearance = 0f;
        // TileCollision tests the destination, so each step must fit within a half tile.
        while (clearance < BoatMount.KeelBelowDeck)
        {
            float step = Math.Min(TileSize * .5f, BoatMount.KeelBelowDeck - clearance);
            float travel = Collision.TileCollision(probe, new Vector2(0f, step), player.width, 1).Y;
            clearance += travel;
            if (travel < step) break;
            probe.Y += travel;
        }
        return clearance;
    }

    internal static bool TryGetGateSurface(Player player, out float waterline)
    {
        int row = (int)((player.GetModPlayer<OlympusVoyagePlayer>().MainlandWaterline ?? player.Bottom.Y) / TileSize);
        return TryGetSurface(GateX, row - 6, row + 6, out waterline);
    }

    internal static bool TryGetProjectedWaterline(out float waterline)
    {
        var world = Main.ActiveWorldFileData;
        uint tick = Main.GameUpdateCount;
        if (!ReferenceEquals(_projectedCoastWorld, world) ||
            tick - _projectedCoastSample >= (_projectedCoastWaterline.HasValue ? 180u : 30u))
        {
            _projectedCoastWorld = world;
            _projectedCoastSample = tick;
            _projectedCoastWaterline = FindOceanWaterline();
        }

        waterline = _projectedCoastWaterline.GetValueOrDefault();
        return _projectedCoastWaterline.HasValue;
    }

    private static float? FindOceanWaterline()
    {
        // Survey the actual coast even when the rider is above the screen's waterline.
        // A second column and the water below it exclude isolated pools along the edge.
        int bottom = Math.Min(Main.maxTilesY - 8, (int)Main.worldSurface + 135);
        for (int offset = 12; offset >= -36; offset -= 12)
        {
            float x = GateX + offset * TileSize;
            if (!TryGetSurface(x, 3, bottom, out float line)) continue;
            int row = (int)(line / TileSize);
            float neighbor = x + 8 * TileSize;
            if (TryGetSurface(neighbor, Math.Max(2, row - 1), row + 1, out float other) &&
                Math.Abs(line - other) <= 8f &&
                IsOpenWater(Main.tile[(int)(x / TileSize), row + 6]) &&
                IsOpenWater(Main.tile[(int)(neighbor / TileSize), row + 6]))
                return line;
        }

        return null;
    }

    internal static bool TryFindReturn(Player player, Vector2 mooring, out Vector2 berth)
    {
        int row = (int)(mooring.Y / TileSize);
        for (int step = 0; step <= 36; step += 2)
        {
            float x = Math.Min(mooring.X, GateX) - (6 + step) * TileSize;
            if (TryGetSurface(x, row - 2, row + 2, out float waterline) && IsHullAfloat(player, x, waterline))
            {
                berth = new Vector2(x, waterline);
                return true;
            }
        }

        berth = default;
        return false;
    }

    internal static bool TryFindShoreBerth(Player player, out Vector2 berth)
    {
        int bottom = Math.Min(Main.maxTilesY - 3, (int)Main.worldSurface + 135);
        for (int offset = 6; offset <= 42; offset += 2)
        {
            float x = GateX - offset * TileSize;
            if (TryGetSurface(x, 3, bottom, out float waterline) && IsHullAfloat(player, x, waterline))
            {
                berth = new Vector2(x, waterline);
                return true;
            }
        }

        berth = default;
        return false;
    }

    internal static Vector2 FindRecoveryBerth(Player player)
    {
        if (TryFindRecoveryCoast(player, (OlympusMainWorld.Active ? OlympusMainWorld.SeaStart : Main.maxTilesX) - 1, -1, out Vector2 berth) ||
            TryFindRecoveryCoast(player, 0, 1, out berth))
            return berth;

        // A dry world uses the same stationary deck pose, anchored in clear air above spawn.
        float spawnX = (Main.spawnTileX + .5f) * TileSize;
        int halfHull = (int)BoatMount.HullHalfWidth;
        for (int row = Main.spawnTileY - 4; row >= 8; row--)
        {
            float deck = row * TileSize;
            Vector2 topLeft = new(spawnX - halfHull, deck - Player.defaultHeight - DeckMotionClearance);
            if (!Collision.SolidCollision(topLeft, halfHull * 2,
                Player.defaultHeight + (int)BoatMount.KeelBelowDeck + DeckMotionClearance * 2))
                return new Vector2(spawnX, deck + BoatMount.DeckHeightAboveWater);
        }

        return new Vector2(spawnX, 8 * TileSize + BoatMount.DeckHeightAboveWater);
    }

    private static bool TryFindRecoveryCoast(Player player, int edge, int inland, out Vector2 berth)
    {
        int bottom = Math.Min(Main.maxTilesY - 3, (int)Main.worldSurface + 135);
        const int surveyLimit = 460;
        for (int probe = 45; probe <= 93; probe += 16)
        {
            float probeX = (edge + inland * probe + .5f) * TileSize;
            if (!TryGetSurface(probeX, 3, bottom, out float surface)) continue;

            int row = (int)(surface / TileSize);
            int shore = probe + 1;
            while (shore < surveyLimit && IsOpenWater(Main.tile[edge + inland * shore, row + 2]))
                shore++;
            if (shore - probe < 42) continue;

            int halfSpan = (int)BoatMount.WalkableDeckHalfWidth / TileSize;
            for (int offset = shore - 1 - halfSpan; offset >= probe; offset--)
            {
                float x = (edge + inland * offset + .5f) * TileSize;
                if (TryGetSurface(x, Math.Max(3, row - 2), Math.Min(bottom, row + 2), out float waterline) &&
                    IsHullAfloat(player, x, waterline))
                {
                    berth = new Vector2(x, waterline);
                    return true;
                }
            }
        }

        berth = default;
        return false;
    }

    internal static bool TryFollowSurface(Player player, float centerX, float previousSurface, out float waterline)
    {
        int previousRow = (int)(previousSurface / TileSize);
        return TryGetSurface(centerX, previousRow - 1, previousRow + 1, out waterline) &&
            Math.Abs(waterline - previousSurface) <= TileSize &&
            IsHullAfloat(player, centerX, waterline);
    }

    internal static float? WakeSurfaceAt(float worldX, float nearbyWaterline)
    {
        int row = (int)(nearbyWaterline / TileSize);
        return TryGetSurface(worldX, row - 1, row + 1, out float waterline) ? waterline : null;
    }

    internal static float? SweptSurfaceAt(float worldX, float from, float to)
    {
        int first = Math.Max(2, (int)(Math.Min(from, to) / TileSize) - 1);
        int last = Math.Min(Main.maxTilesY - 3, (int)(Math.Max(from, to) / TileSize) + 1);
        return first <= last && TryGetSurface(worldX, first, last, out float waterline) ? waterline : null;
    }

    private static bool TryGetSurface(float worldX, int firstRow, int lastRow, out float waterline)
    {
        waterline = 0f;
        int x = (int)(worldX / TileSize);
        if (!WorldGen.InWorld(x, firstRow, 2) || !WorldGen.InWorld(x, lastRow, 2))
            return false;

        for (int y = firstRow; y <= lastRow; y++)
        {
            Tile tile = Main.tile[x, y];
            if (!IsOpenWater(tile) || Main.tile[x, y - 1].LiquidAmount != 0 ||
                (tile.LiquidAmount < 128 && !IsOpenWater(Main.tile[x, y + 1])))
                continue;

            waterline = y * TileSize + (byte.MaxValue - tile.LiquidAmount) * (TileSize / 255f);
            return true;
        }
        return false;
    }

    private static bool IsHullAfloat(Player player, float centerX, float waterline)
    {
        // Check the rider and the center of the hull. The decorated bow and stern overhang the water.
        float deckY = waterline - BoatMount.DeckHeightAboveWater;
        Vector2 rider = new(centerX - player.width * .5f, deckY - Player.defaultHeight - DeckMotionClearance);
        Vector2 hull = new(centerX - HullHalfWidth, waterline - TileSize);
        return !Collision.SolidCollision(rider, player.width, Player.defaultHeight + DeckMotionClearance * 2) &&
            !Collision.SolidCollision(hull, HullHalfWidth * 2, TileSize + (int)BoatMount.Draft);
    }

    internal static bool IsOpenWater(Tile tile) =>
        tile.LiquidType == LiquidID.Water && tile.LiquidAmount > 0 &&
        (!tile.HasUnactuatedTile || !Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]);
}
