using Luxcinder.Configs;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Tiles.Building.StoryRuins;
using Luxcinder.Content.World.FangCrimson;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private static bool TryBuild(Site site, GenerationProgress progress, out string failure)
    {
        var ctx = site.Terrain;
        // Tile is a handle. Store independent copies and restore only these columns and newly allocated chest slots.
        var old = new FangArenaTileSnapshot[site.Footprint.Sum(c => c.Bottom - c.Top + 1)];
        var chests = (Chest[])Main.chest.Clone();
        int index = 0;
        foreach (var c in site.Footprint)
            for (int y = c.Top; y <= c.Bottom; y++) old[index++] = new(Main.tile[c.X, y]);
        var transfers = site.IslandMoves.Select(move => new IslandTransfer(move)).ToArray();
        bool valid = false;
        _context = ctx;
        RootCaveCells.Clear();
        try
        {
            ctx.GlacialRiver = PlanGlacialRivers(site);
            foreach (var transfer in transfers) transfer.Apply();
            foreach (var chest in site.Chests) chest.Remove();
            if (ctx.Settings.IslandRange)
                SetProgress(progress, OlympusIsland.GenerationMessage(OlympusIslandRegion.TwinSnowPeaks));
            for (int i = 0; i < ctx.Region.Width; i++) BuildColumn(ctx, i);
            foreach (var rope in site.TrailRopes)
                for (int y = rope.Top; y <= rope.Bottom; y++)
                    if (!WorldGen.SolidTile(rope.X, y))
                        SetTile(rope.X, y, TileID.Rope);
            foreach (var edge in site.Edges) edge.Refresh(initial: true);
            PopulateMountainMinerals(ctx);
            DecorateFoothills(ctx, site.Edges);
            BuildGlacialRivers(ctx);
            foreach (var ruin in site.MinorRuins) OlympusMinorRuins.Build(ruin);
            BuildMountainEcology(ctx.Region, ctx.BaseSurfaceY, ctx.Settings);
            SetProgress(progress, ctx.Settings.IslandRange
                ? OlympusIsland.GenerationMessage(OlympusIslandRegion.PortalValley)
                : ValleyProgressText);
            if (!ctx.Settings.IslandRange) DecorateSacredValley(ctx.ValleyProfile);
            PlaceAncientDeepLightPortalInValley(ctx.ValleyProfile);
            if (site.Cave is { } cave)
            {
                if (ctx.Settings.IslandRange)
                    SetProgress(progress, OlympusIsland.GenerationMessage(OlympusIslandRegion.UndergroundCaverns));
                // Build a continuous shell even where a planned tunnel crosses a natural cavern.
                foreach (var c in Merge(CaveFootprint(cave)))
                    for (int y = Math.Max(c.Top, ctx.MountainSurfaceTargets[c.X - ctx.Region.StartX]); y <= c.Bottom; y++)
                        if (!Main.tile[c.X, y].HasTile) SetTile(c.X, y, TileID.Stone);
                ctx.CaveTop = cave.Layout.Air.Min(p => p.Y);
                ctx.CaveBottom = cave.Layout.Air.Max(p => p.Y);
                BuildRootCave(ctx, cave);
            }
            foreach (var passage in site.Passages) BuildAncientPassage(passage);
            SetProgress(progress, ctx.Settings.IslandRange
                ? OlympusIsland.GenerationMessage(OlympusIslandRegion.SkyRuins)
                : TempleProgressText);
            BuildTempleSanctuaryIsland(ctx.TempleProfile);
            TryPlaceSpeechlessSeaRuins(ctx.TempleProfile);
            if (site.CoastalStatue is { } statue && !BuildCoastalStatue(statue))
            {
                failure = $"east coast statue {statue.TopLeft}";
                return false;
            }
            if (!TransplantForestPlants(site)) { failure = "no viable ground for Remnants Nightglow"; return false; }
            foreach (var chest in site.Chests)
                if (chest.TryRehouse(ctx)) site.RehousedChests++;
            if (ctx.Settings.IslandRange) GrowIslandValley(site);
            index = 0;
            foreach (var c in site.Footprint)
                for (int y = c.Top; y <= c.Bottom; y++)
                {
                    var previous = old[index++];
                    Tile tile = Main.tile[c.X, y];
                    if (previous.HasTile != tile.HasTile || tile.HasTile && previous.TileType != tile.TileType)
                    {
                        if (tile.HasTile && !Main.tileFrameImportant[tile.TileType]) WorldGen.TileFrame(c.X, y, noBreak: true);
                        Framing.WallFrame(c.X, y);
                    }
                }
            valid = Complete(site, out failure);
            return valid;
        }
        finally
        {
            if (!valid)
            {
                index = 0;
                foreach (var c in site.Footprint)
                    for (int y = c.Top; y <= c.Bottom; y++) old[index++].Restore(Main.tile[c.X, y]);
                foreach (var transfer in transfers) transfer.Rollback();
                Array.Copy(chests, Main.chest, chests.Length);
                RootCaveCells.Clear();
            }
        }
    }

    private static void BuildColumn(OlympusRangeContext ctx, int i)
    {
        int x = ctx.Region.StartX + i, target = ctx.MountainSurfaceTargets[i];
        if (ctx.NativeToe[i]) return;
        bool borrowed = Borrowed(ctx, i);
        if (!borrowed)
            for (int y = ctx.SurfaceAirTop[i]; y < target; y++)
            {
                Tile t = Main.tile[x, y];
                if (t.HasTile) t.ClearTile();
                t.WallType = WallID.None;
                t.LiquidAmount = 0;
            }
        bool inValley = InSacredValley(ctx, x);
        bool valleySnow = inValley && IsInSpaceLayer(target);
        float elevation = GetMountainHeightT(target, ctx.BaseSurfaceY, ctx.Settings);
        int grade = SurfaceGrade(ctx, i);
        Snowpack snowpack = inValley ? default : GetSnowpack(ctx, i, grade, elevation);
        for (int y = target; y <= SurfaceBottom(ctx, i); y++)
        {
            Tile tile = Main.tile[x, y];
            tile.ClearTile();
            ushort type = snowpack.TileAt(y - target) ??
                (ctx.Settings.IslandRange && !inValley ? IslandRidgeTile(ctx, i, y, grade, elevation)
                    : ctx.Settings.JungleRange && !inValley ? JungleRangeTile(ctx, i, y)
                    : y == target && !valleySnow ? TileID.Grass
                    : SelectMountainBodyTile(x, y, target, valleySnow, ctx.Settings));
            SetTile(x, y, type);
            tile.WallType = SelectMountainBodyWall(x, y, target);
        }
    }

    private static bool TreeFits(int x, int floor, int clearance)
    {
        var c = _context;
        bool island = floor < c.ValleyProfile.TopY && Math.Abs(x - c.Region.CenterX) <= c.TempleProfile.IslandHalfWidth;
        for (int dx = -4; dx <= 4; dx++)
        {
            int i = x + dx - c.Region.StartX;
            if ((uint)i >= c.Region.Width || Borrowed(c, i) || c.NativeToe[i]) return false;
            int top = island ? c.IslandAirTop[i] : c.SurfaceAirTop[i];
            if (top == 0 || top > floor - Math.Max(32, clearance + 3)) return false;
            if (!island && c.SurfaceCache[i] + 2 < floor + 2) return false;
        }
        return true;
    }

    private static void PlaceMountainOre(int x, int y, double strength, int steps, ushort type)
    {
        var ctx = _context;
        for (int step = 0; step < steps; step++)
        {
            int radius = Math.Max(1, (int)strength / 2);
            for (int dx = -radius; dx <= radius; dx++)
                for (int dy = -radius; dy <= radius; dy++)
                {
                    int ix = x + dx - ctx.Region.StartX, cy = y + dy;
                    if ((uint)ix >= ctx.Region.Width || Borrowed(ctx, ix) || dx * dx + dy * dy > radius * radius ||
                        cy <= ctx.MountainSurfaceTargets[ix] + 6 || cy >= ctx.SurfaceCache[ix]) continue;
                    if (Main.tile[x + dx, cy].TileType == TileID.Stone) SetTile(x + dx, cy, type);
                }
            x += WorldGen.genRand.Next(-1, 2);
            y += WorldGen.genRand.Next(-1, 2);
        }
    }
}
