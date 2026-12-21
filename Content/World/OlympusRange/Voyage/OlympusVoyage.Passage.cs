using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using Luxcinder.Configs;
using Luxcinder.Content.Items.Vehicles;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework.Audio;
using ReLogic.Content;
using SubworldLibrary;
using Terraria.ModLoader.IO;
using Terraria.Net.Sockets;
using Terraria.Utilities;

namespace Luxcinder.Content.World.OlympusRange;
public sealed partial class OlympusVoyage
{
    private static float SeaWestGateX => (OlympusMainWorld.SeaStart + OlympusConnectedIsland.GateTileX) * 16f;
    private const float MountainWestGateX = OlympusMountainIsland.WestGateTileX * 16f;
    private const double PassageCloseSeconds = .68;
    private const double PassageRevealSeconds = .34;
    private const double SailingForegroundRevealSeconds = .48;
    private const double SailingSkyRevealSeconds = .95;
    private const double PrepareLifetime = 5d;

    private sealed class Passage(long id, float speed, Vector2 mooring = default, ISocket socket = null,
        string sailor = null, Destination route = Destination.CrossingFromMainland)
    {
        internal readonly long Id = id;
        internal readonly float Speed = speed;
        internal readonly Vector2 Mooring = mooring;
        internal readonly ISocket Socket = socket;
        // The random passage ID is the recovery credential. The name is checked again on reconnect.
        internal readonly string Sailor = sailor;
        internal readonly Destination Route = route;
        internal (Subworld World, long Id, float Speed, Destination Route)? Arrival;
        internal long ReturnId;
        internal float ReturnSpeed;
        internal (bool Safe, Vector2 Berth)? Landing;
    }

    private readonly Dictionary<int, Passage> _passages = [];
    private readonly Dictionary<long, (Passage Passage, long DisconnectedAt)> _disconnectedPassages = [];
    private long _prepareSentAt;
    private long _preparedAt;
    private bool _preparedContinuous;
    private bool _seaWestGateLatched;
    private bool _harborGateLatched;
    private bool _continuousPassage;
    private bool _developmentEntry;
    private long _passageId;
    private bool _prepareReceived;
    private Vector2 _mainlandBerth;
    private float _passageSpeed;
    private Vector2 _sourceSurface;
    private float _sourceDeckOffset;
    private float _sourceRoll;
    private float _sourceThrust;
    private BoatWaterWake _passageWake;
    private (bool Day, double Time, int Moon) _passageClock;
    private TagCompound _passageWeather;
    private Vector2? _passageScreenFeet;
    private float _revealCoverage;
    private Asset<SoundEffect> _passageWash;
    private SoundEffectInstance _passageLoop;
    private long _recoveryRequestedAt;
    private long _recoveryId;
    private int _recoveryAttempts;

    private bool PassagePrepared => _preparedAt != 0 && Stopwatch.GetElapsedTime(_preparedAt).TotalSeconds < PrepareLifetime;
    private bool RevealsSailingSky => _continuousPassage && _landedAt != 0 && HasPassageFrame &&
        _passageHorizon.HasValue && _passageEffect?.IsLoaded == true;
    private double ArrivalRevealSeconds => RevealsSailingSky ? SailingSkyRevealSeconds : PassageRevealSeconds;
    private bool LegacyRouteReady() => Main.netMode == NetmodeID.SinglePlayer
        ? IsLegacyRoute() : _prepareReceived && !_preparedContinuous;

    private Guid _routeWorld;
    private bool _legacyRoute;

    internal static Subworld MainlandVoyageTarget => LuxcinderWorldGenConfig.Instance.UseConnectedOlympusWithLegacySaves
        ? GetInstance<OlympusConnectedIsland>() : GetInstance<OlympusVoyageSea>();

    internal bool IsLegacyRoute()
    {
        if (LuxcinderWorldGenConfig.Instance.UseConnectedOlympusWithLegacySaves)
        {
            _routeWorld = Guid.Empty;
            return false;
        }
        var world = Main.ActiveWorldFileData;
        if (_routeWorld == world.UniqueId) return _legacyRoute;

        _routeWorld = world.UniqueId;
        bool cloud = world.IsCloudSave;
        string directory = Path.Combine(cloud ? Main.CloudWorldPath : Main.WorldPath, world.UniqueId.ToString());
        _legacyRoute = !HasSave(GetInstance<OlympusVoyageSea>()) && !HasSave(GetInstance<OlympusConnectedIsland>()) &&
            (HasSave(GetInstance<OlympusDarkSea>()) || HasSave(GetInstance<OlympusIsland>()));
        return _legacyRoute;

        bool HasSave(Subworld worldType)
        {
            string path = Path.Combine(directory, worldType.FileName + ".wld");
            return FileUtilities.Exists(path, cloud) || FileUtilities.Exists(path + ".bak", cloud) ||
                FileUtilities.Exists(Path.ChangeExtension(path, ".twld"), cloud);
        }
    }

    private bool UpdatePassageApproach(Player player)
    {
        if (!player.active || player.dead) return false;
        var traveler = player.GetModPlayer<OlympusVoyagePlayer>();
        if (OlympusDarkSea.VoyageActive)
        {
            if (player.Center.X > SeaWestGateX + BoundaryRearmDistance) _seaWestGateLatched = false;
            if (!_seaWestGateLatched && traveler.AtHelm && !traveler.BoatAirborne &&
                player.Center.X <= SeaWestGateX && player.velocity.X < -.25f)
            {
                _seaWestGateLatched = true;
                BeginPassage(Destination.Mainland);
                return true;
            }
        }

        if (TryGetHarborGate(out Destination harbor, out float gate, out int heading))
        {
            float distance = (player.Center.X - gate) * heading;
            if (distance < -BoundaryRearmDistance) _harborGateLatched = false;
            if (_harborGateLatched || !traveler.AtHelm || traveler.BoatAirborne || distance < 0f ||
                player.velocity.X * heading <= .25f) return false;

            _harborGateLatched = true;
            BeginPassage(harbor);
            return true;
        }

        if (SubworldSystem.Current != null || !traveler.Afloat || !OlympusMainlandSea.NearGate(player)) return false;
        if (Main.netMode == NetmodeID.MultiplayerClient && !_prepareReceived) PrepareMainlandPassage();

        if (_mainlandBoundaryLatched || player.Center.X < OlympusMainlandSea.GateX ||
            (player.velocity.X <= .05f && player.GetModPlayer<BoatDriver>().Steering <= 0))
            return false;

        _mainlandBoundaryLatched = true;
        if (LegacyRouteReady()) Begin(Destination.CrossingFromMainland);
        else BeginPassage(Destination.CrossingFromMainland);
        return true;
    }

    private static bool TryGetHarborGate(out Destination destination, out float gate, out int heading)
    {
        destination = Destination.Olympus;
        gate = OlympusVoyageSea.EastGateTileX * 16f;
        heading = 1;
        if (OlympusVoyageSea.Active) return true;
        if (SubworldSystem.Current is not OlympusMountainIsland) return false;

        destination = Destination.CrossingFromOlympus;
        gate = MountainWestGateX;
        heading = -1;
        return true;
    }

    private bool UpdateMainlandBoundary(Player player)
    {
        if (_mainlandBoundaryLatched || !CanCrossMainlandBoundary(player)) return false;

        bool hasBoat = OlympusBoatItem.IsCarried(player);
        _mainlandBoundaryLatched = _boundaryDeparture = true;
        if (!hasBoat)
            Begin(Destination.NemoPoint);
        else if (LegacyRouteReady())
            Begin(Destination.CrossingFromMainland);
        else
            BeginPassage(Destination.CrossingFromMainland);
        return true;
    }

    private void PrepareMainlandPassage()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient &&
            (_prepareSentAt == 0 || Stopwatch.GetElapsedTime(_prepareSentAt).TotalSeconds >= 1.5d))
        {
            _prepareSentAt = Stopwatch.GetTimestamp();
            SendVoyage(VoyagePacket.PreparePassage);
        }
    }

    private void BeginPassage(Destination destination)
    {
        _continuousPassage = true;
        _passageId = Math.Max(1, BitConverter.ToInt64(RandomNumberGenerator.GetBytes(sizeof(long))) & long.MaxValue);
        _passageWash ??= Request<SoundEffect>("Luxcinder/Assets/Sounds/OlympusDarkSea/Boat/HullWash", AssetRequestMode.AsyncLoad);
        Begin(destination);
        CaptureDeparture(Main.LocalPlayer);
    }

    private Subworld PassageTarget() => _destination switch
    {
        Destination.Olympus => GetInstance<OlympusMountainIsland>(),
        Destination.CrossingFromOlympus => GetInstance<OlympusVoyageSea>(),
        _ => MainlandVoyageTarget
    };

    private bool WaitingForPreparedPassage()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || _captureRequestedAt != 0 || _destination == Destination.Mainland)
            return false;
        bool developmentCrossing = _developmentEntry && _destination == Destination.CrossingFromMainland && !IsLegacyRoute();
        return (_continuousPassage || developmentCrossing) &&
            GetInstance<OlympusPassagePreloader>().IsPreparing(PassageTarget());
    }

    private void UpdateCommittedPassage(Player player)
    {
        _transferAt = Stopwatch.GetTimestamp();
        if (!SubmitPassage(player)) Fail();
    }

    private void CaptureDeparture(Player player)
    {
        var sailor = player.GetModPlayer<OlympusVoyagePlayer>();
        var driver = player.GetModPlayer<BoatDriver>();
        float water = sailor.MainlandWaterline ?? OlympusVoyageBoat.DefaultWaterline;
        if (_boundaryDeparture && !sailor.MainlandWaterline.HasValue)
            water = OlympusMainlandSea.TryFindShoreBerth(player, out Vector2 berth) ? berth.Y : player.Bottom.Y;
        _sourceSurface = new Vector2(player.Center.X, water);
        _sourceDeckOffset = _boundaryDeparture ? -BoatMount.DeckHeightAboveWater : player.Bottom.Y - water;
        _sourceRoll = driver.Roll;
        _sourceThrust = driver.Thrust;
        _passageWake = sailor.WaterWake;
        float heading = Westbound ? -1f : 1f;
        _passageSpeed = heading * Math.Clamp(heading * player.velocity.X, .5f, BoatDriver.BoostSpeed);
        _passageClock = (Main.dayTime, Main.time, Main.moonPhase);
        _passageWeather = OlympusDarkSea.CaptureVoyageWeather();
    }

    private bool SubmitPassage(Player player)
    {
        var sailor = player.GetModPlayer<OlympusVoyagePlayer>();

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            sailor.RememberPassage(_passageId, _destination != Destination.CrossingFromMainland);
            if (_destination == Destination.Mainland)
                SubworldSystem.Exit();
            else if (_destination is Destination.Olympus or Destination.CrossingFromOlympus)
                SendPassageRequest(VoyagePacket.DepartHarborPassage, _passageId, speed: _passageSpeed);
            else if (_boundaryDeparture)
                SendPassageRequest(VoyagePacket.DepartFromBoundary, _passageId);
            else
                SendPassageRequest(VoyagePacket.DepartPassage, _passageId, speed: _passageSpeed);
            return true;
        }

        if (_destination == Destination.Mainland)
        {
            SubworldSystem.Exit();
            return true;
        }

        if (_destination == Destination.CrossingFromMainland)
        {
            _mainWorld = Main.ActiveWorldFileData.UniqueId;
            _mainlandBerth = _sourceSurface;
        }

        Subworld target = PassageTarget();
        GetInstance<OlympusPassagePreloader>().BeforeDeparture(target);
        return SubworldSystem.Enter(target.FullName);
    }

    private bool PreparePassageLanding(Player player)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (_returnReady) return true;
            if (_returnRequested == 0 || Stopwatch.GetElapsedTime(_returnRequested).TotalSeconds >= 1d)
            {
                _returnRequested = Stopwatch.GetTimestamp();
                SendPassageRequest(VoyagePacket.ResumePassage, _passageId,
                    player.GetModPlayer<OlympusVoyagePlayer>().OutboundPassage, _passageSpeed);
            }
            return false;
        }

        (Main.dayTime, Main.time, Main.moonPhase) = _passageClock;
        OlympusDarkSea.RestoreVoyageWeather(_passageWeather);
        Vector2 berth = default;
        bool safe = _destination == Destination.Mainland
            ? Main.ActiveWorldFileData.UniqueId == _mainWorld && OlympusMainlandSea.TryFindReturn(player, _mainlandBerth, out berth) ||
                OlympusMainlandSea.TryFindShoreBerth(player, out berth)
            : TryFindPassageBerth(player, _destination, out berth);
        if (safe)
            LandPassage(player, berth, _passageSpeed);
        else
            ShowUnavailable();
        return true;
    }

    private static bool TryFindPassageBerth(Player player, Destination destination, out Vector2 berth)
    {
        var (gateTileX, waterTileY, direction) = destination switch
        {
            Destination.Olympus => (OlympusMountainIsland.WestGateTileX, OlympusIsland.SeaLevel, 1),
            Destination.CrossingFromOlympus => (OlympusVoyageSea.EastGateTileX, OlympusDarkSea.WaterY, -1),
            _ => (OlympusConnectedIsland.GateTileX, OlympusDarkSea.WaterY, 1)
        };
        float waterline = waterTileY * 16f;
        for (int offset = 6; offset <= 54; offset += 2)
        {
            float x = (gateTileX + direction * offset) * 16f;
            if (!OlympusDarkSeaWaterDepth.OpenWater(x - BoatMount.HullHalfWidth, waterline + 20f, waterTileY: waterTileY) ||
                !OlympusDarkSeaWaterDepth.OpenWater(x + BoatMount.HullHalfWidth, waterline + 20f, waterTileY: waterTileY))
                continue;

            var hull = new Vector2(x - BoatMount.HullHalfWidth, waterline - 16f);
            var rider = new Vector2(x - player.width * .5f, waterline - Player.defaultHeight - 24f);
            if (!Collision.SolidCollision(hull, (int)(2f * BoatMount.HullHalfWidth), 32) &&
                !Collision.SolidCollision(rider, player.width, Player.defaultHeight + 8))
            {
                berth = new Vector2(x, waterline);
                return true;
            }
        }
        berth = default;
        return false;
    }

    private void LandPassage(Player player, Vector2 berth, float speed)
    {
        int facing = Westbound ? -1 : 1;
        var sailor = player.GetModPlayer<OlympusVoyagePlayer>();
        sailor.ResumePassage(berth, facing, speed, _sourceDeckOffset, _sourceRoll,
            _sourceThrust, _passageWake, _sourceSurface);
        if (_destination == Destination.Olympus && !_developmentEntry)
            sailor.ExpectAchievementLandfall();
        _mainlandBoundaryLatched = _destination == Destination.Mainland;
        _seaWestGateLatched = _destination == Destination.CrossingFromMainland;
        _harborGateLatched = false;
    }

    private void ClearPassageWorld()
    {
        if (!Main.dedServ) return;
        _passages.Clear();
        _disconnectedPassages.Clear();
    }
}
