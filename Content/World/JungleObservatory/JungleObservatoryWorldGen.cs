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
        FinalStructurePlacement survey = null;
        ObservatoryLayout natural = FindSite(plan, terrain, preference);
        if (natural != null && TryBuild(natural, null)) return;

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
        var footprint = pieces.Aggregate(Rectangle.Union);
        survey = new FinalStructurePlacement(FinalStructurePlacement.Mainland(20));
        bool InJungle(int originX) => terrain.CoversJungle(originX, 1, plan.Width);
        foreach (Point origin in survey.Find(pieces, target, SurfaceOrigin, InJungle)
                     .Concat(survey.Find(footprint, target, originFilter: InJungle))
                     .Concat(survey.Find(pieces, target, originFilter: InJungle)).Distinct().Take(16))
        {
            ObservatoryLayout site = MakeSite(origin, terrain.Ground, terrain.SurfaceCoverTop);
            if (TryBuild(site, Landings(site))) return;
        }
        Mod.Logger.Warn("[JungleObservatory] No safe footprint for the Buried Entrance.");

        int? SurfaceOrigin(int x)
        {
            int westX = x - 10, eastX = x + ObservatoryPlan.EastBank + 11;
            if (westX < 0 || eastX >= Main.maxTilesX || eastX < 0 || westX >= Main.maxTilesX) return null;
            int west = terrain.Ground[westX], east = terrain.Ground[eastX];
            if (west <= 0 || east <= 0 || Math.Abs(west - east) > 12) return null;
            return Math.Min(west, east) - ObservatoryPlan.BridgeFloor;
        }

        bool TryBuild(ObservatoryLayout site, Rectangle[] landings)
        {
            var areas = site.Footprint().Concat(landings ?? []).ToArray();
            if (landings != null && (survey is null || !areas.All(area => survey.Clear(area)))) return false;
            if (!FinalStructurePlacement.AreUnreserved(areas, 2)) return false;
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
