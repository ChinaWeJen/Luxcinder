using System.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.OlympusRange;

public sealed class OlympusIslandExplorationWorld : ModSystem
{
    private const string SaveKey = "islandExploration";
    private const string StoneHarborKey = "stoneHarbor";
    private static readonly Dictionary<OlympusMinorRuins.Kind, Point> Sites = [];
    internal static bool Ready { get; private set; }
    internal static bool HasStoneHarbor { get; private set; }

    public override void ClearWorld()
    {
        Ready = false;
        HasStoneHarbor = false;
        Sites.Clear();
    }

    internal static void Record(OlympusMinorRuins.Kind kind, Point floor) => Sites[kind] = floor;
    internal static void RecordStoneHarbor() => HasStoneHarbor = true;

#if !LUXCINDER_PRODUCTION
    internal static bool TryGetSite(OlympusMinorRuins.Kind kind, out Point floor) => Sites.TryGetValue(kind, out floor);
#endif

    internal static bool NearRuin(int x, int y, int margin) => Sites.Any(site =>
        Math.Abs(site.Value.Y - y) <= margin + 12 &&
        x >= site.Value.X - margin && x < site.Value.X + OlympusMinorRuins.Size(site.Key).Width + margin);

    internal static bool TryGetRuinRegion(Point tile, out byte region)
    {
        foreach (var (kind, floor) in Sites)
        {
            var (width, height) = OlympusMinorRuins.Size(kind);
            if (tile.X < floor.X - 2 || tile.X >= floor.X + width + 2 ||
                tile.Y < floor.Y - height - 2 || tile.Y > floor.Y + 3)
                continue;

            region = kind switch
            {
                OlympusMinorRuins.Kind.TideGauge or OlympusMinorRuins.Kind.BrokenChannel => 0,
                OlympusMinorRuins.Kind.RopeShelter or OlympusMinorRuins.Kind.SnowSurvey => 1,
                OlympusMinorRuins.Kind.Cistern or OlympusMinorRuins.Kind.MineRamp => 2,
                _ => 3,
            };
            return true;
        }
        region = 0;
        return false;
    }

    internal void FinishGeneration()
    {
        Ready = true;
        Mod.Logger.Info($"[OlympusIsland] Exploration ruins {Sites.Count}/8: " +
            string.Join(", ", Sites.OrderBy(site => site.Key).Select(site => $"{site.Key}={site.Value.X},{site.Value.Y}")));
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (HasStoneHarbor) tag[StoneHarborKey] = true;
        if (!Ready) return;
        var locations = new TagCompound();
        foreach (var site in Sites) locations[site.Key.ToString()] = site.Value;
        tag[SaveKey] = locations;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        HasStoneHarbor = tag.GetBool(StoneHarborKey);
        if (!tag.TryGet(SaveKey, out TagCompound locations)) return;
        Ready = true;
        foreach (var kind in Enum.GetValues<OlympusMinorRuins.Kind>())
            if (locations.TryGet(kind.ToString(), out Point floor) && WorldGen.InWorld(floor.X, floor.Y, 10))
                Sites[kind] = floor;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(Ready);
        writer.Write(HasStoneHarbor);
    }

    public override void NetReceive(BinaryReader reader)
    {
        Ready = reader.ReadBoolean();
        HasStoneHarbor = reader.ReadBoolean();
    }
}
