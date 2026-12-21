using System.Diagnostics;
using System.IO;
using Luxcinder.Content.Items.Vehicles;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Functions.Networking;
using ReLogic.Graphics;
using SubworldLibrary;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using SpoutStage = Luxcinder.Content.World.OlympusRange.OlympusWaterspoutBoatMotion.Stage;

namespace Luxcinder.Content.World.OlympusRange;

public sealed partial class OlympusVoyage
{
    private bool PrepareLanding(Player player)
    {
        if (_continuousPassage) return PreparePassageLanding(player);

        if (_destination == Destination.NemoPoint)
        {
            OlympusNemoPoint.StartDive(player);
            return true;
        }

        if (_developmentEntry && OlympusDarkSea.VoyageActive && TryFindPassageBerth(player, _destination, out Vector2 berth))
        {
            player.GetModPlayer<OlympusVoyagePlayer>().ResumePassage(berth, 1, 0f, -BoatMount.DeckHeightAboveWater,
                0f, 0f, null, default);
            return true;
        }

        if (_destination == Destination.Olympus)
        {
            var sailor = player.GetModPlayer<OlympusVoyagePlayer>();
            sailor.StartHarborApproach();
            if (!_developmentEntry)
                sailor.ExpectAchievementLandfall();
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
            return true;
        }

        if (Main.netMode == NetmodeID.MultiplayerClient && Westbound)
        {
            if (_returnReady) return true;
            if (_returnRequested == 0)
            {
                _returnRequested = Stopwatch.GetTimestamp();
                SendVoyage(_destination == Destination.Mainland ? VoyagePacket.RestoreMooring : VoyagePacket.ArriveFromOlympus);
                return false;
            }
            double waiting = Stopwatch.GetElapsedTime(_returnRequested).TotalSeconds;
            if (_destination == Destination.CrossingFromOlympus && waiting >= 1 && _crossingArrivalAttempts < 2)
            {
                _crossingArrivalAttempts++;
                _returnRequested = Stopwatch.GetTimestamp();
                SendVoyage(VoyagePacket.ArriveFromOlympus);
                return false;
            }
            if (waiting < 3) return false;
            ShowUnavailable();
            return true;
        }

        if (_destination == Destination.CrossingFromOlympus)
            MoveToMooring(player, OlympusDarkSea.EastBoatPosition(player));
        else if (_destination == Destination.Mainland && Main.ActiveWorldFileData.UniqueId == _mainWorld &&
            !Collision.SolidCollision(_returnPosition, player.width, player.height))
            MoveToMooring(player, _returnPosition);
        return true;
    }

    private bool CanDepart(Player player) => player.active && !player.dead && (_destination switch
    {
        Destination.Mainland or Destination.Olympus => OlympusDarkSea.Active,
        Destination.NemoPoint => _developmentEntry || CanCrossMainlandBoundary(player) && !OlympusBoatItem.IsCarried(player),
        Destination.CrossingFromMainland => SubworldSystem.Current == null &&
            (_boundaryDeparture ? CanCrossMainlandBoundary(player) && OlympusBoatItem.IsCarried(player) :
                _developmentEntry || player.GetModPlayer<OlympusVoyagePlayer>().Afloat),
        _ => _developmentEntry || CanSail(player) || OlympusIsland.Active && player.GetModPlayer<OlympusVoyagePlayer>().SailingToHarbor
    });

    // Match both clamps in Player.BordersMovement and the normal player update.
    private static float PlayerEdgePadding => Math.Max(640f, Lighting.OffScreenTiles * 16f);
    internal static float EastBoundary => Main.rightWorld - PlayerEdgePadding - 32f;

    private static bool AtMainlandBoundary(Player player) =>
        player.Right.X >= EastBoundary - BoundaryContactTolerance;

    private static bool CanCrossMainlandBoundary(Player player, float tolerance = BoundaryContactTolerance) =>
        player.active && !player.dead && OlympusMainlandSea.NearGate(player) && player.Right.X >= EastBoundary - tolerance &&
        (!player.GetModPlayer<OlympusVoyagePlayer>().AtHelm || OlympusMainlandSea.TryGetRiderWaterline(player, out _));

    internal static int WorldBoundarySide(Player player)
    {
        float westBoundary = Main.leftWorld + PlayerEdgePadding + 16f;
        if (player.Left.X <= westBoundary + BoundaryContactTolerance)
            return -1;
        return AtMainlandBoundary(player) ? 1 : 0;
    }

    private bool RequestTransfer(Player player)
    {
        if (_continuousPassage) return SubmitPassage(player);

        switch (_destination)
        {
            case Destination.Mainland:
                SubworldSystem.Exit();
                return true;
            case Destination.Olympus:
                return SubworldSystem.Enter<OlympusIsland>();
            case Destination.CrossingFromOlympus:
                return SubworldSystem.Enter<OlympusDarkSea>();
            default:
                if (Main.netMode == NetmodeID.MultiplayerClient)
                {
                    if (_boundaryDeparture) SendPassageRequest(VoyagePacket.DepartFromBoundary, 0);
                    else SendVoyage(VoyagePacket.Depart);
                    return true;
                }
                if (_destination == Destination.NemoPoint) return SubworldSystem.Enter<OlympusNemoPoint>();
                _mainWorld = Main.ActiveWorldFileData.UniqueId;
                _returnPosition = _developmentMooring ?? player.position;
                if (_developmentEntry && !IsLegacyRoute())
                {
                    Subworld target = MainlandVoyageTarget;
                    GetInstance<OlympusPassagePreloader>().BeforeDeparture(target);
                    return SubworldSystem.Enter(target.FullName);
                }
                return SubworldSystem.Enter<OlympusDarkSea>();
        }
    }

    private bool AtDestination() => _destination switch
    {
        Destination.Mainland => SubworldSystem.Current == null,
        Destination.Olympus => _continuousPassage ? SubworldSystem.Current is OlympusMountainIsland : OlympusIsland.Active,
        Destination.CrossingFromOlympus => _continuousPassage ? OlympusVoyageSea.Active : OlympusDarkSea.LegacyActive,
        Destination.NemoPoint => OlympusNemoPoint.Active,
        _ => _continuousPassage ? OlympusDarkSea.VoyageActive : OlympusDarkSea.Active
    };

    private static void SendToMooring(Player player, Vector2 position)
    {
        RemoteClient.CheckSection(player.whoAmI, position);
        MoveToMooring(player, position);
        NetMessage.SendData(MessageID.TeleportEntity, number: 0, number2: player.whoAmI,
            number3: position.X, number4: position.Y, number5: TeleportationStyleID.RodOfDiscord);
    }

    private static void MoveToMooring(Player player, Vector2 position)
    {
        player.Teleport(position, TeleportationStyleID.RodOfDiscord);
        player.velocity = Vector2.Zero;
        player.fallStart = (int)(position.Y / 16f);
    }
}
