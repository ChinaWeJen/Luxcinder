using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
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
    private static readonly List<(Point Position, string Name, Item[] Items)> BuiltChests = new();
    private static readonly List<(Point Position, string Text)> BuiltSigns = new();
    private static readonly List<TileEntity> BuiltTileEntities = new();
    private static bool _hasBuiltSnapshot;

    internal void BuildFinal()
    {
        Point lake = new((int)GenVars.shimmerPosition.X, (int)GenVars.shimmerPosition.Y);
        var plan = ShimmerSluicePlan.Read(Mod);
        BuiltSnapshot.Clear();
        BuiltChests.Clear();
        BuiltSigns.Clear();
        BuiltTileEntities.Clear();
        _hasBuiltSnapshot = false;
        Point? preference = BuildingSitePreference.Read(Mod, "wheel");
        if (TryFindSite(plan, lake, preference, out var native) && TryBuild(native, false, false)) return;

        // Native placement needs a pre-existing clear approach. When the host terrain is too
        // crowded (e.g. a jungle Aether), fall back to an excavated hall still anchored to a
        // real lake-connected outlet so the shimmer entrance is never left disconnected.
        foreach (var site in EnumerateExcavatedSites(plan, lake, preference, relaxed: false))
            if (TryBuild(site, true, false)) return;
        foreach (var site in EnumerateExcavatedSites(plan, lake, preference, relaxed: true))
            if (TryBuild(site, true, true)) return;
        Mod.Logger.Warn("[ShimmerSluice] No safe footprint for the Crescent Wheel Hall.");

        Rectangle[] Areas(ShimmerSluiceLayout site, bool excavate) => site.Footprint()
            .Concat(excavate ? [FinalStructurePlacement.Landing(site.Inlet, -site.Inward), FinalStructurePlacement.Landing(site.Outlet, site.Inward)]
                : Array.Empty<Rectangle>()).ToArray();

        bool TryBuild(ShimmerSluiceLayout site, bool excavate, bool relaxed)
        {
            Rectangle[] areas = Areas(site, excavate);
            if (!FinalStructurePlacement.AreUnreserved(areas, 2, relaxed)) return false;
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

        foreach (Chest chest in Main.chest)
        {
            if (chest is null || !areas.Any(a => a.Contains(chest.x, chest.y)))
                continue;
            Point at = new(chest.x, chest.y);
            if (BuiltChests.Exists(c => c.Position == at))
                continue;
            Item[] items = new Item[chest.item.Length];
            for (int i = 0; i < items.Length; i++)
                items[i] = chest.item[i] is { } item ? (Item)item.Clone() : new Item();
            BuiltChests.Add((at, chest.name ?? string.Empty, items));
        }

        foreach (Sign sign in Main.sign)
        {
            if (sign is null || !areas.Any(a => a.Contains(sign.x, sign.y)))
                continue;
            Point at = new(sign.x, sign.y);
            if (!BuiltSigns.Exists(s => s.Position == at))
                BuiltSigns.Add((at, sign.text ?? string.Empty));
        }

        foreach (var pair in TileEntity.ByPosition)
        {
            if (areas.Any(a => a.Contains(pair.Key.X, pair.Key.Y)) &&
                !BuiltTileEntities.Contains(pair.Value))
                BuiltTileEntities.Add(pair.Value);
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

        foreach (var (position, name, items) in BuiltChests)
        {
            if (Main.chest.Any(c => c is not null && c.x == position.X && c.y == position.Y))
                continue;
            int slot = Array.FindIndex(Main.chest, c => c is null);
            if (slot < 0)
                continue;
            var chest = new Chest { x = position.X, y = position.Y, name = name };
            for (int i = 0; i < items.Length && i < chest.item.Length; i++)
                chest.item[i] = (Item)items[i].Clone();
            Main.chest[slot] = chest;
        }

        foreach (var (position, text) in BuiltSigns)
        {
            if (Main.sign.Any(s => s is not null && s.x == position.X && s.y == position.Y))
                continue;
            int slot = Array.FindIndex(Main.sign, s => s is null);
            if (slot < 0)
                continue;
            Main.sign[slot] = new Sign { x = position.X, y = position.Y, text = text };
        }

        foreach (TileEntity entity in BuiltTileEntities)
        {
            if (!WorldGen.InWorld(entity.Position.X, entity.Position.Y, 1))
                continue;
            if (!TileEntity.ByPosition.ContainsKey(entity.Position))
                TileEntity.ByPosition[entity.Position] = entity;
            if (entity.ID > 0 && !TileEntity.ByID.ContainsKey(entity.ID))
                TileEntity.ByID[entity.ID] = entity;
        }

        _hasBuiltSnapshot = false;
        BuiltSnapshot.Clear();
        BuiltChests.Clear();
        BuiltSigns.Clear();
        BuiltTileEntities.Clear();
    }

    private readonly record struct LakeSurvey(Rectangle Search, bool[,] LakeAir, ShimmerSluiceSurvey Survey,
        List<(Point Landing, int Inward, int Rank)> Outlets, int Waterline);

    private static bool TrySurveyLake(ShimmerSluicePlan plan, Point lake, Point? target, out LakeSurvey data)
    {
        data = default;
        if (!WorldGen.InWorld(lake.X, lake.Y, 2)) return false;
        int waterline = FindWaterline(lake);
        if (waterline < 0)
        {
            if (!TryLocateShimmer(lake, out Point foundLake, out int foundWaterline))
            {
                ModContent.GetInstance<ShimmerSluiceWorldGen>().Mod.Logger.Debug(
                    $"[ShimmerSluice] lake survey failed: no shimmer liquid near ({lake.X},{lake.Y})");
                return false;
            }
            lake = foundLake;
            waterline = foundWaterline;
        }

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

        // 湖岸兜底出口：即使湖面空气连通路径被挡住/找不到，也把两岸所有可站干地作为候选补进来
        // （排名加罚分，湖连通出口仍然优先）。不再找到第一个就停，也不再只扫单侧。
        int shoreAdded = 0;
        foreach (int dir in new[] { -1, 1 })
            for (int distance = FirstLakeLanding; distance <= 360; distance += 2)
            {
                int x = lake.X + distance * dir;
                if (x <= search.Left + 2 || x >= search.Right - 2) continue;
                for (int y = waterline - 60; y <= waterline + 40; y++)
                {
                    if (!HasLanding(x, y, -dir)) continue;
                    var candidate = (new Point(x, y), -dir, 400 + distance + 2 * Math.Abs(y - waterline)
                        + 8 * BuildingSitePreference.Distance(target, x - dir * (plan.Right / 2), y));
                    if (!outlets.Exists(o => o.Inward == candidate.Item2 && Math.Abs(o.Landing.X - x) <= 4 && Math.Abs(o.Landing.Y - y) <= 4))
                    {
                        outlets.Add(candidate);
                        shoreAdded++;
                    }
                    break; // 每列取一个落点即可
                }
            }

        outlets.Sort((a, b) =>
        {
            int compare = a.Rank.CompareTo(b.Rank);
            if (compare != 0) return compare;
            compare = a.Landing.X.CompareTo(b.Landing.X);
            return compare != 0 ? compare : a.Landing.Y.CompareTo(b.Landing.Y);
        });
        ModContent.GetInstance<ShimmerSluiceWorldGen>().Mod.Logger.Debug(
            $"[ShimmerSluice] lake survey lake=({lake.X},{lake.Y}) waterline={waterline} outlets={outlets.Count} shoreAdded={shoreAdded}");
        data = new LakeSurvey(search, lakeAir, survey, outlets, waterline);
        return true;
    }

    private static bool TryLocateShimmer(Point hint, out Point lake, out int waterline)
    {
        lake = hint;
        waterline = -1;
        int best = int.MaxValue;
        for (int dx = -72; dx <= 72; dx++)
            for (int dy = -96; dy <= 96; dy++)
            {
                int x = hint.X + dx, y = hint.Y + dy;
                if (!WorldGen.InWorld(x, y, 2)) continue;
                Tile tile = Main.tile[x, y];
                if (tile.HasTile || tile.LiquidAmount <= 0 || tile.LiquidType != LiquidID.Shimmer) continue;
                int distance = dx * dx + dy * dy;
                if (distance >= best) continue;
                best = distance;
                lake = new Point(x, y);
                waterline = y;
            }
        return waterline >= 0;
    }

    private static IEnumerable<ShimmerSluiceLayout> EnumerateExcavatedSites(ShimmerSluicePlan plan, Point lake, Point? target, bool relaxed)
    {
        if (!TrySurveyLake(plan, lake, target, out var data)) yield break;
        Func<Point, Tile, bool> important = relaxed ? (_, _) => false : null;
        var placement = new FinalStructurePlacement(
            FinalStructurePlacement.Mainland(Math.Max(30, (int)Main.worldSurface + 12)),
            important, null, relaxed);
        int[] gaps = [14, 20, 31, 44, 60, 80, 103, 130, 170, 220];
        int outletsChecked = 0, landingClearFail = 0, landingUnreservedFail = 0;
        int gapClearFail = 0, gapUnreservedFail = 0, yielded = 0;
        foreach (var outlet in data.Outlets)
        {
            outletsChecked++;
            int inward = outlet.Inward;
            int originY = outlet.Landing.Y - ShimmerSluiceLayout.ExitFloor;
            var outletLanding = FinalStructurePlacement.Landing(outlet.Landing, inward);
            if (!placement.Clear(outletLanding)) { landingClearFail++; continue; }
            if (!FinalStructurePlacement.AreUnreserved([outletLanding], 2, relaxed)) { landingUnreservedFail++; continue; }

            foreach (int gap in gaps)
            {
                int originX = outlet.Landing.X - inward * (plan.Right + gap);
                Point origin = new(originX, originY);
                Point inlet = new(originX + inward * (ShimmerSluicePlan.Left - 12), originY + ShimmerSluiceLayout.ApproachFloor);
                var candidate = new ShimmerSluiceLayout(plan, origin, inward, inlet, outlet.Landing);
                var areas = candidate.Footprint()
                    .Concat([FinalStructurePlacement.Landing(candidate.Inlet, -candidate.Inward),
                             FinalStructurePlacement.Landing(candidate.Outlet, candidate.Inward)]).ToArray();
                if (!areas.All(area => placement.Clear(area))) { gapClearFail++; continue; }
                if (!FinalStructurePlacement.AreUnreserved(areas, 2, relaxed)) { gapUnreservedFail++; continue; }
                yielded++;
                yield return candidate;
            }
        }
        ModContent.GetInstance<ShimmerSluiceWorldGen>().Mod.Logger.Debug(
            $"[ShimmerSluice] excavation survey relaxed={relaxed} outlets={outletsChecked} " +
            $"landingClearFail={landingClearFail} landingUnreservedFail={landingUnreservedFail} " +
            $"gapClearFail={gapClearFail} gapUnreservedFail={gapUnreservedFail} yielded={yielded}");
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
