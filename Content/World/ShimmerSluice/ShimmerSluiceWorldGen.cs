using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.ShimmerSluice;

public sealed class ShimmerSluiceWorldGen : ModSystem
{
    private const int SearchRadius = 540;
    // The native Aether reserves a 200-tile square. Meet its existing access tunnel outside that reservation.
    private const int FirstLakeLanding = 103;
    private static readonly int[] ShoreApproaches = [6, 12, 20, 31, 44, 60, 80];
    private static readonly int[] CaveApproaches = [7, 13, 20, 28, 38, 52, 68, 90];

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        ShimmerSluiceLayout? station = null;
        var pass = new PassLegacy("Luxcinder: Shimmer Sluice", (progress, _) =>
        {
            progress.Message = Language.GetTextValue("Mods.Luxcinder.ShimmerSluice.Generating");
            Point lake = new((int)GenVars.shimmerPosition.X, (int)GenVars.shimmerPosition.Y);
            var plan = ShimmerSluicePlan.Read(Mod);
            if (!TryFindSite(plan, lake, out var site))
            {
                Mod.Logger.Info("[ShimmerSluice] No suitable connection to the natural Aether.");
                return;
            }

            site.Build();
            station = site;
        });
        // Reserve the hall alongside the Aether, before buried cabins, crystals and traps claim its footprint.
        int shimmer = tasks.FindIndex(task => task.Name == "Shimmer");
        tasks.Insert(shimmer >= 0 ? shimmer + 1 : tasks.Count, pass);
        var fittings = new PassLegacy("Luxcinder: Shimmer Sluice Fittings", (progress, _) =>
        {
            if (station is not { } site) return;
            ShimmerSluiceDressing.Place(site);
            int chests = ShimmerSluiceLoot.PlaceChests(site);
            Mod.Logger.Info($"[ShimmerSluice] Crescent Wheel Hall: origin={site.Origin}, inward={site.Inward}, inlet={site.Inlet}, outlet={site.Outlet}, chests={chests}/2.");
        });
        tasks.Add(fittings);
        totalWeight += pass.Weight + fittings.Weight;
    }

    private static bool TryFindSite(ShimmerSluicePlan plan, Point lake, out ShimmerSluiceLayout site)
    {
        site = default;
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
            for (int distance = FirstLakeLanding; distance < SearchRadius - (ShimmerSluicePlan.Right - ShimmerSluicePlan.Left); distance++)
            {
                int x = lake.X + distance * outward;
                if (x <= search.Left + 2 || x >= search.Right - 2) continue;
                for (int y = waterline - 82; y <= waterline + 66; y++)
                    if (IsLakeAir(search, lakeAir, x, y) && HasLanding(x, y, -outward))
                        outlets.Add((new(x, y), -outward, distance + 2 * Math.Abs(y - waterline)));
            }
        }
        outlets.Sort((a, b) => a.Rank.CompareTo(b.Rank));

        var entrances = new Dictionary<(int X, int Outward), List<int>>();
        foreach (bool allowEnclosedWater in new[] { false, true })
        {
            var stations = new Dictionary<(Point Origin, int Direction), bool>();
            foreach (var outlet in outlets)
            foreach (int shoreLength in ShoreApproaches)
            {
                int inward = outlet.Inward;
                int originX = outlet.Landing.X - inward * (ShimmerSluicePlan.Right + shoreLength);
                int firstCaveX = originX + inward * (ShimmerSluicePlan.Left - CaveApproaches[0]);
                if (firstCaveX < search.Left + 2 || firstCaveX >= search.Right - 2) continue;
                for (int i = 0; i <= Math.Min(shoreLength - 1, 56) / 3 * 2; i++)
                {
                    int offset = (i % 2 == 0 ? -1 : 1) * ((i + 1) / 2) * 3;
                    Point origin = new(originX, outlet.Landing.Y - ShimmerSluiceLayout.ExitFloor + offset);
                    var shell = new ShimmerSluiceLayout(plan, origin, inward, default, outlet.Landing);
                    if (!stations.TryGetValue((origin, inward), out bool fits))
                    {
                        fits = shell.CanBuild(survey, ShimmerSluicePlan.Left, ShimmerSluicePlan.Right, allowEnclosedWater);
                        stations.Add((origin, inward), fits);
                    }
                    if (!fits || !shell.CanBuild(survey, ShimmerSluicePlan.Right + 1, ShimmerSluicePlan.Right + shoreLength - 1))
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
                            if (!candidate.CanBuild(survey, ShimmerSluicePlan.Left - length + 1, ShimmerSluicePlan.Left - 1)) continue;
                            site = candidate;
                            return true;
                        }
                    }
                }
            }
        }
        return false;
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
