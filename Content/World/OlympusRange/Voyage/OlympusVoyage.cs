using System.Diagnostics;
using System.IO;
using Luxcinder.Content.Items.Vehicles;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Functions.Networking;
using ReLogic.Content;
using ReLogic.Graphics;
using SubworldLibrary;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using SpoutStage = Luxcinder.Content.World.OlympusRange.OlympusWaterspoutBoatMotion.Stage;

namespace Luxcinder.Content.World.OlympusRange;
public sealed partial class OlympusVoyage : ModSystem
{
    private const string TextRoot = "Mods.Luxcinder.OlympusVoyage.";
    private const int BoundaryCooldownTicks = 240;
    private const float BoundaryContactTolerance = 1f;
    private const float BoundaryRearmDistance = 6 * 16f;
    private enum Destination { Mainland, CrossingFromMainland, CrossingFromOlympus, Olympus, NemoPoint }
    private enum VoyagePacket : byte
    {
        Depart, RestoreMooring, MooringReady, ArriveFromOlympus, CrossingReady, Helm, WaterspoutPose, EjectedBoat,
        PreparePassage, PassagePrepared, DepartPassage, IslandArrival,
        ResumePassage, PassageLanded, KeepIslandOpen, RecoverPassage, RecoveredPassage, RequestIslandArrival,
        DepartFromBoundary, DepartHarborPassage, MainlandRain
    }

    private long _departure;
    private long _arrival;
    private long _transferAt;
    private long _landedAt;
    private Destination _destination;
    private bool _coveredFrame;
    private int _landingFrames;
    private bool _returnReady;
    private long _returnRequested;
    private int _crossingArrivalAttempts;
    private ulong _boundaryCooldownUntil;
    private bool _mainlandBoundaryLatched;
    private bool _boundaryDeparture;
    private bool _nemoReturnPending;
    private readonly Dictionary<string, Vector2> _mainlandMoorings = new(StringComparer.Ordinal);
    private Guid _mainWorld;
    private Vector2 _returnPosition;
    private Vector2? _developmentMooring;

    internal bool Sailing => _departure != 0;
    private bool SailingToNemoPoint => Sailing && _destination == Destination.NemoPoint;
    private bool RetainsDepartureView => _destination != Destination.NemoPoint;
    private bool Westbound => _destination is Destination.Mainland or Destination.CrossingFromOlympus;

    internal void ScheduleNemoReturn() => _nemoReturnPending = true;

    public override void ClearWorld()
    {
        _mainlandMoorings.Clear();
        _nemoReturnPending = false;
        ClearPassageBuoys();
        ClearPassageWorld();
    }

    public override void Load()
    {
        if (Main.dedServ) return;
        _passageEffect = Request<Effect>("Luxcinder/Assets/Shaders/OlympusPassageScene", AssetRequestMode.AsyncLoad);
        On_Player.QuickMount += QuickMount;
        On_Main.Draw += DrawVoyage;
        On_FilterManager.CanCapture += CaptureDepartureFilter;
        On_FilterManager.EndCapture += RetainFilteredDeparture;
        On_Main.DrawPlayers_BehindNPCs += DrawParkedBoatBeforePlayers;
        On_Main.DrawPlayers_AfterProjectiles += DrawVoyageBoatEffects;
        On_PlayerDrawLayers.DrawPlayer_TransformDrawData += DrawPlayerAtWaterspoutDepth;
    }

    public override void Unload()
    {
        StopPassageAudio();
        On_Player.QuickMount -= QuickMount;
        On_Main.Draw -= DrawVoyage;
        On_FilterManager.CanCapture -= CaptureDepartureFilter;
        On_FilterManager.EndCapture -= RetainFilteredDeparture;
        On_Main.DrawPlayers_BehindNPCs -= DrawParkedBoatBeforePlayers;
        On_Main.DrawPlayers_AfterProjectiles -= DrawVoyageBoatEffects;
        On_PlayerDrawLayers.DrawPlayer_TransformDrawData -= DrawPlayerAtWaterspoutDepth;
        Stop();
    }

    private void QuickMount(On_Player.orig_QuickMount orig, Player player)
    {
        if (OlympusNemoPoint.Active) return;

        var traveler = player.GetModPlayer<OlympusVoyagePlayer>();
        if (traveler.AtHelm)
        {
            if (!Sailing) traveler.DismountBoat();
            return;
        }
        if (!Sailing && traveler.TryBoardHarborBoat()) return;
        if (OlympusBoatItem.IsEquipped(player) && !traveler.CanBoardEquippedBoat()) return;
        orig(player);
    }

    internal static bool CanSail(Player player)
    {
        if ((!Main.dedServ && Main.gameMenu) || !player.active || player.dead) return false;
        Point tile = player.Center.ToTileCoordinates();
        if (OlympusIsland.At(player.Center.X))
            return !player.GetModPlayer<OlympusVoyagePlayer>().SailingToHarbor && OlympusIsland.AtHarbor(tile);

        if (!OlympusMainlandSea.IsEastOcean(tile.X))
            return false;

        // A swimmer can already be below the generated surface height at the ocean.
        for (int y = Math.Max(2, (int)(player.Top.Y / 16f)); y <= tile.Y + 10; y++)
        {
            if (!WorldGen.InWorld(tile.X, y, 2))
                break;

            Tile sea = Main.tile[tile.X, y];
            if (sea.HasTile && Main.tileSolid[sea.TileType]) break;
            if (sea.LiquidAmount >= 128 && sea.LiquidType == LiquidID.Water) return true;
        }
        return false;
    }

#if !LUXCINDER_PRODUCTION
    internal bool BeginDevelopmentCrossing()
    {
        if (Sailing) return false;
        if (SubworldSystem.Current is OlympusMountainIsland)
        {
            BeginPassage(Destination.CrossingFromOlympus);
            return true;
        }
        if (SubworldSystem.IsActive<OlympusIsland>())
        {
            _developmentEntry = true;
            Begin(Destination.CrossingFromOlympus);
            return true;
        }
        if (SubworldSystem.Current != null) return false;
        Player player = Main.LocalPlayer;
        var sailor = player.GetModPlayer<OlympusVoyagePlayer>();
        if (Main.netMode == NetmodeID.SinglePlayer && !sailor.Afloat &&
            OlympusMainlandSea.TryFindShoreBerth(player, out Vector2 berth))
        {
            _developmentMooring = player.position;
            player.RemoveAllGrapplingHooks();
            if (player.mount.Active) player.mount.Dismount(player);
            player.gravDir = 1f;
            sailor.ResumePassage(berth, 1, 0f, -BoatMount.DeckHeightAboveWater, 0f, 0f, null, default);
        }
        _developmentEntry = true;
        Begin(Destination.CrossingFromMainland);
        return true;
    }

    internal bool BeginDevelopmentMountain()
    {
        if (Sailing) return false;
        if (OlympusVoyageSea.Active)
            BeginPassage(Destination.Olympus);
        else if (OlympusDarkSea.LegacyActive)
            Begin(Destination.Olympus);
        else
            return false;
        return true;
    }

    internal bool BeginDevelopmentNemo()
    {
        if (Sailing || SubworldSystem.Current != null) return false;
        _developmentEntry = true;
        Begin(Destination.NemoPoint);
        return true;
    }
#endif

    private void Begin(Destination destination, bool crossedBoundary = false)
    {
        Main.mapFullscreen = false;
        _destination = destination;
        _departure = Stopwatch.GetTimestamp();
        _arrival = _transferAt = _landedAt = 0;
        _coveredFrame = false;
        _landingFrames = 0;
        _returnReady = false;
        _returnRequested = 0;
        _crossingArrivalAttempts = 0;
        if (SailingToNemoPoint) _revealCoverage = 1f;
        if (crossedBoundary)
            _boundaryCooldownUntil = Main.GameUpdateCount + BoundaryCooldownTicks;
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
        {
            UpdatePassageServer();
            return;
        }
        if (Main.gameMenu) return;
        Player player = Main.LocalPlayer;
        if (OlympusNemoPoint.Active && player.active && !player.dead)
        {
            if (_nemoReturnPending)
            {
                _nemoReturnPending = false;
                Stop();
                SubworldSystem.Exit();
                return;
            }
            OlympusNemoPoint.ContinueDive(player);
        }
        if (!Sailing)
        {
            OlympusVoyageBoat.UpdateLanternLights(player);
            if (OlympusMainWorld.Active)
            {
                if (player.active && !player.dead && player.velocity.X > 0f &&
                    player.GetModPlayer<OlympusVoyagePlayer>() is { SailingToHarbor: true } captain)
                    captain.ExpectAchievementLandfall();
                return;
            }
            if (player.active && !player.dead) UpdatePassageRecovery(player);

            if (UpdatePassageApproach(player)) return;

            if (player.active && !player.dead && SubworldSystem.IsActive<OlympusIsland>() &&
                player.GetModPlayer<OlympusVoyagePlayer>().SailingToHarbor &&
                player.Center.X <= OlympusIsland.HarborApproachExitX && player.velocity.X < 0f)
            {
                Begin(Destination.CrossingFromOlympus);
                return;
            }

            if (Main.GameUpdateCount >= _boundaryCooldownUntil && OlympusDarkSea.LegacyActive && player.active && !player.dead &&
                player.GetModPlayer<OlympusVoyagePlayer>().AtHelm)
            {
                int side = OlympusDarkSea.ExitSide(player);
                if (side != 0)
                {
                    Begin(side < 0 ? Destination.Mainland : Destination.Olympus, crossedBoundary: true);
                    return;
                }
            }

            bool inMainland = SubworldSystem.Current == null;
            if (inMainland && player.Center.X < OlympusMainlandSea.GateX - BoundaryRearmDistance)
                _mainlandBoundaryLatched = false;
            if (UpdateMainlandBoundary(player)) return;

            return;
        }

        if (_arrival != 0)
        {
            if (Stopwatch.GetElapsedTime(_arrival).TotalSeconds >= ArrivalRevealSeconds)
                Stop();
            return;
        }
        if (_transferAt == 0)
        {
            if (!player.active || player.dead)
            {
                Stop();
                return;
            }
            if (RetainsDepartureView && (WaitingForPreparedPassage() || WaitingForDepartureView())) return;
            if (!RetainsDepartureView && !_coveredFrame) return;
            if (_continuousPassage)
            {
                UpdateCommittedPassage(player);
                return;
            }
            if (!CanDepart(player))
            {
                _arrival = Stopwatch.GetTimestamp();
                return;
            }
            _transferAt = Stopwatch.GetTimestamp();
            if (!RequestTransfer(player)) Fail();
            return;
        }

        if (_destination == Destination.NemoPoint && player.dead && AtDestination())
        {
            _arrival = Stopwatch.GetTimestamp();
            return;
        }
        if (_landedAt == 0 && AtDestination() && player.active && !player.dead && PrepareLanding(player))
        {
            _landedAt = Stopwatch.GetTimestamp();
            return;
        }
        if (_landedAt == 0 && Stopwatch.GetElapsedTime(_transferAt).TotalSeconds > 25)
            Fail();
        else if (_landingFrames >= 2)
            _arrival = Stopwatch.GetTimestamp();
        else if (_landedAt != 0 && Stopwatch.GetElapsedTime(_landedAt).TotalSeconds > 6)
            Fail();
    }

    internal bool Leaving(Player player) => !_continuousPassage && Sailing && _arrival == 0 && player.whoAmI == Main.myPlayer;

    private void Stop()
    {
        ReleasePassageFrame();
        _passageScreenFeet = null;
        if (_developmentMooring is Vector2 original && _landedAt == 0 && !Main.gameMenu &&
            SubworldSystem.Current == null && Main.LocalPlayer is { active: true, dead: false } developer)
        {
            developer.GetModPlayer<OlympusVoyagePlayer>().SetHelm(false);
            MoveToMooring(developer, original);
        }
        _developmentMooring = null;
        if (_boundaryDeparture && SubworldSystem.Current == null) _mainlandBoundaryLatched = false;
        if (_destination is Destination.Mainland or Destination.Olympus)
            _boundaryCooldownUntil = Main.GameUpdateCount + BoundaryCooldownTicks;
        _departure = _arrival = _transferAt = _landedAt = 0;
        _returnRequested = 0;
        _crossingArrivalAttempts = 0;
        _landingFrames = 0;
        _coveredFrame = _returnReady = false;
        if (!_continuousPassage && !Main.dedServ && Main.LocalPlayer is { active: true } player)
        {
            OlympusVoyagePlayer boat = player.GetModPlayer<OlympusVoyagePlayer>();
            if (!OlympusIsland.Active || !boat.SailingToHarbor)
                player.GetModPlayer<BoatDriver>().ResetMotion();
        }
        _continuousPassage = _developmentEntry = _boundaryDeparture = false;
        _passageWake = null;
        _passageSpeed = _sourceRoll = 0f;
        _passageWeather = null;
        _passageId = 0;
        StopPassageAudio();
    }

    private void Fail()
    {
        _arrival = Stopwatch.GetTimestamp();
        ShowUnavailable();
    }

    private void ShowUnavailable()
    {
        if (!OlympusIsland.Active && !OlympusDarkSea.LegacyActive)
            Main.NewText(Language.GetTextValue(TextRoot + "Unavailable"), Color.LightSkyBlue);
    }
}
