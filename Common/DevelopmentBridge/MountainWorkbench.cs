#if !LUXCINDER_PRODUCTION
using Luxcinder.Content.World.OlympusRange;
using Terraria.ModLoader;
using Ruin = Luxcinder.Content.World.OlympusRange.OlympusMinorRuins.Kind;

namespace Luxcinder.DevelopmentBridge;

internal sealed class MountainWorkbench : ModSystem
{
    internal sealed record Entry(string Id, string Name, string Group, Ruin? Ruin = null);

    internal static readonly Entry[] Entries =
    [
        new("mountain-snow", "山脊轻雪", "山地天气"),
        new("mountain-blizzard-west", "暴风雪（向西）", "山地天气"),
        new("mountain-blizzard-east", "暴风雪（向东）", "山地天气"),
        new("mountain-weather-stop", "恢复自然山地天气", "山地天气"),
        new("mountain-harbor", "西港码头", "山地地标"),
        new("mountain-west-peak", "西侧雪峰", "山地地标"),
        new("mountain-east-peak", "东侧雪峰", "山地地标"),
        new("mountain-temple", "高空圣所", "山地地标"),
        new("mountain-root", "山根洞窟", "山地地标"),
        new("mountain-tide", "海岸潮尺", "山地地标", Ruin.TideGauge),
        new("mountain-channel", "断裂水渠", "山地地标", Ruin.BrokenChannel),
        new("mountain-shelter", "绳索避风棚", "山地地标", Ruin.RopeShelter),
        new("mountain-snow-survey", "雪地测量遗迹", "山地地标", Ruin.SnowSurvey),
        new("mountain-cistern", "蓄水池遗迹", "山地地标", Ruin.Cistern),
        new("mountain-mine", "矿道坡台", "山地地标", Ruin.MineRamp),
        new("mountain-beacon", "崖边航标", "山地地标", Ruin.CliffBeacon),
        new("mountain-mooring", "系泊门", "山地地标", Ruin.MooringGate),
    ];

    private (float Rain, float Wind)? _weather;
    internal static MountainWorkbench Current => ModContent.GetInstance<MountainWorkbench>();
    internal static (float Rain, float Wind)? Weather => OlympusIsland.Active ? Current?._weather : null;

    internal bool Available(Entry entry)
    {
        if (!OlympusIsland.Active) return false;
        if (entry.Ruin is { } ruin) return OlympusIslandExplorationWorld.TryGetSite(ruin, out _);
        return entry.Id switch
        {
            "mountain-harbor" => true,
            "mountain-weather-stop" => _weather.HasValue,
            "mountain-temple" => OlympusRangeWorldSystem.TryGetTempleBounds(out _, out _, out _, out _),
            "mountain-root" => OlympusRangeWorldSystem.TryGetRootCaveBounds(out _, out _, out _, out _),
            _ => OlympusRangeWorldSystem.TryGetPeakSpan(out _, out _) && OlympusRangeWorldSystem.TryGetVerticalBounds(out _, out _),
        };
    }

    internal string Run(Entry entry, Player player)
    {
        if (!Available(entry)) throw new InvalidOperationException("当前奥林匹斯存档没有这个地标或预览。");
        if (entry.Id == "mountain-weather-stop")
        {
            Stop();
            return "正在恢复自然山地天气。";
        }

        bool weather = entry.Group == "山地天气";
        Point near = GetAnchor(entry);
        Vector2 position = entry.Ruin == Ruin.MooringGate
            ? DarkSeaWorkbench.FindOpenWater(player, new Vector2(near.X * 16f + 8f, (near.Y - 4) * 16f))
            : FindFooting(player, near, entry.Id == "mountain-root" ? 65 : 36);
        player.GetModPlayer<OlympusVoyagePlayer>().MoveToDevelopmentView(position, atHelm: false);
        Main.mapFullscreen = false;
        if (weather)
        {
            _weather = entry.Id switch
            {
                "mountain-blizzard-west" => (1f, -.75f),
                "mountain-blizzard-east" => (1f, .75f),
                _ => (0f, 0f),
            };
        }
        return entry.Name;
    }

    private static Point GetAnchor(Entry entry)
    {
        if (entry.Ruin is { } ruin && OlympusIslandExplorationWorld.TryGetSite(ruin, out Point floor))
            return new Point(floor.X - 3, floor.Y);
        if (entry.Id == "mountain-harbor") return new Point(Main.spawnTileX, Main.spawnTileY);
        if (entry.Id == "mountain-temple" && OlympusRangeWorldSystem.TryGetTempleBounds(out int left, out int right, out int top, out _))
            return new((left + right) / 2, top + 12);
        if (entry.Id == "mountain-root" && OlympusRangeWorldSystem.TryGetRootCaveBounds(out left, out right, out top, out int bottom))
            return new((left + right) / 2, (top + bottom) / 2);

        OlympusRangeWorldSystem.TryGetPeakSpan(out int west, out int east);
        OlympusRangeWorldSystem.TryGetVerticalBounds(out int peak, out int baseY);
        int x = entry.Id == "mountain-east-peak" ? east : west;
        int last = Math.Min(baseY, Main.maxTilesY - 20);
        for (int y = Math.Max(16, peak - 16); y <= last; y++)
            if (WorldGen.SolidTile(x, y)) return new Point(x, y);
        throw new InvalidOperationException("山峰坐标附近找不到地表。");
    }

    private static Vector2 FindFooting(Player player, Point near, int range)
    {
        for (int radius = 0; radius <= range; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                int dx = radius - Math.Abs(dy);
                if (CanStand(near.X + dx, near.Y + dy, out Vector2 position) ||
                    dx > 0 && CanStand(near.X - dx, near.Y + dy, out position))
                    return position;
            }
        }
        throw new InvalidOperationException("地标附近找不到安全落脚点。");

        bool CanStand(int x, int y, out Vector2 position)
        {
            position = new(x * 16f + 8f - player.width * .5f, y * 16f - player.height);
            return WorldGen.InWorld(x, y, 12) && WorldGen.SolidTile(x, y) &&
                Main.tile[x, y - 1].LiquidAmount == 0 && !Collision.SolidCollision(position, player.width, player.height);
        }
    }

    internal void Stop() => _weather = null;
    public override void ClearWorld() => Stop();
}
#endif
