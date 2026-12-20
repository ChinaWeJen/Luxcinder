#if !LUXCINDER_PRODUCTION
using Luxcinder.Configs;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Content.World.OlympusRange;
using Luxcinder.Content.World.WholeBuildings;
using SubworldLibrary;
using Terraria.ModLoader;
using Incident = Luxcinder.Content.World.OlympusRange.OlympusDarkSeaIncidents.Incident;

namespace Luxcinder.DevelopmentBridge;

internal sealed class DarkSeaWorkbench : ModSystem
{
    private const string FloatingBodies = "漂浮体";
    private const string FloatingBuilding = "漂浮建筑";
    private const string FloatingObject = "漂浮物体";

    private enum Scene { Surface, Squall, Breaker, Wake, Spray, Shallows, Seep, Midwater, Trench, Seabed, FloatingRuin, SunkenRuin, SeaBuilding }
    private enum Sky { Noon, Night, FullMoon, WaningCrescent, WaxingCrescent, DawnFog, Dusk }

    private sealed record Entry(string Id, string Name, string Group, float LayoutX = 300f,
        Sky Sky = Sky.Noon, Scene Scene = Scene.Surface, Incident Incident = Incident.None, bool Calm = false,
        float Rain = 0f, OlympusDarkSeaBuildings.Plan Plan = null, OceanSurfaceMode? OceanSurface = null,
        string Category = null);
    private sealed record SpoutReadout(float distanceTiles, int offshorePercent);

    private static readonly Entry[] Entries =
    [
        new("clear", "晴海与海面倒影", "天气", 144f, Calm: true),
        new("coastal-fog", "沿岸海雾", "天气", 82f, Calm: true),
        new("storm", "白天风暴雨带", "天气", Rain: .55f),
        new("night-rain", "夜间暴雨与船灯", "天气", Sky: Sky.Night, Rain: .85f),
        new("full-moon-fog", "满月海雾", "天气", 144f, Sky.FullMoon, Calm: true),
        new("waning-fog", "残月海雾", "天气", 144f, Sky.WaningCrescent, Calm: true),
        new("waxing-fog", "娥眉月海雾", "天气", 144f, Sky.WaxingCrescent, Calm: true),
        new("dawn-fog", "黎明残雾", "天气", 144f, Sky.DawnFog, Calm: true),
        new("dusk", "黄昏风暴雨带", "天气", Sky: Sky.Dusk, Rain: .65f),
        new("squall", "飑风与雷电", "天气", Scene: Scene.Squall, Rain: .60f),
        new("breaker", "横向破浪", "天气", OlympusDarkSeaWeather.BreakerX, Scene: Scene.Breaker),
        new("typhoon", "台风、风眼与巨浪", "天气", Incident: Incident.Typhoon),
        new("small-spout", "小型水龙卷", "天气", Incident: Incident.SmallSpout),
        new("large-spout", "大型水龙卷", "天气", Incident: Incident.LargeSpout),
        new("waves-2d", "2D 原版海面", "效果", Rain: .55f, OceanSurface: OceanSurfaceMode.Classic2D),
        new("waves-25d", "2.5D 分层海面", "效果", Rain: .55f, OceanSurface: OceanSurfaceMode.Layered25D),
        new("wake", "船尾迹与水花", "效果", 185f, Scene: Scene.Wake),
        new("spray", "船首碎浪与飞沫", "效果", Scene: Scene.Spray),
        new("shallows", "浅海光束与鱼群", "深海", 114f, Scene: Scene.Shallows),
        new("midwater", "中层海水与浮游生物", "深海", Scene: Scene.Midwater),
        new("seep", "海底冷泉与气泡", "深海", Scene: Scene.Seep),
        new("trench", "深海黑暗与深海恐惧", "深海", Scene: Scene.Trench),
        new("seabed", "海沟底部", "深海", Scene: Scene.Seabed),
        new("sunken-ruin", "查看沉水遗迹", "深海", Scene: Scene.SunkenRuin),
        new("driftwood", "漂流树木", FloatingBodies, 192f, Incident: Incident.Driftwood, Category: FloatingObject),
        new("sod", "漂流草甸", FloatingBodies, 192f, Incident: Incident.Sod, Category: FloatingObject),
        new("floating-ruin", "查看漂浮遗迹", FloatingBodies, Scene: Scene.FloatingRuin, Category: FloatingBuilding),
    ];

    private static readonly Entry[] BuildingEntries = OlympusDarkSeaBuildings.Plans
        .Select(plan => new Entry(plan.Id, plan.IsHeavy ? $"{plan.Name} · 重型漂浮物" : plan.Name,
            FloatingBodies, Scene: Scene.SeaBuilding,
            Sky: Sky.Noon, Calm: true,
            Rain: plan.IsHeavy ? .85f : plan.Id == "rain-raft" ? .4f : 0f,
            Plan: plan, Category: FloatingBuilding)).ToArray();

    private (Guid World, bool Day, double Time, int Moon)? _clock;
    private bool _calmWeather;
    private bool _buildingWeather;
    private OceanSurfaceMode? _oceanSurface;
    private float _rain;

    internal static DarkSeaWorkbench Current => ModContent.GetInstance<DarkSeaWorkbench>();
    internal static bool Previewing => Current?._clock.HasValue == true;
    internal static bool CalmWeather => Current?._calmWeather == true;
    internal static bool BuildingWeather => Current?._buildingWeather == true;
    internal static OceanSurfaceMode? PreviewOceanSurface => Current?._oceanSurface;
    internal static float Rain => Current?._rain ?? 0f;
    private static bool CanSailToMountain => OlympusVoyageSea.Active || OlympusDarkSea.LegacyActive;

    internal object Catalog() => new
    {
        active = OlympusDarkSea.Active,
        canEnter = SubworldSystem.Current == null || OlympusIsland.Active && !OlympusDarkSea.Active,
        canSailToMountain = CanSailToMountain,
        onMountain = OlympusIsland.Active,
        canEnterNemo = SubworldSystem.Current == null,
        inNemo = OlympusNemoPoint.Active,
        depth = OlympusDarkSea.Local ? Math.Max(0, (int)(Main.LocalPlayer.Center.Y / 16f) - OlympusDarkSea.WaterY)
            : OlympusNemoPoint.Active ? Math.Max(0, (int)(Main.LocalPlayer.Center.Y / 16f) - OlympusNemoPoint.WaterTileY) : (int?)null,
        blizzard = MountainWorkbench.Weather.HasValue
            ? (int)MathF.Round(ModContent.GetInstance<OlympusMountainCloudSystem>().BlizzardStrength * 100f) : (int?)null,
        previewing = _clock.HasValue,
        spout = _clock.HasValue && OlympusDarkSeaIncidents.Current.CanAdjustDevelopmentSpout
            ? ReadSpout(OlympusDarkSeaIncidents.Current.SpoutPosition, SpoutBoatX(Main.LocalPlayer)) : null,
        entries = Entries.Concat(BuildingEntries).Select(entry => new { id = entry.Id, name = entry.Name, group = entry.Group,
            category = entry.Category, spout = entry.Incident is Incident.SmallSpout or Incident.LargeSpout,
            enabled = OlympusDarkSea.Active, status = BuildingStatus(entry) })
            .Concat(MountainWorkbench.Entries.Select(entry => new { id = entry.Id, name = entry.Name, group = entry.Group,
                category = (string)null, spout = false, enabled = MountainWorkbench.Current.Available(entry), status = (string)null })),
    };

    private static string BuildingStatus(Entry entry)
    {
        if (entry.Plan == null || !OlympusDarkSea.Active) return null;
        return ModContent.GetInstance<WholeBuildingSystem>().FindOrigin(entry.Plan.Key).HasValue ? "已生成" : "待生成";
    }

    internal string Run(string id, Player player)
    {
        var voyage = ModContent.GetInstance<OlympusVoyage>();
        if (id is "enter" or "enter-mountain" or "enter-nemo" or "exit-nemo")
        {
            if (voyage.Sailing) throw new InvalidOperationException("请等待当前航行转场完成。");
            switch (id)
            {
                case "enter" when voyage.BeginDevelopmentCrossing():
                    MountainWorkbench.Current.Stop();
                    return "正在进入暗色之海区域。";
                case "enter-mountain" when CanSailToMountain:
                    Stop();
                    if (voyage.BeginDevelopmentMountain()) return "正在前往奥林匹斯西港。";
                    break;
                case "enter-nemo" when voyage.BeginDevelopmentNemo():
                    return "正在潜入尼莫点。";
                case "exit-nemo" when OlympusNemoPoint.Active:
                    voyage.ScheduleNemoReturn();
                    return "正在返回主世界。";
            }
            throw new InvalidOperationException("当前所在区域无法使用这个航线入口。");
        }
        var mountain = MountainWorkbench.Entries.FirstOrDefault(entry => entry.Id == id);
        if (mountain != null)
        {
            if (voyage.Sailing) throw new InvalidOperationException("请等待当前航行转场完成。");
            if (MountainWorkbench.Current.Available(mountain)) Stop();
            return MountainWorkbench.Current.Run(mountain, player);
        }
        if (!OlympusDarkSea.Active || voyage.Sailing)
            throw new InvalidOperationException("请在暗色之海区域内使用，并等待航行转场完成。");
        if (id == "stop")
        {
            Stop();
            return "已恢复暗色之海区域的自然时间与天气。";
        }
        if (id is "spout-x-closer" or "spout-x-farther" or "spout-depth-closer" or "spout-depth-farther")
        {
            bool offshore = id is "spout-depth-closer" or "spout-depth-farther";
            int step = id is "spout-x-closer" or "spout-depth-closer" ? -1 : 1;
            return AdjustSpout(player, step, offshore);
        }

        Entry entry = Entries.Concat(BuildingEntries).FirstOrDefault(candidate => candidate.Id == id)
            ?? throw new ArgumentException("无效的暗色之海区域调试项目。");
        Vector2 target;
        bool atHelm = true;
        float x = OlympusDarkSea.FromLayoutX(entry.LayoutX) * 16f;
        switch (entry.Scene)
        {
            case Scene.FloatingRuin:
            case Scene.SunkenRuin:
                bool submerged = entry.Scene == Scene.SunkenRuin;
                var encounters = ModContent.GetInstance<OlympusDarkSeaEncounters>();
                Point origin = encounters.LocateForDevelopment(submerged)
                    ?? throw new InvalidOperationException("遗迹的候选位置被占用，无法在当前暗色之海区域生成。");
                if (submerged)
                {
                    target = FindOpenWater(player, new Vector2((origin.X - 8) * 16f, (origin.Y + 7) * 16f));
                    atHelm = false;
                }
                else
                {
                    float left = (origin.X - 9) * 16f;
                    float right = (origin.X + OlympusDarkSeaRuinPlans.Floating.Width + 9) * 16f;
                    target = DeckPosition(player, left);
                    if (Collision.SolidCollision(target, player.width, player.height))
                        target = DeckPosition(player, right);
                }
                break;
            case Scene.SeaBuilding:
                var seaBuildings = ModContent.GetInstance<OlympusDarkSeaBuildingEncounters>();
                Point buildingOrigin = seaBuildings.LocateForDevelopment(entry.Plan)
                    ?? throw new InvalidOperationException("建筑的候选位置被占用，无法在当前暗色之海区域生成。");
                x = (buildingOrigin.X - 12) * 16f;
                target = DeckPosition(player, x);
                if (Collision.SolidCollision(target, player.width, player.height))
                    target = DeckPosition(player, (buildingOrigin.X + entry.Plan.Width + 12) * 16f);
                break;
            case Scene.Shallows:
            case Scene.Seep:
            case Scene.Midwater:
            case Scene.Trench:
            case Scene.Seabed:
                int tileX = entry.Scene == Scene.Seep ? OlympusDarkSea.SeepSites[0] : (int)(x / 16f);
                int floor = OlympusDarkSea.SeaFloorY(tileX);
                int tileY = entry.Scene switch
                {
                    Scene.Shallows => OlympusDarkSea.WaterY + 13,
                    Scene.Seep => floor - 5,
                    Scene.Midwater => Math.Min(OlympusDarkSea.WaterY + 90, floor - 12),
                    Scene.Seabed => floor - 7,
                    _ => Math.Min(OlympusDarkSea.WaterY + OlympusDarkSeaShark.DeepWaterDepth + 32, floor - 9),
                };
                target = FindOpenWater(player, new Vector2(tileX * 16f + 8f, tileY * 16f));
                atHelm = false;
                break;
            default:
                target = DeckPosition(player, x);
                break;
        }

        if (Collision.SolidCollision(target, player.width, player.height))
            throw new InvalidOperationException("观察位置被方块挡住，无法安全定位。");

        MountainWorkbench.Current.Stop();
        Main.mapFullscreen = false;
        _clock ??= (Main.ActiveWorldFileData.UniqueId, Main.dayTime, Main.time, Main.moonPhase);
        _calmWeather = entry.Calm;
        _buildingWeather = entry.Scene == Scene.SeaBuilding;
        _oceanSurface = entry.OceanSurface;
        _rain = entry.Rain;
        SetSky(entry.Sky);
        OlympusStormSea.ClearBoatImpact();

        float lead = entry.Incident switch
        {
            Incident.SmallSpout or Incident.LargeSpout => 350f,
            Incident.Driftwood or Incident.Sod => 180f,
            _ => 0f,
        };
        OlympusDarkSeaIncidents.Current.SetDevelopmentIncident(entry.Incident, x + lead);
        player.GetModPlayer<OlympusVoyagePlayer>().MoveToDevelopmentView(target, atHelm);
        player.GetModPlayer<OlympusDarkSeaWeather>().SetDevelopmentEvent(entry.Scene switch
        {
            Scene.Squall => true,
            Scene.Breaker => false,
            _ => null,
        });
        if (entry.Scene == Scene.Wake)
            player.GetModPlayer<BoatDriver>().ApplyForce(BoatDriver.BoostSpeed);
        else if (entry.Scene == Scene.Spray)
            OlympusStormSea.HitByBoat(x + 64f, 8f, 5f, 1, .9f, breaksCrest: true);
        return entry.Rain > 0f ? $"{entry.Name}，降雨持续到停止或切换预览。" : entry.Name;
    }

    private string AdjustSpout(Player player, int step, bool offshore)
    {
        var incident = OlympusDarkSeaIncidents.Current;
        if (!_clock.HasValue || !incident.CanAdjustDevelopmentSpout)
            throw new InvalidOperationException("请先启动小型或大型水龙卷预览。");
        float boatX = SpoutBoatX(player);
        incident.AdjustDevelopmentSpout(boatX, step, offshore);
        var readout = ReadSpout(incident.DevelopmentSpoutTarget, boatX);
        return offshore ? $"水龙卷正移向离航线 {readout.offshorePercent}% 的位置。" : $"水龙卷正移向离船 {readout.distanceTiles:0.#} 格的位置。";
    }

    private static float SpoutBoatX(Player player)
    {
        var sailor = player.GetModPlayer<OlympusVoyagePlayer>();
        if (sailor.TryGetEjectedBoat(out var ejected)) return ejected.Deck.X;
        return sailor.TryGetParkedBoat(out float parkedX, out _) ? parkedX : player.Center.X;
    }

    private static SpoutReadout ReadSpout(OlympusDarkSeaIncidents.WaterspoutPosition position, float boatX) =>
        new(MathF.Round(Math.Abs(position.X - boatX) / 16f, 1), (int)MathF.Round(position.Offshore * 100f));

    private static Vector2 DeckPosition(Player player, float x) =>
        new(x - player.width * .5f, OlympusVoyageBoat.DeckWorldY(x) - player.height);

    internal static Vector2 FindOpenWater(Player player, Vector2 center)
    {
        for (int radius = 0; radius <= 12; radius += 2)
        {
            for (int dx = -radius; dx <= radius; dx += 2)
            {
                for (int dy = -radius; dy <= radius; dy += Math.Max(1, radius * 2))
                {
                    Vector2 point = center + new Vector2(dx * 16f, dy * 16f);
                    Point cell = point.ToTileCoordinates();
                    if (!WorldGen.InWorld(cell.X, cell.Y, 2)) continue;
                    Tile tile = Main.tile[cell.X, cell.Y];
                    if (tile.LiquidAmount < 192 || tile.LiquidType != LiquidID.Water) continue;
                    Vector2 topLeft = point - player.Size * .5f;
                    if (!Collision.SolidCollision(topLeft, player.width, player.height)) return topLeft;
                }
            }
        }
        throw new InvalidOperationException("观察位置附近找不到可进入的水域。");
    }

    private static void SetSky(Sky sky)
    {
        (Main.dayTime, Main.time, Main.moonPhase) = sky switch
        {
            Sky.Night => (false, Main.nightLength * .5, 1),
            Sky.FullMoon => (false, Main.nightLength * .5, 0),
            Sky.WaningCrescent => (false, Main.nightLength * .5, 3),
            Sky.WaxingCrescent => (false, Main.nightLength * .5, 5),
            Sky.DawnFog => (true, 1800d, 1),
            Sky.Dusk => (true, Main.dayLength - 1100d, 1),
            _ => (true, Main.dayLength * .5, 1),
        };
    }

    public override void ModifyTimeRate(ref double timeRate, ref double tileUpdateRate, ref double eventUpdateRate)
    {
        if (_clock.HasValue && OlympusDarkSea.Active) timeRate = 0d;
    }

    internal void Stop()
    {
        if (_clock is not { } clock) return;
        _clock = null;
        _calmWeather = false;
        _buildingWeather = false;
        _oceanSurface = null;
        _rain = 0f;
        if (Main.ActiveWorldFileData?.UniqueId != clock.World) return;
        (Main.dayTime, Main.time, Main.moonPhase) = (clock.Day, clock.Time, clock.Moon);
        OlympusDarkSeaIncidents.Current.SetDevelopmentIncident(Incident.None);
        Main.LocalPlayer.GetModPlayer<OlympusDarkSeaWeather>().SetDevelopmentEvent(null);
        OlympusStormSea.ClearBoatImpact();
    }

    public override void PreSaveAndQuit() => Stop();
    public override void OnWorldUnload() => Stop();
    public override void Unload() => Stop();
}
#endif
