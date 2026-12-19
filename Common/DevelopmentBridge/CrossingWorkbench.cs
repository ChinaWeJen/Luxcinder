#if !LUXCINDER_PRODUCTION
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Content.World.OlympusRange;
using SubworldLibrary;
using Terraria.ModLoader;
using Incident = Luxcinder.Content.World.OlympusRange.OlympusCrossingIncidents.Incident;

namespace Luxcinder.DevelopmentBridge;

internal sealed class CrossingWorkbench : ModSystem
{
    private enum Scene { Surface, Squall, Breaker, Wake, Spray, Shallows, Seep, Trench, FloatingRuin, SunkenRuin }
    private enum Sky { Noon, Night, FullMoon, WaningCrescent, WaxingCrescent, DawnFog, Dusk }

    private sealed record Entry(string Id, string Name, string Group, float LayoutX = 300f,
        Sky Sky = Sky.Noon, Scene Scene = Scene.Surface, Incident Incident = Incident.None);
    private sealed record SpoutReadout(float distanceTiles, int offshorePercent);

    private static readonly Entry[] Entries =
    [
        new("clear", "晴海与海面倒影", "天气", 144f),
        new("coastal-fog", "沿岸海雾", "天气", 82f),
        new("storm", "白天风暴雨带", "天气"),
        new("night-rain", "夜间暴雨与船灯", "天气", Sky: Sky.Night),
        new("full-moon-fog", "满月海雾", "天气", 144f, Sky.FullMoon),
        new("waning-fog", "残月海雾", "天气", 144f, Sky.WaningCrescent),
        new("waxing-fog", "娥眉月海雾", "天气", 144f, Sky.WaxingCrescent),
        new("dawn-fog", "黎明残雾", "天气", 144f, Sky.DawnFog),
        new("dusk", "黄昏风暴雨带", "天气", Sky: Sky.Dusk),
        new("squall", "飑风与雷电", "天气", Scene: Scene.Squall),
        new("breaker", "横向破浪", "天气", OlympusCrossingWeather.BreakerX, Scene: Scene.Breaker),
        new("typhoon", "台风、风眼与巨浪", "天气", Incident: Incident.Typhoon),
        new("small-spout", "小型水龙卷", "天气", Incident: Incident.SmallSpout),
        new("large-spout", "大型水龙卷", "天气", Incident: Incident.LargeSpout),
        new("wake", "船尾迹与水花", "效果", 185f, Scene: Scene.Wake),
        new("spray", "船首碎浪与飞沫", "效果", Scene: Scene.Spray),
        new("driftwood", "漂流树木", "效果", 192f, Incident: Incident.Driftwood),
        new("sod", "漂流草甸", "效果", 192f, Incident: Incident.Sod),
        new("shallows", "浅海光束与鱼群", "效果", 114f, Scene: Scene.Shallows),
        new("seep", "海底冷泉与气泡", "效果", Scene: Scene.Seep),
        new("trench", "深海黑暗与深海恐惧", "效果", Scene: Scene.Trench),
        new("floating-ruin", "查看漂浮遗迹", "建筑", Scene: Scene.FloatingRuin),
        new("sunken-ruin", "查看沉水遗迹", "建筑", Scene: Scene.SunkenRuin),
    ];

    private (Guid World, bool Day, double Time, int Moon)? _clock;

    internal static CrossingWorkbench Current => ModContent.GetInstance<CrossingWorkbench>();
    internal static bool Previewing => Current?._clock.HasValue == true;

    internal object Catalog() => new
    {
        active = OlympusCrossing.Active,
        canEnter = SubworldSystem.Current == null,
        previewing = _clock.HasValue,
        spout = _clock.HasValue && OlympusCrossingIncidents.Current.CanAdjustDevelopmentSpout
            ? ReadSpout(OlympusCrossingIncidents.Current.SpoutPosition, SpoutBoatX(Main.LocalPlayer)) : null,
        entries = Entries.Select(entry => new { id = entry.Id, name = entry.Name, group = entry.Group }),
    };

    internal string Run(string id, Player player)
    {
        var voyage = ModContent.GetInstance<OlympusVoyage>();
        if (id == "enter")
        {
            if (!voyage.BeginDevelopmentCrossing())
                throw new InvalidOperationException("请从主世界发起渡海，或等待当前航行转场完成。");
            return "正在进入渡海区。";
        }
        if (!OlympusCrossing.Active || voyage.Sailing)
            throw new InvalidOperationException("请在渡海区内使用，并等待航行转场完成。");
        if (id == "stop")
        {
            Stop();
            return "已恢复渡海区的自然时间与天气。";
        }
        if (id is "spout-x-closer" or "spout-x-farther" or "spout-depth-closer" or "spout-depth-farther")
        {
            bool offshore = id is "spout-depth-closer" or "spout-depth-farther";
            int step = id is "spout-x-closer" or "spout-depth-closer" ? -1 : 1;
            return AdjustSpout(player, step, offshore);
        }

        Entry entry = Entries.FirstOrDefault(candidate => candidate.Id == id)
            ?? throw new ArgumentException("无效的渡海区调试项目。");
        Vector2 target;
        bool atHelm = true;
        float x = OlympusCrossing.FromLayoutX(entry.LayoutX) * 16f;
        switch (entry.Scene)
        {
            case Scene.FloatingRuin:
            case Scene.SunkenRuin:
                bool submerged = entry.Scene == Scene.SunkenRuin;
                var encounters = ModContent.GetInstance<OlympusCrossingEncounters>();
                Point origin = encounters.LocateForDevelopment(submerged)
                    ?? throw new InvalidOperationException("遗迹的候选位置被占用，无法在当前渡海区生成。");
                if (submerged)
                {
                    target = FindOpenWater(player, new Vector2((origin.X - 8) * 16f, (origin.Y + 7) * 16f));
                    atHelm = false;
                }
                else
                {
                    float left = (origin.X - 9) * 16f;
                    float right = (origin.X + OlympusCrossingRuinPlans.Floating.Width + 9) * 16f;
                    target = DeckPosition(player, left);
                    if (Collision.SolidCollision(target, player.width, player.height))
                        target = DeckPosition(player, right);
                }
                break;
            case Scene.Shallows:
            case Scene.Seep:
            case Scene.Trench:
                int tileX = entry.Scene == Scene.Seep ? OlympusCrossing.SeepSites[0] : (int)(x / 16f);
                int floor = OlympusCrossing.SeaFloorY(tileX);
                int tileY = entry.Scene switch
                {
                    Scene.Shallows => OlympusCrossing.WaterY + 13,
                    Scene.Seep => floor - 5,
                    _ => Math.Min(OlympusCrossing.WaterY + OlympusCrossingShark.DeepWaterDepth + 32, floor - 9),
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

        Main.mapFullscreen = false;
        _clock ??= (Main.ActiveWorldFileData.UniqueId, Main.dayTime, Main.time, Main.moonPhase);
        SetSky(entry.Sky);
        OlympusStormSea.ClearBoatImpact();
        player.GetModPlayer<OlympusVoyagePlayer>().MoveToDevelopmentView(target, atHelm);

        float lead = entry.Incident switch
        {
            Incident.SmallSpout or Incident.LargeSpout => 350f,
            Incident.Driftwood or Incident.Sod => 180f,
            _ => 0f,
        };
        OlympusCrossingIncidents.Current.SetDevelopmentIncident(entry.Incident, x + lead);
        player.GetModPlayer<OlympusCrossingWeather>().SetDevelopmentEvent(entry.Scene switch
        {
            Scene.Squall => true,
            Scene.Breaker => false,
            _ => null,
        });
        if (entry.Scene == Scene.Wake)
            player.GetModPlayer<BoatDriver>().ApplyForce(BoatDriver.BoostSpeed);
        else if (entry.Scene == Scene.Spray)
            OlympusStormSea.HitByBoat(x + 64f, 8f, 5f, 1, .9f, breaksCrest: true);
        return entry.Name;
    }

    private string AdjustSpout(Player player, int step, bool offshore)
    {
        var incident = OlympusCrossingIncidents.Current;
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

    private static SpoutReadout ReadSpout(OlympusCrossingIncidents.WaterspoutPosition position, float boatX) =>
        new(MathF.Round(Math.Abs(position.X - boatX) / 16f, 1), (int)MathF.Round(position.Offshore * 100f));

    private static Vector2 DeckPosition(Player player, float x) =>
        new(x - player.width * .5f, OlympusVoyageBoat.DeckWorldY(x) - player.height);

    private static Vector2 FindOpenWater(Player player, Vector2 center)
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
        if (_clock.HasValue && OlympusCrossing.Active) timeRate = 0d;
    }

    internal void Stop()
    {
        if (_clock is not { } clock) return;
        _clock = null;
        if (Main.ActiveWorldFileData?.UniqueId != clock.World) return;
        (Main.dayTime, Main.time, Main.moonPhase) = (clock.Day, clock.Time, clock.Moon);
        OlympusCrossingIncidents.Current.SetDevelopmentIncident(Incident.None);
        Main.LocalPlayer.GetModPlayer<OlympusCrossingWeather>().SetDevelopmentEvent(null);
        OlympusStormSea.ClearBoatImpact();
    }

    public override void PreSaveAndQuit() => Stop();
    public override void OnWorldUnload() => Stop();
    public override void Unload() => Stop();
}
#endif
