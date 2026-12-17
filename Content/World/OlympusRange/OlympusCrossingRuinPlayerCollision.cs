using Luxcinder.Content.World.WholeBuildings;
using MonoMod.Cil;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusCrossingRuinPlayerCollision : ModSystem
{
    private delegate bool TileActivity(ref Tile tile);

    [ThreadStatic] private static WholeBuilding _filter;
    [ThreadStatic] private static bool _onlyRuin;

    public override void Load()
    {
        // The same native solver runs in world space and in the ruin's rest frame. Filter its
        // tile predicates instead of changing the world lattice while other hooks read it.
        IL_Collision.TileCollision += FilterTileActivity;
        IL_Collision.SlopeCollision += FilterTileActivity;
        IL_Collision.WalkDownSlope += FilterTileActivity;
        IL_Collision.StepUp += FilterTileActivity;
        IL_Collision.StepDown += FilterTileActivity;
        IL_Collision.SolidCollision_Vector2_int_int += FilterTileActivity;
        IL_Collision.SolidCollision_Vector2_int_int_bool += FilterTileActivity;
        On_Player.Update += UpdatePlayer;
        On_Player.DryCollision += DryCollision;
        On_Player.WaterCollision += WaterCollision;
    }

    public override void Unload()
    {
        IL_Collision.TileCollision -= FilterTileActivity;
        IL_Collision.SlopeCollision -= FilterTileActivity;
        IL_Collision.WalkDownSlope -= FilterTileActivity;
        IL_Collision.StepUp -= FilterTileActivity;
        IL_Collision.StepDown -= FilterTileActivity;
        IL_Collision.SolidCollision_Vector2_int_int -= FilterTileActivity;
        IL_Collision.SolidCollision_Vector2_int_int_bool -= FilterTileActivity;
        On_Player.Update -= UpdatePlayer;
        On_Player.DryCollision -= DryCollision;
        On_Player.WaterCollision -= WaterCollision;
    }

    private static void FilterTileActivity(ILContext il)
    {
        var cursor = new ILCursor(il);
        while (cursor.TryGotoNext(i => i.MatchCall<Tile>("active") || i.MatchCall<Tile>("get_HasTile") ||
                   i.MatchCall<Tile>("nactive") || i.MatchCall<Tile>("get_HasUnactuatedTile")))
        {
            bool requiresActuationCheck = cursor.Next.MatchCall<Tile>("nactive") || cursor.Next.MatchCall<Tile>("get_HasUnactuatedTile");
            cursor.Remove();
            cursor.EmitDelegate<TileActivity>(requiresActuationCheck ? IsUnactuated : IsActive);
        }
    }

    private static bool IsActive(ref Tile tile) => tile.HasTile && AcceptTile(tile);
    private static bool IsUnactuated(ref Tile tile) => tile.HasUnactuatedTile && AcceptTile(tile);

    private static bool AcceptTile(Tile tile)
    {
        if (_filter == null)
            return true;

        // Tile's hash is the index used by Tilemap, whose stride is its allocated height.
        int index = tile.GetHashCode();
        int x = Math.DivRem(index, Main.tile.Height, out int y);
        return _filter.OwnsBlock(x, y, tile) == _onlyRuin;
    }

    private static void UpdatePlayer(On_Player.orig_Update orig, Player player, int index)
    {
        WholeBuilding body = OlympusCrossingRuinMotion.Body;
        if (body == null || player.dead || !NearRuin(body, player))
        {
            orig(player, index);
            return;
        }

        WholeBuilding previousFilter = _filter;
        bool previousMode = _onlyRuin;
        _filter = body;
        _onlyRuin = false;
        try
        {
            CarryRider(player, body, OlympusCrossingRuinMotion.PreviousPose, OlympusCrossingRuinMotion.Pose);
            orig(player, index);
        }
        finally
        {
            _filter = previousFilter;
            _onlyRuin = previousMode;
        }
    }

    private static bool NearRuin(WholeBuilding body, Player player)
    {
        Rectangle area = body.Bounds;
        area.Inflate(5, 6);
        return area.Contains(player.Center.ToTileCoordinates());
    }

    internal static void CarryRider(Player player, WholeBuilding body, BuildingPose previous, BuildingPose current)
    {
        if (player.velocity.Y < 0f || player.gravDir != 1f || player.pulley)
            return;

        Vector2 restFeet = previous.ToRest(player.Bottom) + current.Pivot - previous.Pivot;
        if (body.TrySupport(restFeet, player.width, player.controlDown, out float floor))
        {
            Vector2 feet = current.ToWorld(new Vector2(restFeet.X, floor));
            Vector2 topLeft = feet - new Vector2(player.width * .5f, player.height);
            if (!HitsStaticTerrain(body, topLeft, player.width, player.height))
                player.Bottom = feet;
        }
    }

    private static void DryCollision(On_Player.orig_DryCollision orig, Player player, bool fallThrough, bool ignorePlatforms)
    {
        Vector2 start = player.Bottom;
        Vector2 intent = player.velocity;
        orig(player, fallThrough, ignorePlatforms);
        if (_filter != null && !_onlyRuin)
            ResolveMovement(player, _filter, OlympusCrossingRuinMotion.Pose, start, intent, fallThrough, ignorePlatforms);
    }

    private static void WaterCollision(On_Player.orig_WaterCollision orig, Player player, bool fallThrough, bool ignorePlatforms)
    {
        Vector2 start = player.Bottom;
        Vector2 intent = player.velocity;
        orig(player, fallThrough, ignorePlatforms);
        if (_filter != null && !_onlyRuin)
            ResolveMovement(player, _filter, OlympusCrossingRuinMotion.Pose, start, intent, fallThrough, ignorePlatforms);
    }

    internal static void ResolveMovement(Player player, WholeBuilding body, BuildingPose pose, Vector2 start,
        Vector2 intent, bool fallThrough, bool ignorePlatforms)
    {
        Vector2 offset = new(player.width * .5f, player.height);
        Vector2 startRest = pose.ToRest(start);
        Vector2 movement = player.Bottom - start;
        bool ignoreFloor = ignorePlatforms || fallThrough;
        float floor = 0f;
        bool grounded = player.gravDir == 1f && intent.Y >= 0f &&
            body.TrySupport(startRest, player.width, ignoreFloor, out floor);
        if (grounded)
            startRest.Y = floor;

        // Tangential motion keeps walking aligned with a ramp, even when the rest-frame deck is flat.
        Vector2 desired = grounded
            ? new Vector2(movement.X / MathF.Cos(pose.Angle), Math.Max(movement.Y, .12f))
            : pose.Unrotate(movement);
        Vector2 position = startRest - offset;
        Vector2 initial = position;
        bool wasDown = Collision.down;
        bool wasUp = Collision.up;
        bool hitFloor = false;
        bool hitCeiling = false;
        bool hitSide = false;
        float stepSpeed = player.stepSpeed;
        float stepOffset = 0f;
        WholeBuilding previousFilter = _filter;
        bool previousMode = _onlyRuin;
        _filter = body;
        _onlyRuin = true;
        try
        {
            int steps = Math.Max(1, (int)MathF.Ceiling(desired.Length() / 8f));
            Vector2 delta = desired / steps;
            for (int i = 0; i < steps; i++)
            {
                if ((grounded || hitFloor) && delta.X != 0f)
                {
                    Vector2 stepVelocity = delta;
                    float beforeStep = position.Y;
                    Collision.StepUp(ref position, ref stepVelocity, player.width, player.height,
                        ref stepSpeed, ref stepOffset, (int)player.gravDir, player.controlUp);
                    hitFloor |= position.Y < beforeStep;
                }

                Vector2 solid = Collision.TileCollision(position, delta, player.width, player.height,
                    fallThrough, ignorePlatforms, (int)player.gravDir);
                hitSide |= Math.Abs(solid.X - delta.X) > .015f;
                hitFloor |= delta.Y > 0f && solid.Y < delta.Y - .015f;
                hitCeiling |= delta.Y < 0f && solid.Y > delta.Y + .015f;
                Vector4 slope = Collision.SlopeCollision(position + solid, solid, player.width, player.height, player.gravity, ignoreFloor);
                hitFloor |= slope.Y < position.Y + solid.Y - .015f && delta.Y >= 0f;
                position = new Vector2(slope.X, slope.Y);
            }
        }
        finally
        {
            _filter = previousFilter;
            _onlyRuin = previousMode;
            Collision.down = wasDown;
            Collision.up = wasUp;
        }

        if (!grounded && !hitFloor && !hitCeiling && !hitSide && Vector2.DistanceSquared(position - initial, desired) < .001f)
            return;

        Vector2 feet = pose.ToWorld(position + offset);
        if (HitsStaticTerrain(body, feet - offset, player.width, player.height))
            return;

        player.Bottom = feet;
        if (stepOffset != 0f)
        {
            player.gfxOffY += stepOffset;
            player.stepSpeed = stepSpeed;
        }
        if (hitSide)
            player.velocity.X = 0f;
        if (hitFloor || hitCeiling)
        {
            player.velocity.Y = 0f;
            if (hitFloor)
                player.fallStart = player.fallStart2 = (int)(player.position.Y / 16f);
            Collision.down |= hitFloor;
            Collision.up |= hitCeiling;
        }
    }

    private static bool HitsStaticTerrain(WholeBuilding body, Vector2 position, int width, int height)
    {
        WholeBuilding previousFilter = _filter;
        bool previousMode = _onlyRuin;
        _filter = body;
        _onlyRuin = false;
        try { return Collision.SolidCollision(position, width, height); }
        finally
        {
            _filter = previousFilter;
            _onlyRuin = previousMode;
        }
    }
}
