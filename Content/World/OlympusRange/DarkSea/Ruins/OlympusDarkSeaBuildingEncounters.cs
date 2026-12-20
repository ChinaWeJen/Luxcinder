using Luxcinder.Content.World.WholeBuildings;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Utilities;
using Plan = Luxcinder.Content.World.OlympusRange.OlympusDarkSeaBuildings.Plan;

namespace Luxcinder.Content.World.OlympusRange;

[LegacyName("OlympusCrossingSeaBuildingEncounters")]
internal sealed class OlympusDarkSeaBuildingEncounters : ModSystem
{
    private const string SaveKey = "CrossingSeaBuildingsDiscovered";
    private readonly HashSet<string> _discovered = new(StringComparer.Ordinal);
    private (Plan Plan, int LayoutX)[] _route;

    public override void ClearWorld()
    {
        _discovered.Clear();
        _route = null;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (_discovered.Count > 0)
            tag[SaveKey] = _discovered.ToList();
    }

    public override void LoadWorldData(TagCompound tag) => _discovered.UnionWith(tag.GetList<string>(SaveKey));

    public override void PostUpdatePlayers()
    {
        if (!OlympusDarkSea.Active || Main.netMode == NetmodeID.MultiplayerClient || Main.GameUpdateCount % 30 != 0)
            return;

#if !LUXCINDER_PRODUCTION
        if (DevelopmentBridge.DarkSeaWorkbench.Previewing)
            return;
#endif

        if (!Array.Exists(Main.player, player => player.active && !player.dead && OlympusDarkSea.At(player.Center.X) &&
            player.GetModPlayer<OlympusVoyagePlayer>().AtHelm))
            return;

        if (PlacePreparedRoute(ActiveRouteSeed()) && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    private static int ActiveRouteSeed()
    {
        int seed = Main.ActiveWorldFileData.Seed;
        return OlympusDarkSea.VoyageActive ? GetInstance<OlympusSeaVoyages>().RouteSeed(seed) : seed;
    }

    private static bool IsOrdinaryCache(Plan plan) => plan != null && !plan.IsAncient && plan.Chest.HasValue;

    private bool HasDiscoveredChestSite => _discovered.Any(id => IsOrdinaryCache(OlympusDarkSeaBuildings.ById(id)));

    private int DiscoveredOrdinaryCount => _discovered.Count(id => !OlympusDarkSeaBuildings.IsAncientId(id));
    private int OrdinarySiteCount => _route.Count(site => !site.Plan.IsAncient);

    internal bool ReservesChestSite
    {
        get
        {
            _route ??= MakeRoute(ActiveRouteSeed());
            return HasDiscoveredChestSite ||
                (DiscoveredOrdinaryCount < OrdinarySiteCount && _route.Any(site => IsOrdinaryCache(site.Plan)));
        }
    }

    internal bool PlacePreparedRoute(int seed)
    {
        _route ??= MakeRoute(seed);
        var buildings = ModContent.GetInstance<WholeBuildingSystem>();
        var encounters = GetInstance<OlympusDarkSeaEncounters>();
        int ordinarySiteCount = OrdinarySiteCount;
        bool changed = false;
        foreach (var (plan, layoutX) in _route)
        {
            if (_discovered.Contains(plan.Id))
                continue;
            if (!plan.IsAncient && DiscoveredOrdinaryCount >= ordinarySiteCount)
                continue;
            if (buildings.FindOrigin(plan.Key).HasValue)
            {
                _discovered.Add(plan.Id);
                continue;
            }
            if (IsOrdinaryCache(plan) && (HasDiscoveredChestSite || encounters.HasChestSite))
                continue;

            foreach (int offset in new[] { 0, 13, -13 })
            {
                int center = (int)MathF.Round(OlympusDarkSea.FromLayoutX(layoutX + offset));
                if (!OlympusDarkSeaRuinPlacement.TryPlace(plan, center, keepOffscreen: true, out _))
                    continue;

                _discovered.Add(plan.Id);
                changed = true;
                break;
            }
        }
        return changed;
    }

    private static (Plan, int)[] MakeRoute(int seed)
    {
        var random = new UnifiedRandom(seed ^ 0x25606e1a);
        var catalogue = OlympusDarkSeaBuildings.Plans;
        var ordinary = catalogue.Where(plan => !plan.IsAncient && !plan.Chest.HasValue).ToList();
        bool twoOrdinarySites = random.Next(3) == 0;
        int firstX = twoOrdinarySites || random.NextBool() ? 148 : 472;
        int first = random.Next(ordinary.Count);
        var route = new List<(Plan, int)> { (ordinary[first], firstX) };
        if (twoOrdinarySites)
        {
            ordinary.RemoveAt(first);
            route.Add((ordinary[random.Next(ordinary.Count)], 472));
        }

        if (random.Next(8) == 0)
        {
            var caches = catalogue.Where(IsOrdinaryCache).ToArray();
            route.Add((caches[random.Next(caches.Length)], 310));
        }

        // Compact legacy seas need enough room between the ancient ruin and the original cache site.
        var ancient = catalogue.Where(plan => plan.IsAncient &&
            (OlympusDarkSea.CurrentSeaWidth >= OlympusDarkSea.PreviousVoyageWidth / 2 ||
                plan.Scale != OlympusDarkSeaBuildings.Size.Large)).ToArray();
        route.Add((ancient[random.Next(ancient.Length)], 231));
        return route.ToArray();
    }

#if !LUXCINDER_PRODUCTION
    internal Point? LocateForDevelopment(Plan plan)
    {
        var buildings = ModContent.GetInstance<WholeBuildingSystem>();
        if (buildings.FindOrigin(plan.Key) is Point existing)
            return existing;

        // Spread neighboring catalogue entries out so their backdrops stay clear in previews.
        const int siteCount = 26;
        int start = (Array.IndexOf(OlympusDarkSeaBuildings.Plans.ToArray(), plan) * 7) % siteCount;
        for (int i = 0; i < siteCount; i++)
        {
            int layoutX = 117 + (start + i) % siteCount * 15;
            int center = (int)MathF.Round(OlympusDarkSea.FromLayoutX(layoutX));
            if (!OlympusDarkSeaRuinPlacement.TryPlace(plan, center, keepOffscreen: false, out Point origin))
                continue;

            _discovered.Add(plan.Id);
            return origin;
        }

        return null;
    }
#endif
}
