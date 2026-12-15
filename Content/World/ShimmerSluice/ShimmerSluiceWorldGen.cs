using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using Luxcinder.Content.World.FangCrimson;

namespace Luxcinder.Content.World.ShimmerSluice;

public sealed class ShimmerSluiceWorldGen : ModSystem
{
    private const int SearchRadius = 540;
    // The native Aether reserves a 200-tile square. Meet its existing access tunnel outside that reservation.
    private const int FirstLakeLanding = 103;
    private static readonly int[] ShoreApproaches = [6, 12, 20, 31, 44, 60, 80];
    private static readonly int[] CaveApproaches = [7, 13, 20, 28, 38, 52, 68, 90];
    private static readonly List<(Point Position, FangArenaTileSnapshot Tile)> BuiltSnapshot = new();
    private static bool _hasBuiltSnapshot;

    internal void BuildFinal()
    {
        Point lake = new((int)GenVars.shimmerPosition.X, (int)GenVars.shimmerPosition.Y);
        var plan = ShimmerSluicePlan.Read(Mod);
        BuiltSnapshot.Clear();
        _hasBuiltSnapshot = false;
        Point? preference = BuildingSitePreference.Read(Mod, "wheel");
        if (TryFindSite(plan, lake, preference, out var native) && TryBuild(native, false)) return;

        // Native placement needs a pre-existing clear approach. When the host terrain is too
        // crowded (e.g. a jungle Aether), fall back to an excavated hall still anchored to a
        // real lake-connected outlet so the shimmer entrance is never left disconnected.
        foreach (var site in EnumerateExcavatedSites(plan, lake, preference))
            if (TryBuild(site, true)) return;
        Mod.Logger.Warn("[ShimmerSluice] No safe footprint for the Crescent Wheel Hall.");

        Rectangle[] Areas(ShimmerSluiceLayout site, bool excavate) => site.Footprint()
            .Concat(excavate ? [FinalStructurePlacement.Landing(site.Inlet, -site.Inward), FinalStructurePlacement.Landing(site.Outlet, site.Inward)]
                : Array.Empty<Rectangle>()).ToArray();

        bool TryBuild(ShimmerSluiceLayout site, bool excavate)
        {
            Rectangle[] areas = Areas(site, excavate);
            if (!FinalStructurePlacement.AreUnreserved(areas, 2)) return false;
            int chests = 0;
            if (!FinalStructurePlacement.TryBuild(Mod, "ShimmerSluice", areas, () =>
            {
                if (excavate)
                {
                    FinalStructurePlacement.OpenLanding(FinalStructurePlacement.Landing(site.Inlet, -site.Inward), TileID.StoneSlab);
                    FinalStructurePlacement.OpenLanding(FinalStructurePlacement.Landing(site.Outlet, site.Inward), TileID.StoneSlab);
                }
                site.Build();
                ShimmerSluiceDressing.Place(site);
                chests = ShimmerSluiceLoot.PlaceChests(site);
            })) return false;
            foreach (Rectangle area in areas) GenVars.structures.AddProtectedStructure(area, 2);
            CaptureBuiltBlocks(areas);
            Mod.Logger.Info($"[ShimmerSluice] Crescent Wheel Hall: origin={site.Origin}, inward={site.Inward}, inlet={site.Inlet}, outlet={site.Outlet}, chests={chests}/2, excavated={excavate}.");
            return true;
        }
    }

    private static void CaptureBuiltBlocks(Rectangle[] areas)
    {
        BuiltSnapshot.Clear();
        var seen = new HashSet<Point>();
        foreach (Rectangle area in areas)
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++)
                {
                    if (!WorldGen.InWorld(x, y, 1)) continue;
                    var point = new Point(x, y);
                    if (!seen.Add(point)) continue;
                    BuiltSnapshot.Add((point, new FangArenaTileSnapshot(Main.tile[x, y])));
                }
        _hasBuiltSnapshot = BuiltSnapshot.Count > 0;
    }

    // Run after every worldgen structure so no later builder or framing pass can leave parts
    // of the Crescent Wheel Hall overwritten ("topped") or missing.
    internal static void RestoreBuiltBlocks()
    {
        if (!_hasBuiltSnapshot) return;
        foreach (var (position, snapshot) in BuiltSnapshot)
            if (WorldGen.InWorld(position.X, position.Y, 1))
                snapshot.Restore(Main.tile[position]);
        _hasBuiltSnapshot = false;
        BuiltSnapshot.Clear();
    }

    private readonly record struct LakeSurvey(Rectangle Search, bool[,] LakeAir, ShimmerSluiceSurvey Survey,
        List<(Point Landing, int Inward, int Rank)> Outlets, int Waterline);

    private static bool TrySurveyLake(ShimmerSluicePlan plan, Point lake, Point? target, out LakeSurvey data)
    {
        data = default;
        if (!WorldGen.InWorld(lake.X, lake.Y, 110)) return false;
        int waterline = FindWaterline(lake);
        if (waterline < 0) return false;

        int left = Math.Max(35, lake.X - SearchRadius), top = Math.Max(35, waterline - 170);
        Rectangle search = new(left, top, Math.Min(Main.maxTilesX - 35, lake.X + SearchRadius) - left,
            Math.Min((int)Main.UnderworldLayer - 2, waterline + 145) - top);
        if (search.Height <= 0) return false;
        var lakeAir = FindConnectedAir(search, lake.X, waterline);
        var survey = new ShimmerSluiceSurvey(search);
        var outlets = new List<(Point Landing, int Inward, int Rank)>();
        int ocean = lake.X < Main.maxTilesX / 2 ? -1 : 1;
        foreach (int outward in new[] { -ocean, ocean })
        {
            for (int distance = FirstLakeLanding; distance < SearchRadius - (plan.Right - ShimmerSluicePlan.Left); distance++)
            {
                int x = lake.X + distance * outward;
                if (x <= search.Left + 2 || x >= search.Right - 2) continue;
                for (int y = waterline - 82; y <= waterline + 66; y++)
                    if (IsLakeAir(search, lakeAir, x, y) && HasLanding(x, y, -outward))
                        outlets.Add((new(x, y), -outward, distance + 2 * Math.Abs(y - waterline) + 8 * BuildingSitePreference.Distance(target, x + outward * (plan.Right / 2), y)));
            }
        }
        outlets.Sort((a, b) => a.Rank.CompareTo(b.Rank));
        if (outlets.Count == 0)
        {
            // 湖面空气没能连到任何可站点（例如 Aether 被地形包住）：直接在湖岸找一块干地当出水口，
            // 避免整座 Crescent Wheel Hall 因为“找不到出口”而完全缺席。
            for (int dir = -1; dir <= 1 && outlets.Count == 0; dir += 2)
            {
                for (int distance = FirstLakeLanding; distance <= 320 && outlets.Count == 0; distance += 2)
                {
                    int x = lake.X + distance * dir;
                    if (x <= search.Left + 2 || x >= search.Right - 2) continue;
                    for (int y = waterline - 60; y <= waterline + 40; y++)
                    {
                        if (!HasLanding(x, y, -dir)) continue;
                        outlets.Add((new Point(x, y), -dir, distance + 2 * Math.Abs(y - waterline)));
                        break;
                    }
                }
            }
            ModContent.GetInstance<ShimmerSluiceWorldGen>().Mod.Logger.Debug(
                $"[ShimmerSluice] lake survey fallback outlets={outlets.Count} lake=({lake.X},{lake.Y}) waterline={waterline}");
        }
        data = new LakeSurvey(search, lakeAir, survey, outlets, waterline);
        return true;
    }

    private static IEnumerable<ShimmerSluiceLayout> EnumerateExcavatedSites(ShimmerSluicePlan plan, Point lake, Point? target)
    {
        if (!TrySurveyLake(plan, lake, target, out var data)) yield break;
        var placement = new FinalStructurePlacement(FinalStructurePlacement.Mainland(Math.Max(30, (int)Main.worldSurface + 12)));
        int[] gaps = [14, 20, 31, 44, 60, 80, 103, 130];
        foreach (var outlet in data.Outlets)
        {
            int inward = outlet.Inward;
            int originY = outlet.Landing.Y - ShimmerSluiceLayout.ExitFloor;
            var outletLanding = FinalStructurePlacement.Landing(outlet.Landing, inward);
            if (!placement.Clear(outletLanding) || !FinalStructurePlacement.AreUnreserved([outletLanding], 2)) continue;

            foreach (int gap in gaps)
            {
                int originX = outlet.Landing.X - inward * (plan.Right + gap);
                Point origin = new(originX, originY);
                Point inlet = new(originX + inward * (ShimmerSluicePlan.Left - 12), originY + ShimmerSluiceLayout.ApproachFloor);
                var candidate = new ShimmerSluiceLayout(plan, origin, inward, inlet, outlet.Landing);
                var areas = candidate.Footprint()
                    .Concat([FinalStructurePlacement.Landing(candidate.Inlet, -candidate.Inward),
                             FinalStructurePlacement.Landing(candidate.Outlet, candidate.Inward)]).ToArray();
                if (!areas.All(area => placement.Clear(area))) continue;
                if (!FinalStructurePlacement.AreUnreserved(areas, 2)) continue;
                yield return candidate;
            }
        }
    }

    private static bool TryFindSite(ShimmerSluicePlan plan, Point lake, Point? target, out ShimmerSluiceLayout site)
    {
        site = default;
        if (!TrySurveyLake(plan, lake, target, out var data)) return false;
        Rectangle search = data.Search;
        bool[,] lakeAir = data.LakeAir;
        ShimmerSluiceSurvey survey = data.Survey;
        var outlets = data.Outlets;
        int waterline = data.Waterline;

        var entrances = new Dictionary<(int X, int Outward), List<int>>();
        foreach (bool allowEnclosedWater in new[] { false, true })
        {
            var stations = new Dictionary<(Point Origin, int Direction), bool>();
            foreach (var outlet in outlets)
            foreach (int shoreLength in ShoreApproaches)
            {
                int inward = outlet.Inward;
                int originX = outlet.Landing.X - inward * (plan.Right + shoreLength);
                int firstCaveX = originX + inward * (ShimmerSluicePlan.Left - CaveApproaches[0]);
                if (firstCaveX < search.Left + 2 || firstCaveX >= search.Right - 2) continue;
                for (int i = 0; i <= Math.Min(shoreLength - 1, 56) / 3 * 2; i++)
                {
                    int offset = (i % 2 == 0 ? -1 : 1) * ((i + 1) / 2) * 3;
                    Point origin = new(originX, outlet.Landing.Y - ShimmerSluiceLayout.ExitFloor + offset);
                    var shell = new ShimmerSluiceLayout(plan, origin, inward, default, outlet.Landing);
                    if (!stations.TryGetValue((origin, inward), out bool fits))
                    {
                        fits = shell.CanBuild(survey, ShimmerSluicePlan.Left, plan.Right, allowEnclosedWater);
                        stations.Add((origin, inward), fits);
                    }
                    if (!fits || !shell.CanBuild(survey, plan.Right + 1, plan.Right + shoreLength))
                        continue;
                    foreach (int length in CaveApproaches)
                    {
                        int x = origin.X + inward * (ShimmerSluicePlan.Left - length);
                        if (x < search.Left + 3 || x >= search.Right - 3) continue;
                        if (!entrances.TryGetValue((x, -inward), out var floors))
                        {
                            floors = new List<int>();
                            for (int y = search.Top + 6; y < search.Bottom - 2; y++)
                                if (HasLanding(x, y, -inward)) floors.Add(y);
                            // Prefer a cave branch the player cannot already follow directly to the lake.
                            floors.Sort((a, b) => IsLakeAir(search, lakeAir, x, a).CompareTo(IsLakeAir(search, lakeAir, x, b)));
                            entrances.Add((x, -inward), floors);
                        }
                        foreach (int floor in floors)
                        {
                            if (Math.Abs(floor - (origin.Y + ShimmerSluiceLayout.ApproachFloor)) >= length) continue;
                            var candidate = shell with { Inlet = new(x, floor) };
                            if (!candidate.CanBuild(survey, ShimmerSluicePlan.Left - length, ShimmerSluicePlan.Left - 1)) continue;
                            site = candidate;
                            return true;
                        }
                    }
                }
            }
        }
        // A straight ramp can intersect lava even when the hall and both cave mouths are dry.
        return TryRoutedSite(plan, lake, waterline, search, survey, outlets, target, out site);
    }

    private static bool TryRoutedSite(ShimmerSluicePlan plan, Point lake, int waterline, Rectangle search,
        ShimmerSluiceSurvey survey, List<(Point Landing, int Inward, int Rank)> outlets, Point? target, out ShimmerSluiceLayout site)
    {
        site = default;
        int bestScore = int.MaxValue;
        foreach (int inward in new[] { 1, -1 })
        {
            if (!outlets.Exists(o => o.Inward == inward)) continue;
            int left = inward > 0 ? search.Left : lake.X + FirstLakeLanding;
            int right = inward > 0 ? lake.X - FirstLakeLanding + 1 : search.Right;
            var area = new Rectangle(left, search.Top, right - left, search.Height);
            if (area.Width <= plan.Right - ShimmerSluicePlan.Left + 2) continue;

            var shore = new ShimmerSluicePassages(area, inward);
            foreach (var outlet in outlets)
                if (outlet.Inward == inward) shore.AddLanding(outlet.Landing);
            shore.Survey(survey);

            var cave = new ShimmerSluicePassages(area, -inward);
            for (int x = left; x < right; x++)
            for (int y = area.Top + 6; y < area.Bottom - 2; y++)
                if (HasLanding(x, y, -inward)) cave.AddLanding(new(x, y));
            cave.Survey(survey);

            int width = plan.Right - ShimmerSluicePlan.Left;
            for (int distance = FirstLakeLanding; distance < SearchRadius - width; distance++)
            {
                int shoreX = lake.X - inward * distance, caveX = shoreX - inward * width;
                if (Math.Min(shoreX, caveX) <= left || Math.Max(shoreX, caveX) >= right - 1) continue;
                for (int originY = area.Top - ShimmerSluicePlan.Top; originY < area.Bottom - plan.Bottom; originY++)
                {
                    Point shoreDoor = new(shoreX, originY + ShimmerSluiceLayout.ExitFloor);
                    Point caveDoor = new(caveX, originY + ShimmerSluiceLayout.ApproachFloor);
                    int shoreLength = shore.LengthFrom(shoreDoor), caveLength = cave.LengthFrom(caveDoor);
                    if (shoreLength == 0 || caveLength == 0) continue;
                    int score = distance + Math.Abs(shoreDoor.Y - waterline) + shoreLength + caveLength + 8 * BuildingSitePreference.Distance(target, (shoreX + caveX) / 2, originY + plan.Bottom / 2);
                    if (score >= bestScore) continue;
                    Point origin = new(shoreX - inward * plan.Right, originY);
                    var shell = new ShimmerSluiceLayout(plan, origin, inward, default, default);
                    if (!shell.CanBuild(survey, ShimmerSluicePlan.Left, plan.Right) &&
                        !shell.CanBuild(survey, ShimmerSluicePlan.Left, plan.Right, allowEnclosedWater: true)) continue;

                    var caveFloors = cave.Trace(caveDoor, caveLength);
                    var shoreFloors = shore.Trace(shoreDoor, shoreLength);
                    var candidate = shell with {
                        Inlet = new(caveX - inward * caveLength, caveFloors[^1]), CaveFloors = caveFloors,
                        Outlet = new(shoreX + inward * shoreLength, shoreFloors[^1]), ShoreFloors = shoreFloors
                    };
                    if (!candidate.CanBuild(survey, ShimmerSluicePlan.Left - caveLength, ShimmerSluicePlan.Left - caveLength) ||
                        !candidate.CanBuild(survey, plan.Right + shoreLength, plan.Right + shoreLength)) continue;
                    site = candidate;
                    bestScore = score;
                }
            }
        }
        return bestScore != int.MaxValue;
    }

    private static int FindWaterline(Point lake)
    {
        for (int y = lake.Y - 20; y <= lake.Y + 20; y++)
        {
            Tile tile = Main.tile[lake.X, y];
            if (!tile.HasTile && tile.LiquidAmount > 0 && tile.LiquidType == LiquidID.Shimmer)
                return y;
        }
        return -1;
    }

    private static bool[,] FindConnectedAir(Rectangle search, int centerX, int waterline)
    {
        bool[,] seen = new bool[search.Width, search.Height];
        Queue<Point> queue = new();
        for (int x = centerX - 15; x <= centerX + 15; x++)
        {
            Tile below = Main.tile[x, waterline];
            if (below.LiquidAmount > 0 && below.LiquidType == LiquidID.Shimmer)
                Visit(x, waterline);
        }
        while (queue.TryDequeue(out Point point))
        {
            Visit(point.X + 1, point.Y);
            Visit(point.X - 1, point.Y);
            Visit(point.X, point.Y - 1);
            Visit(point.X, point.Y + 1);
        }
        return seen;

        void Visit(int x, int floor)
        {
            if (!search.Contains(x, floor) || seen[x - search.Left, floor - search.Top])
                return;
            for (int dx = 0; dx < 2; dx++)
                for (int dy = 1; dy <= 3; dy++)
                    if (!IsDryAir(x + dx, floor - dy))
                        return;

            seen[x - search.Left, floor - search.Top] = true;
            queue.Enqueue(new Point(x, floor));
        }
    }

    private static bool IsLakeAir(Rectangle search, bool[,] lakeAir, int x, int floor)
        => search.Contains(x, floor) &&
           (lakeAir[x - search.Left, floor - search.Top] ||
            x > search.Left && lakeAir[x - search.Left - 1, floor - search.Top]);

    private static bool HasLanding(int x, int floor, int intoCave)
    {
        if (!WorldGen.InWorld(x, floor, 55))
            return false;
        if (!WorldGen.SolidTile(x, floor) && !WorldGen.SolidTile(x, floor + 1) && !WorldGen.SolidTile(x, floor + 2))
            return false;

        for (int dx = 0; dx < 3; dx++)
        {
            int column = x + dx * intoCave;
            for (int dy = 1; dy <= 3; dy++)
                if (!IsDryAir(column, floor - dy))
                    return false;
        }
        return true;
    }

    private static bool IsDryAir(int x, int y)
    {
        Tile tile = Main.tile[x, y];
        return tile.LiquidAmount == 0 && (!tile.HasTile || !Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]);
    }
}
