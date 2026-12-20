using Luxcinder.Content.World.WholeBuildings;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusDarkSeaRuinInteraction : ModSystem
{
    [ThreadStatic] private static Player _checkLocalReach;
    [ThreadStatic] private static BuildingPose _reachPose;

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
        if (player.whoAmI != Main.myPlayer || (item.pick <= 0 && item.hammer <= 0))
        {
            orig(player, item);
            return;
        }

        Point vanilla = new(Player.tileTargetX, Player.tileTargetY);
        var motion = AimAt(Main.MouseWorld, item.hammer > 0, out Point target);
        if (motion == null)
        {
            // A point in the old footprint can be empty after the ruin rotates out of it.
            if (!OwnsTarget(vanilla, item.hammer > 0))
                orig(player, item);
            return;
        }

        Player previousReach = _checkLocalReach;
        BuildingPose previousPose = _reachPose;
        _checkLocalReach = player;
        _reachPose = motion.Pose;
        (Player.tileTargetX, Player.tileTargetY) = (target.X, target.Y);
        try
        {
            orig(player, item);
        }
        finally
        {
            _checkLocalReach = previousReach;
            _reachPose = previousPose;
            (Player.tileTargetX, Player.tileTargetY) = (vanilla.X, vanilla.Y);
        }
    }

    private static bool CheckReach(On_Player.orig_IsTargetTileInItemRange orig, Player player, Item item)
    {
        if (_checkLocalReach != player)
            return orig(player, item);

        Vector2 position = player.position;
        player.Center = _reachPose.ToRest(player.Center);
        try { return orig(player, item); }
        finally { player.position = position; }
    }

    private static void AimInteraction(On_Player.orig_TileInteractionsCheck orig, Player player, int x, int y)
    {
        Vector2 cursor = Main.MouseWorld;
        Point raw = cursor.ToTileCoordinates();
        if (raw.X != x || raw.Y != y || player.whoAmI != Main.myPlayer)
        {
            orig(player, x, y);
            return;
        }

        if (AimAt(cursor, false, out Point target) != null)
            orig(player, target.X, target.Y);
        else if (!OwnsTarget(raw, false))
            orig(player, x, y);
    }

    private static OlympusDarkSeaRuinMotion.Motion AimAt(Vector2 cursor, bool walls, out Point target)
    {
        Point raw = cursor.ToTileCoordinates();
        foreach (var motion in OlympusDarkSeaRuinMotion.Active)
        {
            Rectangle bounds = motion.Body.Bounds;
            bounds.Inflate(4, 5);
            if (bounds.Contains(raw) && TryAim(motion.Body, motion.Pose, cursor, walls, out target))
                return motion;
        }
        target = default;
        return null;
    }

    private static bool OwnsTarget(Point tilePosition, bool walls)
    {
        var motion = OlympusDarkSeaRuinMotion.Near(tilePosition, 0, 0);
        if (motion == null)
            return false;
        WholeBuilding body = motion.Body;
        Tile tile = Main.tile[tilePosition.X, tilePosition.Y];
        return body.OwnsBlock(tilePosition.X, tilePosition.Y, tile) ||
            (walls && body.OwnsWall(tilePosition.X, tilePosition.Y, tile));
    }
}
