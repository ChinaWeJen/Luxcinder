using Luxcinder.Content.World.WholeBuildings;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusCrossingRuinInteraction : ModSystem
{
    [ThreadStatic] private static Player _checkLocalReach;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        On_Player.ItemCheck_UseMiningTools += AimTools;
        On_Player.IsTargetTileInItemRange += CheckReach;
        On_Player.TileInteractionsCheck += AimInteraction;
    }

    public override void Unload()
    {
        if (Main.dedServ)
            return;

        On_Player.ItemCheck_UseMiningTools -= AimTools;
        On_Player.IsTargetTileInItemRange -= CheckReach;
        On_Player.TileInteractionsCheck -= AimInteraction;
    }

    internal static bool TryAim(WholeBuilding body, BuildingPose pose, Vector2 pointer, bool includeWalls, out Point target)
    {
        Vector2 rest = pose.ToRest(pointer);
        target = rest.ToTileCoordinates();
        if (!body.Bounds.Contains(target))
            return false;

        Tile tile = Main.tile[target.X, target.Y];
        if (includeWalls && body.OwnsWall(target.X, target.Y, tile))
            return true;

        Vector2 pixel = rest - target.ToVector2() * 16f;
        return body.OwnsBlock(target.X, target.Y, tile) && ContainsBlockPixel(tile.BlockType, pixel);
    }

    private static bool ContainsBlockPixel(BlockType shape, Vector2 pixel) => shape switch
    {
        BlockType.HalfBlock => pixel.Y >= 8f,
        BlockType.SlopeDownRight => pixel.Y >= pixel.X,
        BlockType.SlopeDownLeft => pixel.Y >= 16f - pixel.X,
        BlockType.SlopeUpRight => pixel.Y <= 16f - pixel.X,
        BlockType.SlopeUpLeft => pixel.Y <= pixel.X,
        _ => true
    };

    private static void AimTools(On_Player.orig_ItemCheck_UseMiningTools orig, Player player, Item item)
    {
        WholeBuilding body = OlympusCrossingRuinMotion.Body;
        if (body == null || player.whoAmI != Main.myPlayer || (item.pick <= 0 && item.hammer <= 0))
        {
            orig(player, item);
            return;
        }

        Point vanilla = new(Player.tileTargetX, Player.tileTargetY);
        if (!TryAim(body, OlympusCrossingRuinMotion.Pose, Main.MouseWorld, item.hammer > 0, out Point target))
        {
            // A point in the old footprint can be empty after the ruin rotates out of it.
            if (!OwnsTarget(body, vanilla, item.hammer > 0))
                orig(player, item);
            return;
        }

        Player previousReach = _checkLocalReach;
        _checkLocalReach = player;
        (Player.tileTargetX, Player.tileTargetY) = (target.X, target.Y);
        try
        {
            orig(player, item);
        }
        finally
        {
            _checkLocalReach = previousReach;
            (Player.tileTargetX, Player.tileTargetY) = (vanilla.X, vanilla.Y);
        }
    }

    private static bool CheckReach(On_Player.orig_IsTargetTileInItemRange orig, Player player, Item item)
    {
        if (_checkLocalReach != player)
            return orig(player, item);

        Vector2 position = player.position;
        player.Center = OlympusCrossingRuinMotion.Pose.ToRest(player.Center);
        try { return orig(player, item); }
        finally { player.position = position; }
    }

    private static void AimInteraction(On_Player.orig_TileInteractionsCheck orig, Player player, int x, int y)
    {
        WholeBuilding body = OlympusCrossingRuinMotion.Body;
        if (body == null || player.whoAmI != Main.myPlayer)
        {
            orig(player, x, y);
            return;
        }

        Vector2 cursor = Main.MouseWorld;
        Point raw = cursor.ToTileCoordinates();
        if (raw.X == x && raw.Y == y && TryAim(body, OlympusCrossingRuinMotion.Pose, cursor, false, out Point target))
            orig(player, target.X, target.Y);
        else if (raw.X != x || raw.Y != y || !OwnsTarget(body, raw, false))
            orig(player, x, y);
    }

    private static bool OwnsTarget(WholeBuilding body, Point tilePosition, bool walls)
    {
        if (!body.Bounds.Contains(tilePosition))
            return false;
        Tile tile = Main.tile[tilePosition.X, tilePosition.Y];
        return body.OwnsBlock(tilePosition.X, tilePosition.Y, tile) ||
            (walls && body.OwnsWall(tilePosition.X, tilePosition.Y, tile));
    }
}
