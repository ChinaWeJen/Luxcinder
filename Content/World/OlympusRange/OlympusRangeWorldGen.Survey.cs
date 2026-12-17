using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Biomes;
using Terraria.GameContent.Biomes.CaveHouse;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using Luxcinder.Content.World.JungleObservatory;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private enum Habitat : byte { Neutral, Desert, Crimson, Snow, Jungle, Corruption }
    private readonly record struct Band(Habitat Kind, int First, int Last)
    {
        internal int Width => Last - First + 1;
        internal int Tier => Kind is Habitat.Desert or Habitat.Crimson ? 1 : 2;
        internal int Allowance => Tier == 1 ? Math.Min(36, Width / 10) : Math.Min(24, Width / 20);
    }

    private readonly record struct Reservation(StructureMap Map, Rectangle Area, string Name, bool VanillaMinorStructure = false);
    private static readonly List<Reservation> reservations = new();
    private static readonly object reservationLock = new();
    private static volatile bool collecting;
    private static Rectangle? changedAfterBuild;

    private static void BeginCollecting()
    {
        lock (reservationLock)
        {
            reservations.Clear();
            changedAfterBuild = null;
            collecting = true;
        }
    }

    private static void EndCollecting()
    {
        lock (reservationLock)
        {
            collecting = false;
            reservations.Clear();
        }
    }

    internal static void RecordStructure(On_StructureMap.orig_AddProtectedStructure orig, StructureMap self, Rectangle area, int padding)
    {
        orig(self, area, padding);
        if (!collecting && pendingAudit == null) return;
        area.Inflate(padding, padding);
        lock (reservationLock)
        {
            if (collecting) reservations.Add(new(self, area, "StructureMap", (padding is 4 or 5 or 8) && IsVanillaMinorStructure(padding)));
            else if (pendingAudit is { } audit && self == GenVars.structures && audit.Site.Footprint.Any(c => c.Area.Intersects(area)))
                changedAfterBuild = area;
        }
    }

    private static bool IsVanillaMinorStructure(int padding)
    {
        // A mod can invoke the same builders. Only accept calls from the vanilla pass.
        Type builder = padding switch
        {
            4 => typeof(CampsiteBiome),
            5 => typeof(MiningExplosivesBiome),
            _ => typeof(HouseBuilder)
        };
        bool sawBuilder = false;
        foreach (var frame in new System.Diagnostics.StackTrace().GetFrames())
        {
            Type type = frame.GetMethod()?.DeclaringType;
            if (type == builder) sawBuilder = true;
            if (!sawBuilder || type == null) continue;
            if (type == typeof(WorldGen) || type.DeclaringType == typeof(WorldGen)) return true;
            if (type.Assembly != typeof(WorldGen).Assembly && !type.Assembly.IsDynamic) return false;
        }
        return false;
    }

    internal static void ResetStructures(On_StructureMap.orig_Reset orig, StructureMap self)
    {
        orig(self);
        lock (reservationLock)
            if (collecting) reservations.RemoveAll(entry => entry.Map == self);
    }

    internal static bool RegisterExclusion(Rectangle area, string name)
    {
        if (area.Width <= 0 || area.Height <= 0) return false;
        lock (reservationLock)
        {
            if (!collecting)
            {
                if (pendingAudit is not { } audit) return false;
                if (audit.Site.Footprint.Any(c => c.Area.Intersects(area))) changedAfterBuild = area;
                return true;
            }
            if (GenVars.structures == null) return false;
            reservations.Add(new(GenVars.structures, area, name));
            return true;
        }
    }

    internal static Rectangle[] GetWorldGenExclusions(Rectangle bounds, bool allowVanillaMinorStructures = false)
    {
        lock (reservationLock)
            return reservations.Where(entry => entry.Map == GenVars.structures && entry.Area.Intersects(bounds) &&
                    (!allowVanillaMinorStructures || !entry.VanillaMinorStructure))
                .Select(entry => entry.Area).ToArray();
    }

    internal static Rectangle[] GetVanillaMinorStructures(Rectangle bounds)
    {
        lock (reservationLock)
            return reservations.Where(entry => entry.VanillaMinorStructure && entry.Map == GenVars.structures && entry.Area.Intersects(bounds))
                .Select(entry => entry.Area).ToArray();
    }

    internal static bool TryGetAquaticDepths(out Rectangle bounds)
    {
        bounds = default;
        if (!ModLoader.TryGetMod("ThoriumMod", out Mod thorium)) return false;
        try
        {
            if (thorium.Call("GetAquaticDepthsBounds") is not Rectangle depths) return false;
            bounds = depths;
            return true;
        }
        catch (Exception exception)
        {
            ModContent.GetInstance<Luxcinder>().Logger.Debug($"[WorldGen] Thorium {thorium.Version} did not supply Aquatic Depths bounds: {exception.Message}");
            return false;
        }
    }

    private sealed class PlacementSurvey
    {
        internal readonly List<Point> ForestPlants = new();
        internal readonly int ForestPlantType = -1;
        internal readonly int[] Ground = new int[Main.maxTilesX];
        internal readonly List<Band> Bands = new();
        internal readonly bool[] Mixed = new bool[Main.maxTilesX];
        private readonly bool[] retainToe = new bool[Main.maxTilesX];
        internal bool RetainToe(int x) => retainToe[x];
        internal int ToeRiseAt(int x, int distance, int tier) => retainToe[x] ? 0 : ToeRise(distance, tier);
        internal readonly bool[] ValidTiles = Enumerable.Repeat(true, TileLoader.TileCount).ToArray();
        internal readonly int West, East, Limit;
        private readonly int[][] blocked = new int[Main.maxTilesX][];
        internal int[] MinimumSlopeY { get; private set; }
        internal bool[] NativeLandings { get; private set; }
        private readonly List<Reservation> zones;
        internal readonly Reservation? FullExclusion;
        private readonly int reservationCount;
        internal bool HasNewConflict(Column[] footprint)
        {
            lock (reservationLock)
                return reservations.Skip(reservationCount).Any(r => r.Map == GenVars.structures &&
                    footprint.Any(c => r.Area.Intersects(c.Area)));
        }
        private readonly bool[] natural = new bool[TileID.Count];
        internal readonly bool Forced;
        private readonly bool excavate;
        internal readonly List<LooseChest> LooseChests = new();
        internal readonly List<SkyIsland> MovableIslands = new();
        private readonly HashSet<Point> looseChestTiles = new();

        internal PlacementSurvey(List<SkyIsland> islands, bool allowLooseChests = false, bool forced = false,
            bool excavate = false, bool fillGroundGaps = false, bool islandTerrain = false)
        {
            Forced = forced;
            this.excavate = excavate;
            if (ModLoader.TryGetMod("Remnants", out Mod remnants) && remnants.Version.Major == 2 &&
                remnants.TryFind<ModTile>("Nightglow", out var nightglow))
                ForestPlantType = nightglow.Type;
            West = Math.Max(90, GenVars.leftBeachEnd);
            East = Math.Min(Main.maxTilesX - 91, GenVars.rightBeachStart > 0 ? GenVars.rightBeachStart : Main.maxTilesX - 91);
            Limit = Math.Min(Main.UnderworldLayer - 10, (int)Math.Max(Main.worldSurface, GenVars.worldSurfaceHigh) + 420);
            lock (reservationLock)
            {
                zones = reservations.Where(a => a.Map == GenVars.structures && (!excavate || !a.VanillaMinorStructure)).ToList();
                reservationCount = reservations.Count;
            }
            void Protect(Rectangle area, string name)
            {
                if (area.Width > 0 && area.Height > 0) zones.Add(new(GenVars.structures, area, name));
            }
            Protect(new Rectangle(Main.spawnTileX - 64, 0, 129, Limit), "spawn");
            if (!islandTerrain)
            {
                Protect(GenVars.UndergroundDesertLocation, "underground desert");
                for (int i = 0; i < GenVars.numOasis; i++)
                    Protect(new Rectangle(GenVars.oasisPosition[i].X - GenVars.oasisWidth[i] - 4,
                        GenVars.oasisPosition[i].Y - 12, GenVars.oasisWidth[i] * 2 + 9, 40), "oasis");
                if (TryGetAquaticDepths(out Rectangle depths)) Protect(depths, "Thorium Aquatic Depths");
            }
            foreach (var pos in TileEntity.ByPosition.Keys)
                Protect(new(pos.X - 1, pos.Y - 1, 3, 3), "tile entity");
            foreach (var island in islands)
            {
                if (island.Isolated && !zones.Any(z => z.Area.Intersects(island.Bounds)) &&
                    !islands.Any(other => other != island && other.Bounds.Intersects(island.Bounds)) &&
                    !HasSkyObjects(island.Bounds) && GenVars.structures.CanPlace(island.Bounds, ValidTiles) &&
                    SkyCells(island.Bounds).All(p =>
                    {
                        Tile tile = Main.tile[p.X, p.Y];
                        return (!tile.HasTile || tile.TileType < TileID.Count) && tile.WallType < WallID.Count &&
                            !tile.Get<LiquidData>().CheckingLiquid;
                    }) &&
                    !Main.chest.Any(c => c != null && ChestBounds(c).Intersects(island.Bounds) &&
                        !island.Bounds.Contains(ChestBounds(c))))
                    MovableIslands.Add(island);
                else
                    Protect(island.Bounds, "sky island");
            }
            for (int slot = 0; slot < Main.chest.Length; slot++)
            {
                if (Main.chest[slot] is not { } chest) continue;
                if (MovableIslands.Any(island => island.Bounds.Contains(ChestBounds(chest)))) continue;
                var area = new Rectangle(chest.x - 1, chest.y - 1, 4, 5);
                if (allowLooseChests && IsLooseVanillaChest(chest, area) && !zones.Any(z => z.Area.Intersects(area)))
                {
                    LooseChests.Add(new(slot, chest, Main.tile[chest.x, chest.y].TileFrameX / 36));
                    for (int dx = 0; dx < 2; dx++)
                        for (int dy = 0; dy < 2; dy++) looseChestTiles.Add(new(chest.x + dx, chest.y + dy));
                }
                else
                {
                    if (forced && !excavate) area.Inflate(6, 4);
                    Protect(area, "chest");
                }
            }

            foreach (var zone in zones)
                if (zone.Area.Contains(new Rectangle(West, 6, East - West + 1, Limit - 6))) FullExclusion = zone;

            for (ushort i = 0; i < natural.Length; i++)
            {
                bool decor = Main.tileCut[i] || TileID.Sets.IsATreeTrunk[i] || IsVanillaEcologyDecoration(i) ||
                    (fillGroundGaps && i == TileID.Bamboo) ||
                    i is TileID.Pots or TileID.FallenLog or TileID.Stalactite or TileID.ExposedGems or TileID.PlantDetritus or
                    TileID.LilyPad or TileID.Cattail or TileID.WaterDrip or TileID.SandDrip or TileID.Sunflower;
                natural[i] = (decor || !Main.tileFrameImportant[i] && (TileID.Sets.GeneralPlacementTiles[i] || TileID.Sets.Ore[i] ||
                    IsJungleTile(i) || IsSnowTile(i) || IsDesertTile(i) || i == TileID.Crimstone)) &&
                    !(IsDungeonTile(i) || TileID.Sets.Corrupt[i] || i is TileID.LivingWood or TileID.LeafBlock or
                    TileID.LivingMahogany or TileID.LivingMahoganyLeaves or TileID.Hive or TileID.Cloud or TileID.RainCloud or
                    TileID.SnowCloud or TileID.Sunplate or TileID.SandstoneBrick or TileID.MushroomGrass);
            }

            int landTop = Math.Max(10, (int)GenVars.worldSurfaceLow - 90);
            int landBottom = Math.Min(Limit - 1, (int)Math.Max(Main.worldSurface, GenVars.worldSurfaceHigh) + 160);
            var land = new bool[Main.maxTilesX, landBottom - landTop + 1];
            // Bin sparse protected rectangles by column before building the exact vertical collision index.
            var byX = new List<Rectangle>[Main.maxTilesX];
            var islandsByX = new List<Rectangle>[Main.maxTilesX];
            foreach (var zone in zones)
                for (int x = Math.Max(West, zone.Area.Left); x <= East && x < zone.Area.Right; x++)
                    (byX[x] ??= new()).Add(zone.Area);
            foreach (var island in MovableIslands)
                for (int x = Math.Max(West, island.Bounds.Left); x <= East && x < island.Bounds.Right; x++)
                    (islandsByX[x] ??= new()).Add(island.Bounds);
            for (int x = West; x <= East; x++)
            {
                var difference = new int[Limit + 1];
                if (byX[x] != null)
                    foreach (Rectangle rect in byX[x])
                    {
                        difference[Math.Clamp(rect.Top, 0, Limit)]++;
                        difference[Math.Clamp(rect.Bottom, 0, Limit)]--;
                    }
                var ys = new List<int>();
                int level = 0;
                for (int y = 0; y < Limit; y++)
                {
                    Tile tile = Main.tile[x, y];
                    level += difference[y];
                    if (tile.HasTile && tile.TileType == ForestPlantType && tile.TileFrameY == 16)
                        ForestPlants.Add(new(x, y));
                    bool movableIsland = islandsByX[x]?.Exists(area => y >= area.Top && y < area.Bottom) == true;
                    if (level > 0 || !movableIsland && IsProtected(x, y, tile)) ys.Add(y);
                    if (y >= landTop && y <= landBottom && tile.HasTile && Main.tileSolid[tile.TileType] &&
                        !movableIsland &&
                        !Main.tileSolidTop[tile.TileType] && tile.TileType is not (TileID.LivingWood or TileID.LivingMahogany or
                            TileID.LivingMahoganyLeaves or TileID.LeafBlock or TileID.Cloud or TileID.RainCloud or TileID.SnowCloud))
                        land[x, y - landTop] = true;
                }
                blocked[x] = ys.ToArray();
            }
            ObservatorySurvey.FindMainland(land, Ground, 0, landTop, landBottom + 1);
            if (forced || fillGroundGaps)
                for (int x = West; x <= East; x++)
                    if (Ground[x] == 0)
                        for (int y = landTop; y < Limit - 8; y++)
                            if (WorldGen.SolidTile(x, y) && (forced || !Main.tileFrameImportant[Main.tile[x, y].TileType] &&
                                Main.tile[x, y].TileType is not (TileID.Cloud or TileID.RainCloud or TileID.SnowCloud)))
                            {
                                Ground[x] = y;
                                break;
                            }
            ReadBands();
            ModContent.GetInstance<Luxcinder>().Logger.Debug($"[OlympusRange] Native surface {West}..{East}, spawn={Main.spawnTileX}, bands={string.Join(" ", Bands)}");
        }

        internal List<Candidate> OpenSites(int width, int seed, PlacementSurvey original)
        {
            var cost = new int[Ground.Length + 1];
            var gaps = new int[Ground.Length + 1];
            var habitat = new int[Ground.Length];
            foreach (var band in Bands)
                for (int x = band.First; x <= band.Last; x++)
                {
                    int depth = Math.Min(x - band.First + 1, band.Last - x + 1);
                    int weight = band.Kind == Habitat.Corruption ? 16 : band.Tier == 1 ? 2 : 7;
                    habitat[x] = weight * Math.Min(64, depth);
                }
            for (int x = West; x <= East; x++)
            {
                int y = Ground[x];
                int blockedTo = Array.BinarySearch(original.blocked[x], y + 160);
                int obstruction = blockedTo >= 0 ? blockedTo + 1 : ~blockedTo;
                cost[x + 1] = cost[x] + obstruction * 8 + habitat[x] + Math.Min(80, Math.Abs(y - Ground[x - 1]));
                gaps[x + 1] = gaps[x] + (y == 0 ? 1 : 0);
            }
            var sites = new List<Candidate>();
            for (int left = West + 3; left + width + 2 <= East; left++)
            {
                int end = left + width;
                if (gaps[end] != gaps[left] || left <= Main.spawnTileX + 64 && end > Main.spawnTileX - 64) continue;
                int tier = 0;
                foreach (var band in Bands)
                {
                    int overlap = Math.Min(end, band.Last + 1) - Math.Max(left, band.First);
                    if (overlap <= 0) continue;
                    if (overlap == band.Width && band.Kind == Habitat.Jungle) { tier = -1; break; }
                    // 雪原/丛林是后续建筑（SnowfieldRefuge 等）的刚需群系：兜底/开挖阶段也尽量不吞。
                    if (band.Kind is Habitat.Jungle or Habitat.Snow && overlap > band.Allowance) { tier = -1; break; }
                    // Distinguish clipping the edge of a long band from consuming almost
                    // all of a small one. Sparse evil outcrops still count in the score.
                    int impact = overlap <= band.Allowance ? band.Tier :
                        3 + 10 * overlap / band.Width + (band.Kind is Habitat.Jungle or Habitat.Snow or Habitat.Corruption ? 4 : 0);
                    tier = Math.Max(tier, impact);
                }
                if (tier < 0) continue;
                int score = (int)((long)(cost[end] - cost[left]) * 100 / width);
                score += PlacementPreferencePenalty(left, end - 1);
                sites.Add(new(left, 0, 0, tier, 0, score, HashLattice((uint)seed ^ (uint)left * 2654435761u)));
            }
            return sites;
        }

        private bool IsProtected(int x, int y, Tile t)
        {
            int wall = t.WallType;
            bool naturalTile = !t.HasTile || (t.TileType < natural.Length ? natural[t.TileType] : IsForestPlant());
            if (Forced && t.HasTile && t.TileType < TileID.Count && !Main.tileFrameImportant[t.TileType] &&
                !IsDungeonTile(t.TileType) && t.TileType is not (TileID.LihzahrdBrick or TileID.Sunplate or TileID.SandstoneBrick or
                    TileID.Cloud or TileID.RainCloud or TileID.SnowCloud))
                naturalTile = true;
            if (excavate && t.HasTile && (TileID.Sets.Ore[t.TileType] || t.TileType is TileID.Tombstones or
                TileID.Heart or TileID.Stalactite or TileID.SmallPiles or TileID.LargePiles or TileID.LargePiles2 or TileID.ExposedGems))
                naturalTile = true;
            return !(naturalTile || t.TileType == TileID.Containers && looseChestTiles.Contains(new(x, y))) ||
                wall >= WallID.Count || Main.wallDungeon[wall] || Main.wallHouse[wall] ||
                wall is WallID.LihzahrdBrickUnsafe or WallID.HiveUnsafe or WallID.LivingWoodUnsafe or WallID.SandstoneBrick ||
                t.RedWire || t.BlueWire || t.GreenWire || t.YellowWire || t.HasActuator ||
                t.LiquidAmount > 0 && t.LiquidType != LiquidID.Water;

            bool IsForestPlant()
            {
                if (t.TileType != ForestPlantType || t.TileFrameY is not (0 or 16) || y <= 0 || y >= Limit - 1) return false;
                Tile other = Main.tile[x, y + (t.TileFrameY == 0 ? 1 : -1)];
                return other.HasTile && other.TileType == t.TileType && other.TileFrameY == 16 - t.TileFrameY;
            }
        }

        internal bool Clear(int x, int top, int bottom, out Point hit)
        {
            hit = new Point(x, top);
            if (x < West || x > East || top < 5 || bottom >= Limit) return false;
            int[] ys = blocked[x];
            int i = Array.BinarySearch(ys, top);
            if (i < 0) i = ~i;
            if (i == ys.Length || ys[i] > bottom) return true;
            hit.Y = ys[i];
            return false;
        }

        // Fit the outer slopes below existing sky structures and into the original grade at
        // occupied landings. Reserve walking space on both sides of surface objects and tree crowns.
        internal int[] FoundationCeilings { get; private set; }

        internal void MeasureSlopeClearance(bool fitJungleFoundations)
        {
            if (MinimumSlopeY != null) return;
            const int landingRadius = 8;
            MinimumSlopeY = new int[Ground.Length];
            NativeLandings = new bool[Ground.Length];
            if (fitJungleFoundations)
            {
                FoundationCeilings = Enumerable.Repeat(int.MaxValue, Ground.Length).ToArray();
                int surfaceReference = (int)Main.worldSurface - 32;
                for (int x = West; x <= East; x++)
                    foreach (int y in blocked[x])
                    {
                        if (y > Ground[x] + 4) break;
                        Tile tile = Main.tile[x, y];
                        bool rail = tile.HasTile && tile.TileType == TileID.MinecartTrack;
                        bool belowApproach = y >= surfaceReference && y >= Ground[x] - 65;
                        if (!belowApproach && !(rail && y >= Ground[x] - 30)) continue;

                        // Deep native galleries keep their blocks and a headroom buffer.
                        // Surface buildings and landmarks still constrain the contour.
                        for (int dx = -2; dx <= 2; dx++)
                            FoundationCeilings[x + dx] = Math.Min(FoundationCeilings[x + dx], y - 9);
                        break;
                    }
            }

            for (int x = West; x <= East; x++)
            {
                int floor = Ground[x];
                if (floor == 0) continue;
                int[] ys = blocked[x];
                int last = Array.BinarySearch(ys, Math.Min(floor + 2, FoundationCeilings?[x] ?? int.MaxValue));
                if (last < 0) last = ~last - 1;
                if (last < 0) continue;
                int y = ys[last];
                MinimumSlopeY[x] = y + landingRadius + 1;
                Tile tile = Main.tile[x, y];
                bool canopy = tile.HasTile && tile.TileType is TileID.LeafBlock or TileID.LivingWood or TileID.LivingMahoganyLeaves or TileID.LivingMahogany;
                if (y >= floor - landingRadius - 1 || canopy)
                    Array.Fill(NativeLandings, true, x - landingRadius, 2 * landingRadius + 1);
            }
            for (int x = West; x <= East; x++)
                if (NativeLandings[x]) MinimumSlopeY[x] = Ground[x];
            // Limit the approach to four vertical tiles per column. Both passes are needed
            // because a tree or a sky island can be on either side of a summit.
            for (int x = West + 1; x <= East; x++)
                MinimumSlopeY[x] = Math.Max(MinimumSlopeY[x], MinimumSlopeY[x - 1] - MaxApproachRise);
            for (int x = East - 1; x >= West; x--)
                MinimumSlopeY[x] = Math.Max(MinimumSlopeY[x], MinimumSlopeY[x + 1] - MaxApproachRise);
        }

        internal string DescribeJungleSummits(OlympusRangeContext ctx)
        {
            return $"{DescribeSide(ctx.Region.StartX, ctx.ValleyProfile.Bounds.Left - 1)} / " +
                DescribeSide(ctx.ValleyProfile.Bounds.Right + 1, ctx.Region.EndX);

            string DescribeSide(int left, int right)
            {
                int x = left;
                for (int sample = left + 1; sample <= right; sample++)
                    if (MinimumSlopeY[sample] < MinimumSlopeY[x]) x = sample;
                return $"best ({x},{MinimumSlopeY[x]}) native={Ground[x]} near ground: " +
                    string.Join(", ", blocked[x].Where(y => y >= Ground[x] - 60 && y <= Ground[x] + 2)
                        .TakeLast(3).Select(y => $"y={y} {Describe(new Point(x, y))}"));
            }
        }

        // Optional tree clearance ends at the nearest protected cell. Only buildings and
        // the actual mountain shell require fixed headroom.
        internal int AvailableTop(int x, int surface)
        {
            int[] ys = blocked[x];
            int i = Array.BinarySearch(ys, surface - 1);
            if (i < 0) i = ~i - 1;
            return Math.Max(Math.Max(6, surface - 38), i >= 0 ? ys[i] + 1 : 6);
        }

        internal string Describe(Point p)
        {
            foreach (var zone in zones)
                if (zone.Area.Contains(p)) return $"{zone.Name} {zone.Area}";
            if (!WorldGen.InWorld(p.X, p.Y, 1)) return "world boundary";
            Tile tile = Main.tile[p.X, p.Y];
            return $"tile={(tile.HasTile ? TileID.Search.GetName(tile.TileType) : "air")}, wall={WallID.Search.GetName(tile.WallType)}";
        }

        private static Habitat Classify(ushort tile) =>
            TileID.Sets.Corrupt[tile] ? Habitat.Corruption :
            TileID.Sets.Crimson[tile] ? Habitat.Crimson : IsSnowTile(tile) ? Habitat.Snow :
            IsJungleTile(tile) ? Habitat.Jungle : IsDesertTile(tile) ? Habitat.Desert : Habitat.Neutral;

        private void ReadBands()
        {
            var kinds = new Habitat[Ground.Length];
            Span<int> count = stackalloc int[6];
            for (int x = West; x <= East; x++)
            {
                int y = Ground[x];
                if (y == 0) continue;
                count.Clear();
                for (int dy = 0; dy <= 12; dy++)
                {
                    Tile t = Main.tile[x, y + dy];
                    if (t.HasTile) count[(int)Classify(t.TileType)] += dy == 0 ? 5 : 1;
                }
                int best = 0;
                for (int i = 1; i < count.Length; i++)
                    if (count[i] >= 4 && (best == 0 || count[i] > count[best])) best = i;
                if (count[(int)Habitat.Corruption] > 0) best = (int)Habitat.Corruption;
                kinds[x] = (Habitat)best;
                Mixed[x] = count[0] >= 5 && count[best] <= 12;
                // Do not cap an open ravine or the lip of a surface-to-underground route on a borrowed slope.
                int before = Ground[Math.Max(West, x - 3)], after = Ground[Math.Min(East, x + 3)];
                int voids = 0;
                for (int d = 1; d <= 7; d++) if (!Main.tile[x, y + d].HasTile) voids++;
                bool entrance = Math.Max(Math.Abs(y - before), Math.Abs(y - after)) > 6 ||
                    Main.tile[x, y - 2].LiquidAmount > 0 || voids >= 4;
                bool trunk = false;
                for (int d = 1; d <= 6; d++)
                {
                    Tile above = Main.tile[x, y - d];
                    if (above.HasTile && TileID.Sets.IsATreeTrunk[above.TileType]) trunk = true;
                }
                if (entrance || trunk)
                {
                    int radius = entrance ? 6 : 3;
                    Array.Fill(retainToe, true, x - radius, radius * 2 + 1);
                }
            }
            // Join clearings within the same biome. Small isolated sand lenses do not form a surface desert.
            for (int x = West; x <= East;)
            {
                int first = x++;
                while (x <= East && kinds[x] == kinds[first]) x++;
                if (kinds[first] == Habitat.Neutral && x - first <= 14 && first > West && x <= East && kinds[first - 1] == kinds[x])
                    Array.Fill(kinds, kinds[x], first, x - first);
            }
            // A small lens of sand can criss-cross a forest without ever creating a desert.
            // Count a superset of every player's surface biome scan, including nearby sand patches.
            var sand = new int[Ground.Length + 1];
            for (int x = West; x <= East; x++)
            {
                int quantity = 0, ground = Ground[x];
                if (ground > 0)
                    for (int y = Math.Max(6, ground - Main.buffScanAreaHeight / 2); y <= Math.Min(Limit - 1, ground + Main.buffScanAreaHeight); y++)
                        if (Main.tile[x, y].HasTile && IsDesertTile(Main.tile[x, y].TileType)) quantity++;
                sand[x + 1] = sand[x] + quantity;
            }
            for (int x = West; x <= East;)
            {
                int first = x++;
                while (x <= East && kinds[x] == kinds[first]) x++;
                if (kinds[first] == Habitat.Desert && sand[Math.Min(East + 1, x + Main.buffScanAreaWidth / 2)] -
                    sand[Math.Max(West, first - Main.buffScanAreaWidth / 2)] < SceneMetrics.DesertTileThreshold) continue;
                if (kinds[first] != Habitat.Neutral && (x - first >= 8 || kinds[first] is Habitat.Corruption or Habitat.Crimson))
                    Bands.Add(new(kinds[first], first, x - 1));
            }
        }
    }
}
