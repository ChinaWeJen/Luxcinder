using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.JungleObservatory;

public sealed class JungleObservatoryWorldGen : ModSystem
{
    private static readonly int[] DeckOffsets = [0, -3, 3, -6, 6, -10, 10, -15, 15, -20, 20, -26, 26, -30, 30, -34, 34];

    internal void BuildFinal()
    {
        var plan = ObservatoryPlan.Read(Mod);
        Point? preference = BuildingSitePreference.Read(Mod, "station");
        var terrain = new ObservatorySurvey(plan);
        ObservatoryLayout natural = FindSite(plan, terrain, preference);
        if (natural != null && TryBuild(natural, null, false)) return;

        Point target = preference ?? new(GenVars.jungleOriginX, (int)Main.worldSurface - ObservatoryPlan.BridgeFloor);
        var emptyGround = new int[Main.maxTilesX];
        var emptyCover = new int[Main.maxTilesX];
        ObservatoryLayout MakeSite(Point origin, int[] ground, int[] cover) => new(plan, origin, 1,
            origin + new Point(-10, ObservatoryPlan.BridgeFloor), origin + new Point(ObservatoryPlan.EastBank + 11, 18),
            origin + new Point(ObservatoryPlan.ExitX + 14, ObservatoryPlan.ExitFloor), ground, cover);
        Rectangle[] Landings(ObservatoryLayout site) => [FinalStructurePlacement.Landing(site.WestBank, -1),
            FinalStructurePlacement.Landing(site.FarBank, 1), FinalStructurePlacement.Landing(site.Cave, 1)];

        var prototype = MakeSite(new Point(32, 0), emptyGround, emptyCover);
        var pieces = prototype.Footprint().Concat(Landings(prototype)).Select(area =>
        {
            area.Offset(-prototype.Origin.X, 0);
            area.Inflate(2, 2);
            return area;
        }).Distinct().ToArray();

        // The flood-fill survey clamps ground to worldSurface+29; low jungle valleys then report 0.
        // Fallback placement uses its own direct terrain scan cached per column, and only accepts
        // terrain-anchored origins (never an arbitrary Y in the air above the jungle).
        var fallbackGround = new int[Main.maxTilesX];
        var fallbackCover = new int[Main.maxTilesX];
        var groundCache = new int[Main.maxTilesX];
        Array.Fill(groundCache, -2);
        var jungleColumn = new sbyte[Main.maxTilesX];
        Array.Fill(jungleColumn, (sbyte)-1);
        int scanTop = Math.Max(18, (int)GenVars.worldSurfaceLow - 115);
        int scanBottom = Math.Min(Main.UnderworldLayer - 60,
            (int)Math.Max(Main.worldSurface, GenVars.worldSurfaceHigh) + 210);

        int FallbackGround(int x)
        {
            if (x < 18 || x >= Main.maxTilesX - 18) return 0;
            if (groundCache[x] != -2) return groundCache[x];
            int result = 0;
            for (int y = scanTop; y < scanBottom; y++)
            {
                Tile tile = Main.tile[x, y];
                if (!tile.HasTile || !Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType] ||
                    TileID.Sets.IsATreeTrunk[tile.TileType] ||
                    tile.TileType is TileID.Cloud or TileID.RainCloud or TileID.SnowCloud or TileID.Sunplate or
                        TileID.LeafBlock or TileID.LivingWood or TileID.LivingMahogany or TileID.LivingMahoganyLeaves)
                    continue;
                int support = 0;
                for (int depth = 1; depth <= 24; depth++)
                    if (WorldGen.SolidTile(x, y + depth)) support++;
                if (support >= 17)
                {
                    result = y;
                    break;
                }
            }
            groundCache[x] = result;
            return result;
        }

        int CoverAt(int x, int ground)
        {
            for (int y = Math.Max(scanTop, ground - 72); y < ground; y++)
            {
                Tile tile = Main.tile[x, y];
                if (!tile.HasTile && tile.WallType == WallID.None && tile.LiquidAmount == 0) continue;
                return y;
            }
            return 0;
        }

        bool IsJungleColumn(int x)
        {
            if (x >= 0 && x < Main.maxTilesX && jungleColumn[x] >= 0) return jungleColumn[x] == 1;
            bool result = false;
            int ground = FallbackGround(x);
            if (ground > 0)
            {
                ushort surface = Main.tile[x, ground].TileType;
                if (surface is TileID.JungleGrass or TileID.Mud)
                    result = true;
                else if (surface is TileID.Dirt or TileID.Grass or TileID.Stone or TileID.ClayBlock)
                {
                    int mud = 0;
                    for (int dx = -22; dx <= 22 && !result; dx += 4)
                    for (int dy = 2; dy <= 82; dy += 5)
                    {
                        int sx = x + dx, sy = ground + dy;
                        if (sx < 0 || sx >= Main.maxTilesX || sy < 0 || sy >= Main.maxTilesY) continue;
                        Tile t = Main.tile[sx, sy];
                        if (t.HasTile && t.TileType is TileID.Mud or TileID.JungleGrass && ++mud >= 12)
                        {
                            result = true;
                            break;
                        }
                    }
                }
            }
            if (x >= 0 && x < Main.maxTilesX) jungleColumn[x] = (sbyte)(result ? 1 : 0);
            return result;
        }

        bool InJungle(int originX)
        {
            if (originX < 28 || originX + plan.Width >= Main.maxTilesX - 28) return false;
            for (int i = 0; i < plan.Width; i++)
                if (!IsJungleColumn(originX + i)) return false;
            return true;
        }

        int? SurfaceOrigin(int x)
        {
            int westX = x - 10, eastX = x + ObservatoryPlan.EastBank + 11;
            if (westX < 18 || eastX >= Main.maxTilesX - 18) return null;
            int min = int.MaxValue, max = int.MinValue, sum = 0, count = 0;
            for (int dx = -10; dx <= ObservatoryPlan.EastBank + 11; dx += 6)
            {
                int ground = FallbackGround(x + dx);
                if (ground <= 0) return null;
                if (ground < min) min = ground;
                if (ground > max) max = ground;
                sum += ground;
                count++;
            }
            if (count == 0 || max - min > 44) return null;
            int deck = (int)Math.Round((double)sum / count);
            if (Math.Abs(deck - min) > 28 || Math.Abs(deck - max) > 28) return null;
            int originY = deck - ObservatoryPlan.BridgeFloor;
            if (originY < 51 || originY + plan.Height >= Main.UnderworldLayer - 8) return null;
            return originY;
        }

        void FillFallbackArrays(int originX)
        {
            int from = Math.Max(0, originX - 32), to = Math.Min(Main.maxTilesX - 1, originX + plan.Width + 32);
            for (int x = from; x <= to; x++)
            {
                int ground = FallbackGround(x);
                fallbackGround[x] = ground;
                fallbackCover[x] = ground > 0 ? CoverAt(x, ground) : 0;
            }
        }

        foreach (bool relaxed in new[] { false, true })
        {
            System.Func<Point, Tile, bool> important = relaxed ? (_, _) => false : null;
            var activeSurvey = new FinalStructurePlacement(FinalStructurePlacement.Mainland(20), important, null, relaxed);
            int tried = 0;
            foreach (Point origin in activeSurvey.Find(pieces, target, SurfaceOrigin, InJungle).Distinct().Take(16))
            {
                tried++;
                FillFallbackArrays(origin.X);
                ObservatoryLayout site = MakeSite(origin, fallbackGround, fallbackCover);
                if (TryBuild(site, Landings(site), relaxed, activeSurvey)) return;
            }
            Mod.Logger.Debug($"[JungleObservatory] excavation fallback relaxed={relaxed} candidates={tried}");
        }
        Mod.Logger.Warn("[JungleObservatory] No safe footprint for the Buried Entrance.");

        bool TryBuild(ObservatoryLayout site, Rectangle[] landings, bool relaxed, FinalStructurePlacement activeSurvey = null)
        {
            var areas = site.Footprint().Concat(landings ?? []).ToArray();
            if (landings != null && activeSurvey != null && !areas.All(area => activeSurvey.Clear(area))) return false;
            if (!FinalStructurePlacement.AreUnreserved(areas, 2, relaxed)) return false;
            // Vanilla and other mods have already placed their containers. Leave their supports intact.
            if (Main.chest.Any(chest => chest != null && areas.Any(area => area.Intersects(new(chest.x - 1, chest.y - 1, 5, 5)))))
                return false;
            if (!FinalStructurePlacement.TryBuild(Mod, "JungleObservatory", areas, () =>
            {
                if (landings != null)
                    for (int i = 0; i < landings.Length; i++) FinalStructurePlacement.OpenLanding(landings[i], TileID.Mud, surface: i < 2);
                site.Build();
            })) return false;
            site.Reserve();
            if (landings != null)
                foreach (var landing in landings) GenVars.structures.AddProtectedStructure(landing, 1);
            Mod.Logger.Info($"[JungleObservatory] Buried Entrance origin={site.Origin}, direction={site.Direction}, mouth={site.Cave}, excavated={landings != null}.");
            return true;
        }
    }

    private ObservatoryLayout FindSite(ObservatoryPlan plan, ObservatorySurvey survey, Point? target)
    {
        var candidates = new List<(int Rank, Point Origin, int Direction)>();
        for (int center = survey.JungleLeft; center <= survey.JungleRight; center++)
        {
            int ground = survey.Ground[center];
            int margin = survey.DistanceToJungle[center];
            if (ground == 0 || margin > 75) continue;
            for (int dir = -1; dir <= 1; dir+=2)
            {
                int x = center - 80 * dir;
                if (!survey.CoversJungle(x, dir, plan.Width)) continue;
                int left = survey.Ground[x], right = survey.Ground[x+165*dir];
                if (left == 0 || right == 0) continue;
                int average = (ground*2+left+right)/4;
                foreach (int adjust in DeckOffsets)
                {
                    int deck = average + adjust;
                    if (Math.Abs(deck-ground)>36 || Math.Abs(left-deck)>60 || Math.Abs(right-deck)>60) continue;
                    var origin = new Point(x,deck-ObservatoryPlan.BridgeFloor);
                    if (origin.Y < 51 || origin.Y+plan.Height >= Main.UnderworldLayer-8) continue;
                    int rank = 3*Math.Abs(left-deck)+3*Math.Abs(right-deck)+Math.Abs(ground-deck)*2+
                        Math.Abs(center-GenVars.jungleOriginX)/18 + margin * 8 + 8 * BuildingSitePreference.Distance(target, center, deck);
                    candidates.Add((rank,origin,dir));
                }
            }
        }
        candidates.Sort((a,b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Origin.X.CompareTo(b.Origin.X));
        int banks = 0, terrain = 0, mouths = 0;
        foreach (var (_,origin,dir) in candidates)
        {
            // The two largest cuts reject occupied temples and hives before probing a natural cave.
            int edge = origin.X + dir*ObservatoryPlan.ExitX;
            if (survey.Bank(origin.X+dir,origin.Y+17,-dir) is not { } west ||
                survey.Bank(origin.X+dir*ObservatoryPlan.EastBank,origin.Y+18,dir) is not { } far) continue;
            banks++;
            var site = new ObservatoryLayout(plan, origin, dir, west, far,
                new Point(edge + dir, origin.Y + ObservatoryPlan.ExitFloor), survey.Ground, survey.SurfaceCoverTop);
            if (!site.Fits(survey, false)) continue;
            terrain++;
            if (survey.Cave(edge,origin.Y+ObservatoryPlan.ExitFloor,dir) is not { } cave) continue;
            mouths++;
            site = site with { Cave = cave };
            if (site.Fits(survey, true)) return site;
        }
        Mod.Logger.Info($"[JungleObservatory] Survey: {candidates.Count} bank alignments, {banks} approaches, {terrain} clear plans, {mouths} open caves.");
        return null;
    }
}
