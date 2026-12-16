using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.SnowfieldRefuge;

public sealed class SnowfieldRefugeWorldGen : ModSystem
{
    internal void BuildFinal()
    {
        var plans = ThirdThresholdPlan.Read(Mod);
        Point? preference = BuildingSitePreference.Read(Mod, "snow");
        var survey = new Survey();
        var native = survey.FindSite(plans, preference);
        if (native != null)
        {
            if (TryBuild(native, false)) return;
            Mod.Logger.Warn("[SnowfieldRefuge] Native site was rejected at build time; falling back.");
        }
        else
        {
            Mod.Logger.Warn($"[SnowfieldRefuge] Native snow survey failed; falling back to snow-anchored excavation. {survey.Summary}");
        }

        ThirdThresholdRoom[] At(Point origin) => plans.Select((plan, index) =>
        {
            Point door = origin + plan.Landing;
            int edge = plan.Outward < 0 ? plan.Bounds.Left : plan.Bounds.Right;
            Point mouth = new(origin.X + edge + 8 * plan.Outward, door.Y);
            return new ThirdThresholdRoom(plan, origin, new(door, mouth, index == 0));
        }).ToArray();
        Rectangle[] Areas(IEnumerable<ThirdThresholdRoom> rooms, bool excavate) => rooms.SelectMany(room =>
            room.Plan.Footprint.Select(room.World).Append(room.Approach.Bounds)
                .Concat(excavate ? [FinalStructurePlacement.Landing(room.Approach.Mouth, room.Plan.Outward)] : Array.Empty<Rectangle>())).ToArray();

        var pieces = Areas(At(Point.Zero), true).Select(area => { area.Inflate(2, 2); return area; }).ToArray();
        var footprint = pieces.Aggregate(Rectangle.Union);
        var fallback = new FinalStructurePlacement(FinalStructurePlacement.Mainland(20));
        Point baseTarget = preference ?? new(Main.maxTilesX / 3, (int)Main.worldSurface - plans[0].Landing.Y);
        int? snowX = preference is null ? FindSnowTargetX(baseTarget.X) : null;
        Point target = preference is not null
            ? baseTarget
            : snowX is int sx ? new(sx, baseTarget.Y) : baseTarget;
        int? SurfaceFor(int x)
        {
            int col = x + plans[0].Bounds.Left - 8;
            int? surfaceY = preference is null
                ? SnowSurfaceAt(col)
                : FinalStructurePlacement.SurfaceAt(col);
            return surfaceY is int y ? y - plans[0].Landing.Y : null;
        }
        bool FootprintInSnow(Point origin)
        {
            if (preference is not null) return true;
            Rectangle hall = plans[0].Bounds;
            int left = origin.X + hall.Left, right = origin.X + hall.Right;
            int total = 0, snow = 0;
            for (int x = left; x < right; x += 4)
            {
                total++;
                if (SnowSurfaceAt(x) is not null) snow++;
            }
            return total > 0 && snow * 4 >= total; // 至少 25% 的入口范围列落在雪/冰表面
        }

        foreach (Point origin in fallback.Find(pieces, target, SurfaceFor).Distinct().Take(24))
            if (FootprintInSnow(origin) && TryBuild(At(origin), true)) return;

        if (snowX is null && preference is null)
            Mod.Logger.Warn("[SnowfieldRefuge] No snow surface column found; falling back to general site.");
        foreach (Point origin in fallback.Find(footprint, target).Concat(fallback.Find(pieces, target)).Distinct().Take(16))
            if (TryBuild(At(origin), true)) return;
        Mod.Logger.Warn($"[SnowfieldRefuge] No safe footprint for the Third Threshold. {survey.Summary}.");

        bool TryBuild(IReadOnlyList<ThirdThresholdRoom> site, bool excavate)
        {
            var areas = Areas(site, excavate);
            if (!FinalStructurePlacement.AreUnreserved(areas, 2)) return false;
            var containers = new List<Chest>();
            int platform = new Item(ItemID.FrozenPlatform).placeStyle;
            if (!FinalStructurePlacement.TryBuild(Mod, "SnowfieldRefuge", areas, () =>
            {
                foreach (var room in site)
                {
                    if (excavate) FinalStructurePlacement.OpenLanding(FinalStructurePlacement.Landing(room.Approach.Mouth,
                        room.Plan.Outward), TileID.IceBlock, room.Approach.Surface);
                    room.Build(platform);
                    room.Furnish(Mod, containers);
                }
            })) return false;
            foreach (Chest chest in containers) ModContent.GetInstance<SnowfieldRefugeStorage>().Register(chest);
            foreach (var room in site)
            {
                room.Reserve();
                if (excavate) GenVars.structures.AddProtectedStructure(FinalStructurePlacement.Landing(room.Approach.Mouth, room.Plan.Outward), 2);
                Mod.Logger.Info($"[SnowfieldRefuge] {room.Plan.Name} origin={room.Origin} door={room.Approach.Door} mouth={room.Approach.Mouth}, excavated={excavate}.");
            }
            return true;
        }
    }

    /// <summary>仅当该列地表第一块实心是雪/冰时返回其 y，用于回退时把建筑锚定在雪地群系内。</summary>
    private static int? SnowSurfaceAt(int x)
    {
        if (x <= 100 || x >= Main.maxTilesX - 100) return null;
        int low = Math.Max(18, (int)GenVars.worldSurfaceLow - 110);
        int high = Math.Min(Main.maxTilesY - 250,
            (int)Math.Max(Main.worldSurface, GenVars.worldSurfaceHigh) + 35);
        for (int y = low; y <= high; y++)
        {
            Tile t = Main.tile[x, y];
            if (!t.HasTile || !Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType]) continue;
            return t.TileType is TileID.SnowBlock or TileID.IceBlock or TileID.BreakableIce or TileID.Slush ? y : null;
        }
        return null;
    }

    private static int? FindSnowTargetX(int preferredX)
    {
        int bestX = -1;
        int bestDistance = int.MaxValue;
        for (int x = 116; x < Main.maxTilesX - 116; x += 2)
        {
            if (SnowSurfaceAt(x) is null) continue;
            int distance = Math.Abs(x - preferredX);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            bestX = x;
        }
        return bestX >= 0 ? bestX : null;
    }

    private sealed class Survey
    {
        private readonly bool[] natural = new bool[TileLoader.TileCount];
        private readonly bool[] anyTile = new bool[TileLoader.TileCount];
        private readonly Dictionary<(int X, int Floor, int Out), bool> passages = [];
        private readonly int[] fitted = new int[5];
        private int candidatesTried;
        private readonly Dictionary<string, int> rejected = [];
        internal string Summary => $"snow entrances={candidatesTried}, successive pieces={string.Join("/", fitted)}, conflicts={string.Join(", ", rejected)}";

        private bool Reject(string cause)
        {
            rejected.TryGetValue(cause, out int count);
            rejected[cause] = count + 1;
            return false;
        }

        internal Survey()
        {
            Array.Fill(anyTile, true);
            for (int type = 0; type < TileID.Count; type++)
                natural[type] = (!Main.tileFrameImportant[type] && !Main.tileDungeon[type] && TileID.Sets.GeneralPlacementTiles[type]) || Main.tileCut[type] ||
                    TileID.Sets.BreakableWhenPlacing[type] || type is TileID.SnowBlock or TileID.IceBlock or TileID.BreakableIce or
                    TileID.Trees or TileID.Slush or TileID.Stalactite or TileID.SmallPiles or TileID.LargePiles or TileID.LargePiles2 or
                    TileID.Pots or TileID.ExposedGems or TileID.WaterDrip or TileID.Cobweb;
        }

        internal List<ThirdThresholdRoom> FindSite(List<ThirdThresholdPlan> plans, Point? target)
        {
            int[] surface = new int[Main.maxTilesX];
            int low = Math.Max(18, (int)GenVars.worldSurfaceLow - 110);
            int high = Math.Min(Main.maxTilesY - 250,
                (int)Math.Max(Main.worldSurface, GenVars.worldSurfaceHigh) + 35);
            for (int x = 100; x < Main.maxTilesX - 100; x++)
                for (int y = low; y <= high; y++)
                {
                    Tile t = Main.tile[x, y];
                    if (!t.HasTile || !Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType])
                        continue;
                    if (t.TileType is TileID.SnowBlock or TileID.IceBlock)
                        surface[x] = y;
                    break;
                }

            var candidates = new List<(Point Origin, int Rank)>();
            ThirdThresholdPlan hall = plans[0];
            int spawn = Main.spawnTileX > 0 ? Main.spawnTileX : Main.maxTilesX / 2;
            for (int x = 104; x + 135 < Main.maxTilesX - 104; x += 2)
            {
                int entry = x + hall.Landing.X - 9;
                int floor = surface[entry];
                if (floor == 0 || Math.Abs(entry - spawn) < 85 || surface[entry - 2] == 0 ||
                    Math.Abs(surface[entry - 2] - floor) > 3)
                    continue;
                int rank = 0, viable = 0;
                for (int dx = 38; dx <= 122; dx += 7)
                {
                    int level = surface[x + dx];
                    if (level == 0 || level > floor + 8 || level < floor - 36)
                        rank += 900;
                    else
                    {
                        viable++;
                        rank += Math.Abs(level - floor + 4);
                    }
                }
                if (viable >= 10)
                {
                    // 用位置哈希代替 WorldGen.genRand：同一种子不再受前置 pass 的 RNG 消耗影响。
                    int jitter = (int)((uint)((x * 73856093) ^ (floor * 19349663)) % 18u);
                    candidates.Add((new(x, floor - hall.Landing.Y), rank / 3 + jitter +
                        8 * BuildingSitePreference.Distance(target, x + hall.Bounds.Center.X, floor)));
                }
            }
            candidates.Sort((a, b) =>
            {
                int compare = a.Rank.CompareTo(b.Rank);
                return compare != 0 ? compare : a.Origin.X.CompareTo(b.Origin.X);
            });
            candidatesTried = candidates.Count;
            foreach (var candidate in candidates)
            {
                Point origin = candidate.Origin, door = origin + hall.Landing;
                Point mouth = new(door.X - 9, door.Y);
                var upper = new ThirdThresholdRoom(hall, origin, new(door, mouth, true));
                if (!HasHeadroom(mouth.X, mouth.Y, -1) || !ClearPlan(hall, origin) || !ClearApproach(upper.Approach))
                    continue;
                fitted[0]++;
                var chosen = new List<ThirdThresholdRoom> { upper };
                for (int i = 1; i < plans.Count; i++)
                {
                    ThirdThresholdRoom chamber = FindChamber(plans[i], origin);
                    if (chamber == null)
                        break;
                    fitted[i]++;
                    chosen.Add(chamber);
                }
                if (chosen.Count == plans.Count)
                    return chosen;
            }
            return null;
        }

        private ThirdThresholdRoom FindChamber(ThirdThresholdPlan plan, Point origin)
        {
            // Prefer short, open approaches. Only extend the search in sparsely cavernous seeds.
            for (int pass = 0; pass < 2; pass++)
                for (int shift = 0; shift <= (pass == 0 ? 8 : 20); shift++)
                {
                    int dx = ((shift + 1) / 2) * (shift % 2 == 0 ? 6 : -6);
                    Point offset = origin + new Point(dx, 0), door = offset + plan.Landing;
                    if (!SnowNear(offset.X + plan.Bounds.Center.X, door.Y) || !ClearPlan(plan, offset))
                        continue;
                    int outwards = plan.Outward;
                    int first = Math.Max(6, outwards < 0 ? plan.Landing.X - plan.Bounds.Left + 2 : plan.Bounds.Right - plan.Landing.X + 2);
                    for (int run = first; run <= (pass == 0 ? 38 : 84); run++)
                    {
                        int x = door.X + run * outwards;
                        if (!WorldGen.InWorld(x, door.Y, 35))
                            break;
                        int vertical = Math.Min(12, (run - 2) / 2);
                        for (int i = 0; i <= 2 * vertical; i++)
                        {
                            int y = door.Y + ((i + 1) / 2) * (i % 2 == 0 ? 1 : -1);
                            if (!WorldGen.SolidTile(x, y) || !DryAir(x, y - 1) || !DryAir(x, y - 4))
                                continue;
                            var key = (x, y, outwards);
                            if (!passages.TryGetValue(key, out bool open))
                                passages[key] = open = HasNativePassage(x, y, outwards);
                            if (!open)
                                continue;
                            var link = new RefugeApproach(door, new(x, y), false);
                            if (ClearApproach(link))
                                return new(plan, offset, link);
                        }
                    }
                }
            return null;
        }

        private static bool SnowNear(int x, int floor)
        {
            int ice = 0;
            for (int dx = -18; dx <= 18; dx += 6)
                for (int dy = -14; dy <= 16; dy += 6)
                {
                    Tile t = Main.tile[x + dx, floor + dy];
                    if (t.HasTile && t.TileType is (TileID.SnowBlock or TileID.IceBlock or TileID.BreakableIce or TileID.Slush) && ++ice == 4)
                        return true;
                }
            return false;
        }

        private bool ClearPlan(ThirdThresholdPlan plan, Point origin)
        {
            foreach (Rectangle local in plan.Footprint)
            {
                Rectangle r = local;
                r.Offset(origin);
                if (!Clear(r, true))
                    return false;
            }
            return true;
        }

        private bool ClearApproach(RefugeApproach link)
        {
            if (!GenVars.structures.CanPlace(link.Bounds, anyTile, 1))
                return false;
            for (int x = link.Left; x <= link.Right; x++)
            {
                var (roof, floor) = link.Section(x);
                int top = roof - (link.Surface ? 0 : 1);
                if (!Clear(new(x, top, 1, floor - top + 2), false))
                    return false;
            }
            return true;
        }

        private bool Clear(Rectangle rect, bool reserve)
        {
            if (!WorldGen.InWorld(rect.Left, rect.Top, 12) || !WorldGen.InWorld(rect.Right, rect.Bottom, 12) ||
                reserve && !GenVars.structures.CanPlace(rect, anyTile, 1))
                return Reject("reserved");
            for (int x = rect.Left; x < rect.Right; x++)
                for (int y = rect.Top; y < rect.Bottom; y++)
                {
                    Tile tile = Main.tile[x, y];
                    if (tile.HasTile && !natural[tile.TileType])
                        return Reject($"tile {tile.TileType}");
                    if (tile.WallType >= WallID.Count ||
                        Main.wallDungeon[tile.WallType] || Main.wallHouse[tile.WallType])
                        return Reject($"wall {tile.WallType}");
                    if (tile.RedWire || tile.BlueWire ||
                        tile.GreenWire || tile.YellowWire || tile.HasActuator || tile.LiquidAmount > 0 && tile.LiquidType != LiquidID.Water)
                        return Reject("wire or liquid");
                }
            return true;
        }

        private static bool DryAir(int x, int y)
        {
            Tile tile = Main.tile[x, y];
            return tile.LiquidAmount == 0 && (!tile.HasTile || !Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]);
        }

        private static bool HasHeadroom(int x, int floor, int direction)
        {
            for (int height = 1; height <= 4; height++)
                if (!DryAir(x, floor - height) || !DryAir(x + direction, floor - height))
                    return false;
            return true;
        }

        // Search only outward from the untouched mouth. An isolated bubble cannot stand in for a cave.
        private static bool HasNativePassage(int x, int floor, int direction)
        {
            if (!HasHeadroom(x, floor, direction))
                return false;
            var seen = new bool[16, 31];
            var queue = new Queue<Point>();
            queue.Enqueue(Point.Zero);
            seen[0, 15] = true;
            int count = 0;
            bool extends = false;
            while (queue.TryDequeue(out Point point))
            {
                count++;
                extends |= point.X >= 9 || Math.Abs(point.Y) >= 10;
                if (extends && count >= 24)
                    return true;
                Visit(point.X + 1, point.Y);
                Visit(point.X - 1, point.Y);
                Visit(point.X, point.Y + 1);
                Visit(point.X, point.Y - 1);
            }
            return false;

            void Visit(int a, int h)
            {
                if (a < 0 || a >= 16 || Math.Abs(h) > 15 || seen[a, h + 15])
                    return;
                seen[a, h + 15] = true;
                if (HasHeadroom(x + a * direction, floor + h, direction))
                    queue.Enqueue(new(a, h));
            }
        }
    }
}
