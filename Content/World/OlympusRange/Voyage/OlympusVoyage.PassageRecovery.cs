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
    private void ResumeServerPassage(Player player, long id, long outbound, float reportedSpeed)
    {
        int slot = player.whoAmI;
        bool mainland = SubworldSystem.Current == null;
        if (!_passages.TryGetValue(slot, out Passage passage) || !mainland && passage.Id != id)
        {
            if ((OlympusDarkSea.VoyageActive || SubworldSystem.Current is OlympusMountainIsland) && id > 0)
                SendPassageBridge(VoyagePacket.RequestIslandArrival, slot, id, 0f);
            return;
        }
        if (mainland)
        {
            if (id <= 0 || passage.Id != outbound || !ReferenceEquals(Netplay.Clients[slot].Socket, passage.Socket) ||
                passage.ReturnId != 0 && passage.ReturnId != id) return;
            if (passage.ReturnId == 0)
            {
                passage.ReturnId = id;
                passage.ReturnSpeed = float.IsFinite(reportedSpeed) ? Math.Clamp(reportedSpeed, -BoatDriver.BoostSpeed, 0f) : 0f;
            }
        }
        else if (!IsPassageArrivalWorld(passage.Route) || passage.Id != id) return;

        float speed = mainland ? passage.ReturnSpeed : passage.Speed;
        if (passage.Landing == null)
        {
            bool found = mainland ? OlympusMainlandSea.TryFindReturn(player, passage.Mooring, out Vector2 target) ||
                OlympusMainlandSea.TryFindShoreBerth(player, out target)
                : TryFindPassageBerth(player, passage.Route, out target);
            if (found)
            {
                RemoteClient.CheckSection(slot, target);
                int direction = mainland || passage.Route == Destination.CrossingFromOlympus ? -1 : 1;
                player.GetModPlayer<OlympusVoyagePlayer>().ResumePassage(target, direction, speed,
                    -BoatMount.DeckHeightAboveWater, 0f, 0f, null, default);
                NetMessage.SendData(MessageID.PlayerControls, ignoreClient: slot, number: slot);
            }
            passage.Landing = (found, target);
        }

        var (safe, berth) = passage.Landing.Value;
        var packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Olympus_Voyage);
        packet.Write((byte)VoyagePacket.PassageLanded);
        packet.Write(id);
        packet.Write(safe);
        if (safe)
        {
            packet.WriteVector2(berth);
            packet.Write(speed);
        }
        packet.Send(slot);
    }

    private void UpdatePassageRecovery(Player player)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || SubworldSystem.Current != null) return;
        var sailor = player.GetModPlayer<OlympusVoyagePlayer>();
        long id = sailor.RecoverablePassage;
        if (_recoveryId != id)
        {
            _recoveryId = id;
            _recoveryAttempts = 0;
            _recoveryRequestedAt = 0;
        }
        if (id == 0 || _recoveryRequestedAt != 0 && Stopwatch.GetElapsedTime(_recoveryRequestedAt).TotalSeconds < 1d) return;
        if (_recoveryAttempts >= 5)
        {
            sailor.ConfirmPassage();
            _recoveryAttempts = 0;
            return;
        }
        _recoveryRequestedAt = Stopwatch.GetTimestamp();
        _recoveryAttempts++;
        SendPassageRequest(VoyagePacket.RecoverPassage, id, sailor.OutboundPassage);
    }

    private void RecoverServerPassage(Player player, long id, long outbound)
    {
        if (SubworldSystem.Current != null ||
            !(_disconnectedPassages.TryGetValue(id, out var recovery) || _disconnectedPassages.TryGetValue(outbound, out recovery)) ||
            !string.Equals(recovery.Passage.Sailor, player.name, StringComparison.Ordinal)) return;

        _disconnectedPassages.Remove(id);
        _disconnectedPassages.Remove(outbound);
        bool safe = OlympusMainlandSea.TryFindReturn(player, recovery.Passage.Mooring, out Vector2 berth) ||
            OlympusMainlandSea.TryFindShoreBerth(player, out berth);
        if (safe)
        {
            RemoteClient.CheckSection(player.whoAmI, berth);
            player.GetModPlayer<OlympusVoyagePlayer>().ResumePassage(berth, -1, 0f, -BoatMount.DeckHeightAboveWater,
                0f, 0f, null, default);
            NetMessage.SendData(MessageID.PlayerControls, ignoreClient: player.whoAmI, number: player.whoAmI);
        }
        var packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Olympus_Voyage);
        packet.Write((byte)VoyagePacket.RecoveredPassage);
        packet.Write(id);
        packet.Write(safe);
        if (safe) packet.WriteVector2(berth);
        packet.Send(player.whoAmI);
    }
}
