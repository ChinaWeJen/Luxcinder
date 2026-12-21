using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Content.World.WholeBuildings;
using MonoMod.Cil;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusDarkSeaRuinPlayerCollision : ModSystem
{
    private delegate bool TileActivity(ref Tile tile);
    private const float FloorNormal = .53f;
    private const float SupportReach = 1.25f;
    private const int DismountLift = 3 * 16;
    private static readonly BuildingPose WorldPose = new(Vector2.Zero, Vector2.Zero, 0f);

    [ThreadStatic] private static OlympusVoyagePlayer _voyage;

    public override void Load()
    {
        // Keep native terrain checks for player movement, but remove the unposed copies of moving tiles.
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
        On_Player.HoneyCollision += HoneyCollision;
        On_Player.ShimmerCollision += ShimmerCollision;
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
        On_Player.HoneyCollision -= HoneyCollision;
        On_Player.ShimmerCollision -= ShimmerCollision;
    }

    private static void FilterTileActivity(ILContext il)
    {
        var cursor = new ILCursor(il);
        while (cursor.TryGotoNext(i => i.MatchCall<Tile>("active") || i.MatchCall<Tile>("get_HasTile") ||
                   i.MatchCall<Tile>("nactive") || i.MatchCall<Tile>("get_HasUnactuatedTile")))
        {
            bool actuated = cursor.Next.MatchCall<Tile>("nactive") || cursor.Next.MatchCall<Tile>("get_HasUnactuatedTile");
            cursor.Remove();
            cursor.EmitDelegate<TileActivity>(actuated ? IsUnactuated : IsActive);
        }
    }

    private static bool IsActive(ref Tile tile) => tile.HasTile && AcceptTile(tile);
    private static bool IsUnactuated(ref Tile tile) => tile.HasUnactuatedTile && AcceptTile(tile);

    private static bool AcceptTile(Tile tile)
    {
        if (_voyage == null)
            return true;

        // Tile's hash is the index used by Tilemap, whose stride is its allocated height.
        int x = Math.DivRem(tile.GetHashCode(), Main.tile.Height, out int y);
        return !IsMovingTile(x, y, tile);
    }

    internal static bool IsMovingTile(int x, int y, Tile tile)
    {
        foreach (var motion in OlympusDarkSeaRuinMotion.Active)
            if (motion.Body.OwnsBlock(x, y, tile))
                return true;
        return false;
    }

    private static void UpdatePlayer(On_Player.orig_Update orig, Player player, int index)
    {
        if (player.dead || OlympusDarkSeaRuinMotion.Active.Count == 0)
        {
            orig(player, index);
            return;
        }

        var previous = _voyage;
        _voyage = player.GetModPlayer<OlympusVoyagePlayer>();
        try
        {
            if (!_voyage.AtHelm)
            {
                FollowRuins(player);
            }
            orig(player, index);
        }
        finally { _voyage = previous; }
    }

    private static void FollowRuins(Player player)
    {
        foreach (var motion in OlympusDarkSeaRuinMotion.Active)
        {
            BuildingPose start = motion.Previous.Rebase(motion.Pose.Pivot);
            if (NearMotion(player, motion.Body, start, motion.Pose) &&
                TryFollowPose(player, motion.Body, start, motion.Pose, out Vector2 center))
                player.Center = center;
        }
    }

    internal static bool CanAdvance(WholeBuilding body, BuildingPose start, BuildingPose end, int playerCount)
    {
        for (int i = 0; i < playerCount; i++)
        {
            Player player = Main.player[i];
            if (!player.active || player.dead || !NearMotion(player, body, start, end) ||
                player.GetModPlayer<OlympusVoyagePlayer>().AtHelm)
                continue;

            if (!TryFollowPose(player, body, start, end, out _))
                return false;
        }
        return true;
    }

    private static bool NearMotion(Player player, WholeBuilding body, BuildingPose start, BuildingPose end)
    {
        Vector2 radius = HalfSize(player) + new Vector2(8f);
        Rectangle bounds = body.Bounds;
        return Near(start.ToRest(player.Center)) || Near(end.ToRest(player.Center));

        bool Near(Vector2 center) => center.X + radius.X > bounds.Left * 16f &&
            center.X - radius.X < bounds.Right * 16f && center.Y + radius.Y > bounds.Top * 16f &&
            center.Y - radius.Y < bounds.Bottom * 16f;
    }

    internal static bool TryFollowPose(Player player, WholeBuilding body, BuildingPose start, BuildingPose end, out Vector2 center)
    {
        center = player.Center;
        Vector2 half = HalfSize(player);
        bool platforms = !player.controlDown && !player.pulley && player.gravDir > 0f;
        Vector2 down = new(0f, player.gravDir);
        bool clearOfTerrain = !BuildingCollision.Overlaps(null, WorldPose, center, half, out _, IsMovingTile);
        if (!Separate(body, start, ref center, half))
            return false;

        bool supported = !player.pulley && Vector2.Dot(player.velocity, down) >= 0f &&
            BuildingCollision.Sweep(body, start, center, half, down * SupportReach, platforms, out var support) &&
            Vector2.Dot(support.Normal, down) < -FloorNormal;

        // Bound the distance traveled by the most distant hull corner, including angular motion.
        Vector2 extent = new(body.Bounds.Width * 16f, body.Bounds.Height * 16f);
        float travel = Vector2.Distance(start.Offset, end.Offset) + extent.Length() *
            MathF.Abs(MathHelper.WrapAngle(end.Angle - start.Angle));
        int steps = Math.Clamp((int)MathF.Ceiling(travel / 2f), 1, 64);
        BuildingPose previous = start;
        for (int i = 1; i <= steps; i++)
        {
            BuildingPose next = start.Interpolate(end, i / (float)steps);
            Vector2 surface = next.ToWorld(previous.ToRest(center)) - center;
            Vector2 relative = supported ? Vector2.Zero : -surface;
            Vector2 corrected = Slide(center, half, relative, platforms, body, previous, out _);
            Vector2 movement = surface + corrected;
            Vector2 allowed = Slide(center, half, movement, platforms, null, WorldPose, out _, skip: body);
            center += allowed;
            if (!Separate(body, next, ref center, half))
                return false;
            if (clearOfTerrain && BuildingCollision.Overlaps(null, WorldPose, center, half, out _, IsMovingTile))
                return false;
            previous = next;
        }
        return true;
    }

    private static bool Separate(WholeBuilding body, BuildingPose pose, ref Vector2 center, Vector2 half)
    {
        for (int i = 0; i < 6; i++)
        {
            if (!BuildingCollision.Overlaps(body, pose, center, half, out Vector2 push))
                return true;

            // Recovery stays on the contact side and sweeps against neighboring terrain.
            Vector2 allowed = Slide(center, half, push, false, null, WorldPose, out _, skip: body);
            if (Vector2.Dot(allowed, push) < BuildingCollision.Skin * BuildingCollision.Skin)
                return false;
            center += allowed;
        }
        return !BuildingCollision.Overlaps(body, pose, center, half, out _);
    }

    internal static bool TryFindDismountFeet(Player player, out Vector2 feet, out bool ontoRuin)
    {
        feet = player.Bottom;
        ontoRuin = false;
        if (OlympusDarkSeaRuinMotion.Active.Count == 0)
            return true;

        Vector2 half = new Vector2(player.width, Player.defaultHeight) * .5f;
        bool embedded = RiderContact(feet, player.width, Player.defaultHeight) != null;
        bool clearingHull = embedded;

        // A boat can stop inside a hull or just below a one-way deck. Keep the rider at the same X.
        const int liftStep = 2;
        Vector2 drop = new(0f, liftStep + BuildingCollision.Skin);
        Vector2 offset = new(half.X, Player.defaultHeight);
        for (int lift = 0; lift <= DismountLift; lift += liftStep)
        {
            Vector2 candidate = feet - new Vector2(0f, lift);
            if (HitsStaticTerrain(candidate - offset, player.width, Player.defaultHeight))
                break;
            if (RiderContact(candidate, player.width, Player.defaultHeight) != null)
            {
                if (clearingHull) continue;
                break;
            }
            clearingHull = false;
            if (!SweepScene(candidate - new Vector2(0f, half.Y), half, drop, true, out var floor, terrain: false) ||
                floor.Normal.Y >= -FloorNormal)
                continue;

            Vector2 landing = candidate + drop * floor.Time - new Vector2(0f, BuildingCollision.Skin);
            if (HitsTerrainAtFeet(landing, player.width, Player.defaultHeight))
                continue;

            feet = landing;
            ontoRuin = true;
            return true;
        }
        return !embedded;
    }

    internal static float FindParkedBoatX(float x, int riderWidth, float? waterline)
    {
        Vector2 deck = new(x, OlympusVoyageBoat.DeckWorldY(x, waterline: waterline));
        var motion = RiderContact(deck, riderWidth, Player.defaultHeight);
        if (motion == null)
            return x;

        // Helm movement can pass through a ruin. Leave an embedded boat in the nearest clear berth.
        int deckWidth = (int)(BoatMount.WalkableDeckHalfWidth * 2f) + riderWidth;
        int reach = motion.Body.Bounds.Width * 16 + deckWidth;
        for (int distance = 16; distance <= reach; distance += 16)
        {
            if (HasBerth(x - distance)) return x - distance;
            if (HasBerth(x + distance)) return x + distance;
        }
        return x;

        bool HasBerth(float candidate)
        {
            if (!OlympusDarkSea.At(candidate)) return false;
            Vector2 feet = new(candidate, OlympusVoyageBoat.DeckWorldY(candidate, waterline: waterline));
            return !HitsTerrainAtFeet(feet, deckWidth, Player.defaultHeight);
        }
    }

    internal static bool HitsTerrainAtFeet(Vector2 feet, int width, int height)
    {
        Vector2 topLeft = feet - new Vector2(width * .5f, height);
        if (HitsStaticTerrain(topLeft, width, height))
            return true;
        return RiderContact(feet, width, height) != null;
    }

    private static OlympusDarkSeaRuinMotion.Motion RiderContact(Vector2 feet, int width, int height)
    {
        Vector2 half = new Vector2(width, height) * .5f;
        Vector2 center = feet - new Vector2(0f, half.Y);
        foreach (var motion in OlympusDarkSeaRuinMotion.Active)
            if (BuildingCollision.Overlaps(motion.Body, motion.Pose, center, half, out _))
                return motion;
        return null;
    }

    private static Vector2 HalfSize(Player player) => new Vector2(player.width, player.height) * .5f;

    private static void DryCollision(On_Player.orig_DryCollision orig, Player player, bool fallThrough, bool ignorePlatforms)
    {
        Vector2 start = player.Center;
        orig(player, fallThrough, ignorePlatforms);
        ResolveMovement(player, start, fallThrough || ignorePlatforms);
    }

    private static void WaterCollision(On_Player.orig_WaterCollision orig, Player player, bool fallThrough, bool ignorePlatforms)
    {
        Vector2 start = player.Center;
        orig(player, fallThrough, ignorePlatforms);
        ResolveMovement(player, start, fallThrough || ignorePlatforms);
    }

    private static void HoneyCollision(On_Player.orig_HoneyCollision orig, Player player, bool fallThrough, bool ignorePlatforms)
    {
        Vector2 start = player.Center;
        orig(player, fallThrough, ignorePlatforms);
        ResolveMovement(player, start, fallThrough || ignorePlatforms);
    }

    private static void ShimmerCollision(On_Player.orig_ShimmerCollision orig, Player player,
        bool fallThrough, bool ignorePlatforms, bool noCollision)
    {
        Vector2 start = player.Center;
        orig(player, fallThrough, ignorePlatforms, noCollision);
        if (!noCollision)
            ResolveMovement(player, start, fallThrough || ignorePlatforms);
    }

    internal static void ResolveMovement(Player player, Vector2 start, bool ignorePlatforms)
    {
        if (_voyage == null || _voyage.AtHelm)
            return;

        Vector2 desired = player.Center - start;
        Vector2 half = HalfSize(player);
        Vector2 down = new(0f, player.gravDir);
        bool platforms = !ignorePlatforms && player.gravDir > 0f;
        foreach (var motion in OlympusDarkSeaRuinMotion.Active)
        {
            if (!BuildingCollision.Overlaps(motion.Body, motion.Pose, start, half, out _))
                continue;
            Vector2 clear = start;
            if (!Separate(motion.Body, motion.Pose, ref clear, half))
            {
                player.Center = start;
                return;
            }
            start = clear;
            player.Center = start + desired;
        }
        BuildingCollision.Hit floor = default;
        bool supported = Vector2.Dot(desired, down) >= 0f &&
            SweepScene(start, half, down * SupportReach, platforms, out floor, terrain: false) &&
            Vector2.Dot(floor.Normal, down) < -FloorNormal;

        if (!supported && !SweepScene(start, half, desired, platforms, out _, terrain: false))
            return;

        Vector2 advance = desired;
        if (supported && MathF.Abs(desired.X) > .001f)
        {
            // Walk parallel to the supporting face while keeping gravity toward the deck.
            advance.Y = -floor.Normal.X * desired.X / floor.Normal.Y + down.Y * Math.Max(.12f, MathF.Abs(desired.Y));
        }

        Vector2 resolved = Slide(start, half, advance, platforms, null, WorldPose, out Contacts contacts, down: down);
        if (supported && contacts.Side && MathF.Abs(desired.X) > .001f &&
            TryStep(start, half, desired.X, platforms, down, out Vector2 step) &&
            Math.Abs(step.X) > Math.Abs(resolved.X) + BuildingCollision.Skin)
        {
            resolved = step;
            contacts = new Contacts(true, false, false);
        }

        // Follow small drops at seams or on a rotated floor without snapping across a ledge.
        if (supported && !contacts.Floor && SweepScene(start + resolved, half, down * 2f, platforms, out var landing) &&
            Vector2.Dot(landing.Normal, down) < -FloorNormal)
        {
            resolved += down * Math.Max(0f, landing.Time * 2f - BuildingCollision.Skin);
            contacts = contacts with { Floor = true };
        }

        player.Center = start + resolved;
        if (contacts.Side && MathF.Abs(resolved.X) < MathF.Abs(desired.X) - BuildingCollision.Skin)
            player.velocity.X = 0f;
        if (contacts.Floor || contacts.Ceiling)
        {
            player.velocity.Y = 0f;
            if (contacts.Floor)
                player.fallStart = player.fallStart2 = (int)(player.position.Y / 16f);
            Collision.down |= player.gravDir > 0f ? contacts.Floor : contacts.Ceiling;
            Collision.up |= player.gravDir > 0f ? contacts.Ceiling : contacts.Floor;
        }
    }

    private static bool TryStep(Vector2 center, Vector2 half, float dx, bool platforms, Vector2 down, out Vector2 step)
    {
        step = Vector2.Zero;
        Vector2 up = -down * 17f;
        Vector2 across = new(dx, 0f);
        if (SweepScene(center, half, up, false, out _) || SweepScene(center + up, half, across, platforms, out _))
            return false;

        Vector2 drop = down * 18.5f;
        if (!SweepScene(center + up + across, half, drop, platforms, out var landing) ||
            Vector2.Dot(landing.Normal, down) >= -FloorNormal)
            return false;
        step = up + across + drop * landing.Time - down * BuildingCollision.Skin;
        return true;
    }

    private readonly record struct Contacts(bool Floor, bool Ceiling, bool Side);

    private static Vector2 Slide(Vector2 center, Vector2 half, Vector2 delta, bool platforms, WholeBuilding only,
        BuildingPose pose, out Contacts contacts, WholeBuilding skip = null, Vector2 down = default)
    {
        contacts = default;
        Vector2 traveled = Vector2.Zero;
        for (int i = 0; i < 5 && delta.LengthSquared() > .000001f; i++)
        {
            BuildingCollision.Hit hit;
            bool contact = only != null
                ? BuildingCollision.Sweep(only, pose, center + traveled, half, delta, platforms, out hit)
                : SweepScene(center + traveled, half, delta, platforms, out hit, skip);
            if (!contact)
                return traveled + delta;

            float vertical = Vector2.Dot(hit.Normal, down);
            contacts = new Contacts(contacts.Floor || vertical < -FloorNormal,
                contacts.Ceiling || vertical > FloorNormal, contacts.Side || MathF.Abs(vertical) <= FloorNormal);
            float into = Vector2.Dot(delta, hit.Normal);
            float time = Math.Max(0f, hit.Time - BuildingCollision.Skin / Math.Max(-into, .001f));
            traveled += delta * time;
            delta *= 1f - time;
            delta -= hit.Normal * Math.Min(0f, Vector2.Dot(delta, hit.Normal));
        }
        return traveled;
    }

    internal static bool SweepScene(Vector2 center, Vector2 half, Vector2 delta, bool platforms,
        out BuildingCollision.Hit hit, WholeBuilding skip = null, bool terrain = true)
    {
        hit = new BuildingCollision.Hit(float.PositiveInfinity, Vector2.Zero);
        if (terrain && BuildingCollision.Sweep(null, WorldPose, center, half, delta, platforms, out var contact, IsMovingTile))
            hit = contact;
        foreach (var motion in OlympusDarkSeaRuinMotion.Active)
            if (motion.Body != skip && BuildingCollision.Sweep(motion.Body, motion.Pose, center, half, delta, platforms, out contact) &&
                contact.Time < hit.Time)
                hit = contact;
        return float.IsFinite(hit.Time);
    }

    internal static bool HitsStaticTerrain(Vector2 position, int width, int height)
    {
        if (OlympusDarkSeaRuinMotion.Active.Count == 0)
            return Collision.SolidCollision(position, width, height);
        Vector2 half = new Vector2(width, height) * .5f;
        return BuildingCollision.Overlaps(null, WorldPose, position + half, half, out _, IsMovingTile);
    }
}
