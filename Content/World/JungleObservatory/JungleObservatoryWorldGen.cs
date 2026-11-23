using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.JungleObservatory;

public sealed class JungleObservatoryWorldGen : ModSystem
{
    private static readonly int[] DeckOffsets = [0, -3, 3, -6, 6, -10, 10, -15, 15, -20, 20, -26, 26, -30, 30, -34, 34];

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        ObservatoryLayout site = null;
        var reserve = new PassLegacy("Luxcinder: Observatory site", (_, _) =>
        {
            var plan = ObservatoryPlan.Read(Mod);
            if (Main.chest.Count(c => c == null) < plan.Containers)
            {
                Mod.Logger.Warn("[JungleObservatory] Insufficient container slots.");
                return;
            }
            site = FindSite(plan, new ObservatorySurvey());
            if (site == null)
                Mod.Logger.Warn("[JungleObservatory] No safe jungle site with a dry cave outlet.");
            else
                site.Reserve();
        });
        // Liquids have settled and both natural shores exist before treasure and traps are placed.
        int index = tasks.FindIndex(pass => pass.Name == "Life Crystals");
        tasks.Insert(index < 0 ? tasks.Count : index, reserve);
        var build = new PassLegacy("Luxcinder: Buried jungle observatory", (_, _) =>
        {
            if (site == null) return;
            site.Build();
            Mod.Logger.Info($"[JungleObservatory] Buried Entrance origin={site.Origin}, direction={site.Direction}, mouth={site.Cave}.");
        });
        tasks.Add(build);
        totalWeight += reserve.Weight + build.Weight;
    }

    private ObservatoryLayout FindSite(ObservatoryPlan plan, ObservatorySurvey survey)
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
                int left = survey.Ground[x], right = survey.Ground[x+165*dir];
                if (left == 0 || right == 0) continue;
                int average = (ground*2+left+right)/4;
                foreach (int adjust in DeckOffsets)
                {
                    int deck = average + adjust;
                    if (Math.Abs(deck-ground)>36 || Math.Abs(left-deck)>60 || Math.Abs(right-deck)>60) continue;
                    var origin = new Point(x,deck-ObservatoryPlan.BridgeFloor);
                    if (origin.Y < 51 || origin.Y+ObservatoryPlan.Height >= Main.UnderworldLayer-8) continue;
                    int rank = 3*Math.Abs(left-deck)+3*Math.Abs(right-deck)+Math.Abs(ground-deck)*2+
                        Math.Abs(center-GenVars.jungleOriginX)/18 + margin * 8;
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
                new Point(edge + dir, origin.Y + ObservatoryPlan.ExitFloor), survey.Ground);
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
