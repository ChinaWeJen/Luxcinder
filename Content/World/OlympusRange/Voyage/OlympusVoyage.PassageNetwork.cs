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
    private bool _lastPublishedMainlandRain;

    private void UpdatePassageServer()
    {
        if (OlympusMainWorld.Active || SubworldSystem.Current != null) return;
        bool refresh = Main.GameUpdateCount % 120 == 0;
        if (refresh || _lastPublishedMainlandRain != Main.raining)
        {
            _lastPublishedMainlandRain = Main.raining;
            SubworldSystem.SendToAllSubserversFromMod(Mod,
                [(byte)LuxPacketId.Olympus_Voyage, (byte)VoyagePacket.MainlandRain, (byte)(Main.raining ? 1 : 0)]);
        }
        if (!refresh) return;
        foreach (var (slot, passage) in _passages.ToArray())
        {
            if (ReferenceEquals(Netplay.Clients[slot].Socket, passage.Socket) && Netplay.Clients[slot].IsConnected()) continue;
            long id = passage.ReturnId != 0 ? passage.ReturnId : passage.Id;
            _disconnectedPassages[id] = (passage, Stopwatch.GetTimestamp());
            _passages.Remove(slot);
        }
        foreach (var (id, recovery) in _disconnectedPassages.ToArray())
            if (Stopwatch.GetElapsedTime(recovery.DisconnectedAt).TotalMinutes >= 2d)
                _disconnectedPassages.Remove(id);

        if (!LuxcinderWorldGenConfig.Instance.EnableOlympusRange) return;
        if (HasActiveSailors() && !IsLegacyRoute()) KeepPassageServerOpen(MainlandVoyageTarget);
        if (_passages.Values.Any(passage => passage.ReturnId == 0 &&
            passage.Arrival?.World is OlympusVoyageSea or OlympusMountainIsland))
        {
            KeepPassageServerOpen(GetInstance<OlympusVoyageSea>());
            KeepPassageServerOpen(GetInstance<OlympusMountainIsland>());
        }
    }

    private void KeepPassageServerOpen(Subworld world)
    {
        int index = SubworldSystem.GetIndex(world.FullName);
        SubworldSystem.StartSubserver(index);
        SubworldSystem.SendToSubserver(index, Mod, [(byte)LuxPacketId.Olympus_Voyage, (byte)VoyagePacket.KeepIslandOpen]);
    }

    private static bool HasActiveSailors()
    {
        foreach (Player player in Main.ActivePlayers)
            if (Netplay.Clients[player.whoAmI].State == 10) return true;
        return false;
    }

    private void SendPassageRequest(VoyagePacket action, long id, long outbound = 0, float speed = 0f)
    {
        var packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Olympus_Voyage);
        packet.Write((byte)action);
        packet.Write(id);
        if (action is VoyagePacket.DepartPassage or VoyagePacket.DepartHarborPassage)
            packet.Write(speed);
        if (action is VoyagePacket.ResumePassage or VoyagePacket.RecoverPassage)
        {
            packet.Write(outbound);
            packet.Write(speed);
        }
        packet.Send();
    }

    private void SendPassageBridge(VoyagePacket action, int slot, long id, float speed,
        Destination route = Destination.CrossingFromMainland, Subworld target = null)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((byte)LuxPacketId.Olympus_Voyage);
        writer.Write((byte)action);
        writer.Write((byte)slot);
        writer.Write(id);
        writer.Write(speed);
        writer.Write((byte)route);
        if (target != null)
            SubworldSystem.SendToSubserver(SubworldSystem.GetIndex(target.FullName), Mod, stream.ToArray());
        else
            SubworldSystem.SendToMainServer(Mod, stream.ToArray());
    }

    private void ReceivePassage(VoyagePacket action, BinaryReader reader, int sender)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (action == VoyagePacket.PassagePrepared && SubworldSystem.Current == null)
            {
                _preparedContinuous = reader.ReadBoolean();
                _prepareReceived = true;
                _preparedAt = Stopwatch.GetTimestamp();
            }
            else if (action == VoyagePacket.PassageLanded && _continuousPassage && Sailing && AtDestination() &&
                !_returnReady && reader.ReadInt64() == _passageId)
            {
                Main.LocalPlayer.GetModPlayer<OlympusVoyagePlayer>().ConfirmPassage();
                if (reader.ReadBoolean())
                    LandPassage(Main.LocalPlayer, reader.ReadVector2(), reader.ReadSingle());
                else
                    ShowUnavailable();
                _returnReady = true;
            }
            else if (action == VoyagePacket.RecoveredPassage && !Sailing && SubworldSystem.Current == null)
            {
                var sailor = Main.LocalPlayer.GetModPlayer<OlympusVoyagePlayer>();
                if (reader.ReadInt64() == sailor.RecoverablePassage)
                {
                    sailor.ConfirmPassage();
                    if (reader.ReadBoolean())
                        sailor.ResumePassage(reader.ReadVector2(), -1, 0f, -BoatMount.DeckHeightAboveWater, 0f, 0f, null, default);
                }
            }
            return;
        }

        if (OlympusMainWorld.Active || Main.netMode != NetmodeID.Server) return;
        if (sender == 256)
        {
            ReceivePassageBridge(action, reader);
            return;
        }
        if ((uint)sender >= Main.maxPlayers || Main.player[sender] is not { active: true, dead: false } player) return;

        switch (action)
        {
            case VoyagePacket.PreparePassage:
                if (SubworldSystem.Current == null && LuxcinderWorldGenConfig.Instance.EnableOlympusRange)
                {
                    bool continuous = !IsLegacyRoute();
                    if (continuous) KeepPassageServerOpen(MainlandVoyageTarget);
                    var packet = Mod.GetPacket();
                    packet.Write((byte)LuxPacketId.Olympus_Voyage);
                    packet.Write((byte)VoyagePacket.PassagePrepared);
                    packet.Write(continuous);
                    packet.Send(sender);
                }
                break;
            case VoyagePacket.DepartPassage:
                long id = reader.ReadInt64();
                float requestedSpeed = reader.ReadSingle();
                if (id <= 0 || SubworldSystem.Current != null || IsLegacyRoute() || player.Center.X < OlympusMainlandSea.GateX - 32f ||
                    !player.GetModPlayer<OlympusVoyagePlayer>().AtHelm || !OlympusMainlandSea.TryGetRiderWaterline(player, out float water))
                    break;

                float speed = Math.Clamp(float.IsFinite(requestedSpeed) ? requestedSpeed : player.velocity.X, .25f, BoatDriver.BoostSpeed);
                DepartMainlandPassage(player, id, speed, water);
                break;
            case VoyagePacket.DepartHarborPassage:
                long harborId = reader.ReadInt64();
                float harborSpeed = reader.ReadSingle();
                if (harborId <= 0 || !float.IsFinite(harborSpeed) ||
                    !TryGetHarborGate(out Destination route, out float gate, out int heading) ||
                    !player.GetModPlayer<OlympusVoyagePlayer>().AtHelm ||
                    (player.Center.X - gate) * heading < -64f || Math.Abs(player.Center.X - gate) > 32 * 16f)
                    break;

                float signedSpeed = heading * Math.Clamp(heading * harborSpeed, .25f, BoatDriver.BoostSpeed);
                SendPassageBridge(VoyagePacket.DepartHarborPassage, sender, harborId, signedSpeed, route);
                break;
            case VoyagePacket.DepartFromBoundary:
                long boundaryId = reader.ReadInt64();
                if (!CanCrossMainlandBoundary(player, 32f)) break;

                if (!OlympusBoatItem.IsCarried(player))
                {
                    if (boundaryId == 0) SubworldSystem.MovePlayerToSubworld<OlympusNemoPoint>(sender);
                }
                else if (IsLegacyRoute())
                {
                    if (boundaryId != 0) break;
                    _mainlandMoorings[player.name] = player.position;
                    SubworldSystem.MovePlayerToSubworld<OlympusDarkSea>(sender);
                }
                else if (boundaryId > 0)
                    DepartMainlandPassage(player, boundaryId, 0f, player.Bottom.Y);
                break;
            case VoyagePacket.ResumePassage:
                ResumeServerPassage(player, reader.ReadInt64(), reader.ReadInt64(), reader.ReadSingle());
                break;
            case VoyagePacket.RecoverPassage:
                RecoverServerPassage(player, reader.ReadInt64(), reader.ReadInt64());
                break;
        }
    }

    private void DepartMainlandPassage(Player player, long id, float speed, float waterline)
    {
        int slot = player.whoAmI;
        var passage = new Passage(id, speed, new Vector2(player.Center.X, waterline), Netplay.Clients[slot].Socket, player.name);
        _passages[slot] = passage;
        MovePassagePlayer(passage, slot, id, speed, Destination.CrossingFromMainland, MainlandVoyageTarget);
    }

    private void MovePassagePlayer(Passage passage, int slot, long id, float speed, Destination route, Subworld target)
    {
        passage.Arrival = (target, id, speed, route);
        SubworldSystem.StartSubserver(SubworldSystem.GetIndex(target.FullName));
        SendPassageBridge(VoyagePacket.IslandArrival, slot, id, speed, route, target);
        SubworldSystem.MovePlayerToSubworld(target.FullName, slot);
    }

    private void ReceivePassageBridge(VoyagePacket action, BinaryReader reader)
    {
        if (action == VoyagePacket.MainlandRain && OlympusDarkSea.Active)
        {
            OlympusDarkSeaIncidents.Current.MainlandRaining = reader.ReadBoolean();
            return;
        }
        if (action is not (VoyagePacket.IslandArrival or VoyagePacket.RequestIslandArrival or VoyagePacket.DepartHarborPassage)) return;

        int slot = reader.ReadByte();
        long id = reader.ReadInt64();
        float speed = reader.ReadSingle();
        var route = (Destination)reader.ReadByte();
        if (slot >= Main.maxPlayers || id <= 0 || !float.IsFinite(speed)) return;
        if (action == VoyagePacket.IslandArrival && IsPassageArrivalWorld(route))
        {
            if (!_passages.TryGetValue(slot, out Passage pending) || pending.Id != id)
                _passages[slot] = new Passage(id, speed, route: route);
            return;
        }

        if (SubworldSystem.Current != null || !_passages.TryGetValue(slot, out Passage source) || source.ReturnId != 0 ||
            !ReferenceEquals(Netplay.Clients[slot].Socket, source.Socket) || source.Arrival is not { } arrival)
            return;

        if (action == VoyagePacket.RequestIslandArrival && arrival.Id == id)
            SendPassageBridge(VoyagePacket.IslandArrival, slot, id, arrival.Speed, arrival.Route, arrival.World);
        else if (action == VoyagePacket.DepartHarborPassage && arrival.Id != id)
        {
            Subworld target = route switch
            {
                Destination.Olympus when arrival.World is OlympusVoyageSea => GetInstance<OlympusMountainIsland>(),
                Destination.CrossingFromOlympus when arrival.World is OlympusMountainIsland => GetInstance<OlympusVoyageSea>(),
                _ => null
            };
            if (target != null) MovePassagePlayer(source, slot, id, speed, route, target);
        }
    }

    private static bool IsPassageArrivalWorld(Destination route) => route switch
    {
        Destination.Olympus => SubworldSystem.Current is OlympusMountainIsland,
        Destination.CrossingFromOlympus => OlympusVoyageSea.Active,
        Destination.CrossingFromMainland => OlympusDarkSea.VoyageActive,
        _ => false
    };
}
