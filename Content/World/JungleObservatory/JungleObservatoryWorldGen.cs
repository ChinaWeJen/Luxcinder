using Terraria.GameContent.Generation;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.JungleObservatory;

public sealed class JungleObservatoryWorldGen : ModSystem
{
    private static readonly int[] DeckOffsets = [0, -3, 3, -6, 6, -10, 10, -15, 15, -20, 20, -26, 26, -30, 30, -34, 34];
    private ObservatoryLayout reservedSite;

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        reservedSite = null;
        if (SubworldLibrary.SubworldSystem.Current != null)
            return;

        int index = tasks.FindIndex(pass => pass.Name == "Life Crystals");
        if (index < 0) return;
        // Claim native jungle terrain before vanilla scatters treasure and traps across it.
        var reserve = new PassLegacy("Luxcinder: Survey jungle observatory", (_, _) =>
        {
            if (GenVars.structures == null) return;
            var plan = ObservatoryPlan.Read(Mod);
            var survey = new ObservatorySurvey(plan);
            Point? preference = BuildingSitePreference.Read(Mod, "station");
            foreach (var site in FindSites(plan, survey, preference))
            {
                if (!CanClaim(site.Footprint().ToArray(), allowVanillaMinorStructures: true)) continue;
                site.Reserve();
                reservedSite = site;
                break;
            }
        });
        tasks.Insert(index, reserve);
        totalWeight += reserve.Weight;
    }

    internal void BuildFinal()
    {
        ObservatoryLayout claimed = reservedSite;
        reservedSite = null;
        if (claimed != null)
        {
            var currentTerrain = new ObservatorySurvey(claimed.Plan);
            var site = claimed with { Ground = currentTerrain.Ground, SurfaceCoverTop = currentTerrain.SurfaceCoverTop };
            if (site.Fits(currentTerrain, false) && TryBuild(site)) return;
        }

        var plan = ObservatoryPlan.Read(Mod);
        Point? preference = BuildingSitePreference.Read(Mod, "station");
        var survey = new ObservatorySurvey(plan);
        foreach (ObservatoryLayout site in FindSites(plan, survey, preference))
        {
            if (!CanClaim(site.Footprint().ToArray()) || !TryBuild(site)) continue;
            site.Reserve();
            return;
        }
        Mod.Logger.Warn("[JungleObservatory] No safe jungle footprint for the Buried Entrance.");

        bool TryBuild(ObservatoryLayout site)
        {
            if (!FinalStructurePlacement.TryBuild(Mod, "JungleObservatory", site.Footprint(), site.Build)) return false;
            Mod.Logger.Info($"[JungleObservatory] Buried Entrance origin={site.Origin}, direction={site.Direction}, banks={site.WestBank}/{site.FarBank}, mouth={site.Cave}.");
            return true;
        }
    }

    private static bool CanClaim(Rectangle[] areas, bool allowVanillaMinorStructures = false) =>
        FinalStructurePlacement.AreUnreserved(areas, 2, allowVanillaMinorStructures) &&
        !Main.chest.Any(chest => chest != null && areas.Any(area => area.Intersects(new(chest.x - 1, chest.y - 1, 5, 5))));

    private IEnumerable<ObservatoryLayout> FindSites(ObservatoryPlan plan, ObservatorySurvey survey, Point? target)
    {
        var candidates = new List<(int Rank, Point Origin, int Direction)>();
        for (int center = survey.JungleLeft; center <= survey.JungleRight; center++)
        {
            int ground = survey.Ground[center];
            if (ground == 0 || !survey.HasJungleSurface(center)) continue;
            for (int dir = -1; dir <= 1; dir+=2)
            {
                int x = center - 80 * dir;
                int left = survey.Ground[x], right = survey.Ground[x+165*dir];
                if (left == 0 || right == 0 || !survey.NearJungleShore(x) || !survey.NearJungleShore(x + 165 * dir))
                    continue;
                int average = (ground*2+left+right)/4;
                foreach (int adjust in DeckOffsets)
                {
                    int deck = average + adjust;
                    // The pools can cut below the surrounding jungle, but the pavilion
                    // and both ends of the bridge must remain near mainland ground.
                    if (Math.Abs(deck-ground)>16 || Math.Abs(left-deck)>24 || Math.Abs(right-deck)>24) continue;
                    var origin = new Point(x,deck-ObservatoryPlan.BridgeFloor);
                    if (origin.Y < 51 || origin.Y+plan.Height >= Main.UnderworldLayer-8) continue;
                    int rank = 3*Math.Abs(left-deck)+3*Math.Abs(right-deck)+Math.Abs(ground-deck)*2+
                        Math.Abs(center-GenVars.jungleOriginX)/18 + 8 * BuildingSitePreference.Distance(target, center, deck);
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
            foreach (Point cave in survey.Caves(edge, origin.Y + ObservatoryPlan.ExitFloor, dir))
            {
                mouths++;
                yield return site with { Cave = cave };
            }
        }
        Mod.Logger.Info($"[JungleObservatory] Survey: {candidates.Count} bank alignments, {banks} approaches, {terrain} clear plans, {mouths} open caves.");
    }
}
