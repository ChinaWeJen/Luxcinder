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
    private void SendVoyage(VoyagePacket action, int to = -1)
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Olympus_Voyage);
        packet.Write((byte)action);
        packet.Send(to);
    }

    internal void ReceiveVoyage(BinaryReader reader, int whoAmI)
    {
        var action = (VoyagePacket)reader.ReadByte();
        if (action >= VoyagePacket.PreparePassage)
        {
            ReceivePassage(action, reader, whoAmI);
            return;
        }
        if (action == VoyagePacket.Helm)
        {
            ReceiveHelm(reader, whoAmI);
            return;
        }
        if (action == VoyagePacket.WaterspoutPose)
        {
            ReceiveWaterspoutPose(reader, whoAmI);
            return;
        }
        if (action == VoyagePacket.EjectedBoat)
        {
            ReceiveEjectedBoat(reader, whoAmI);
            return;
        }
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            bool ready = action == VoyagePacket.MooringReady && _destination == Destination.Mainland ||
                action == VoyagePacket.CrossingReady && _destination == Destination.CrossingFromOlympus;
            if (ready && _returnRequested != 0 && _arrival == 0 && AtDestination())
                _returnReady = true;
            return;
        }

        if (Main.netMode != NetmodeID.Server || (uint)whoAmI >= Main.maxPlayers ||
            !Main.player[whoAmI].active) return;
        Player player = Main.player[whoAmI];
        if (OlympusDarkSea.LegacyActive && action == VoyagePacket.ArriveFromOlympus)
        {
            var traveler = player.GetModPlayer<OlympusVoyagePlayer>();
            if (traveler.EastLandingAssigned)
                SendVoyage(VoyagePacket.CrossingReady, whoAmI);
            else if (!player.dead && OlympusDarkSea.AtWestBoat(player))
            {
                traveler.EastLandingAssigned = true;
                SendToMooring(player, OlympusDarkSea.EastBoatPosition(player));
                SendVoyage(VoyagePacket.CrossingReady, whoAmI);
            }
            return;
        }
        if (OlympusMainWorld.Active || SubworldSystem.Current != null) return;
        if (action == VoyagePacket.Depart && IsLegacyRoute() &&
            OlympusBoatItem.IsEquipped(player) && OlympusMainlandSea.NearGate(player) &&
            player.Center.X >= OlympusMainlandSea.GateX - 32f && player.GetModPlayer<OlympusVoyagePlayer>().AtHelm &&
            OlympusMainlandSea.TryGetRiderWaterline(player, out _))
        {
            _mainlandMoorings[player.name] = player.position;
            SubworldSystem.MovePlayerToSubworld<OlympusDarkSea>(whoAmI);
        }
        else if (action == VoyagePacket.RestoreMooring)
        {
            if (!player.dead && _mainlandMoorings.Remove(player.name, out Vector2 mooring) &&
                !Collision.SolidCollision(mooring, player.width, player.height))
            {
                SendToMooring(player, mooring);
            }
            SendVoyage(VoyagePacket.MooringReady, whoAmI);
        }
    }

    internal void SendHelm(Player player, bool atHelm, int to = -1, int ignore = -1)
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Olympus_Voyage);
        packet.Write((byte)VoyagePacket.Helm);
        packet.Write((byte)player.whoAmI);
        packet.Write(atHelm);
        packet.Send(to, ignore);
    }

    private void ReceiveHelm(BinaryReader reader, int whoAmI)
    {
        int rider = reader.ReadByte();
        bool atHelm = reader.ReadBoolean();
        if (Main.netMode == NetmodeID.Server)
            rider = whoAmI;
        if ((uint)rider >= Main.maxPlayers ||
            !Main.player[rider].active || (atHelm && Main.player[rider].dead))
            return;
        if (Main.netMode == NetmodeID.MultiplayerClient && rider == Main.myPlayer)
            return;

        Player player = Main.player[rider];
        var boat = player.GetModPlayer<OlympusVoyagePlayer>();
        if (Main.netMode == NetmodeID.Server && !boat.InVoyageWorld && atHelm &&
            !OlympusBoatItem.IsEquipped(player)) return;
        boat.SetHelm(atHelm);
        if (Main.netMode == NetmodeID.Server)
            SendHelm(player, atHelm, ignore: rider);
    }

    internal void SendWaterspoutPose(Player player, SpoutStage phase, float roll, float depth, int to = -1, int ignore = -1)
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Olympus_Voyage);
        packet.Write((byte)VoyagePacket.WaterspoutPose);
        packet.Write((byte)player.whoAmI);
        packet.Write((byte)phase);
        packet.Write(roll);
        packet.Write(depth);
        packet.Send(to, ignore);
    }

    private void ReceiveWaterspoutPose(BinaryReader reader, int sender)
    {
        int rider = reader.ReadByte();
        var phase = (SpoutStage)reader.ReadByte();
        float roll = reader.ReadSingle();
        float depth = reader.ReadSingle();
        bool server = Main.netMode == NetmodeID.Server;
        if (server) rider = sender;
        if (!OlympusDarkSea.Active || (uint)rider >= Main.maxPlayers || (!server && rider == Main.myPlayer) ||
            phase > SpoutStage.Righting || !(Math.Abs(roll) <= MathHelper.Pi && Math.Abs(depth) <= 1f) ||
            Main.player[rider] is not { active: true, dead: false } player)
            return;

        var voyage = player.GetModPlayer<OlympusVoyagePlayer>();
        if (!voyage.AtHelm) return;
        voyage.ReceiveWaterspoutPose(phase, roll, depth);
        if (server)
            SendWaterspoutPose(player, phase, roll, depth, ignore: rider);
    }

    internal void SendEjectedBoat(Player player, OlympusEjectedBoatPose pose, int to = -1, int ignore = -1)
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Olympus_Voyage);
        packet.Write((byte)VoyagePacket.EjectedBoat);
        packet.Write((byte)player.whoAmI);
        packet.WriteVector2(pose.Deck);
        packet.Write(pose.HullRoll);
        packet.Write(pose.RiderRoll);
        packet.Write(pose.Depth);
        packet.Write((sbyte)pose.Heading);
        packet.Write(pose.Settled);
        packet.Send(to, ignore);
    }

    private void ReceiveEjectedBoat(BinaryReader reader, int sender)
    {
        int rider = reader.ReadByte();
        Vector2 deck = reader.ReadVector2();
        float hullRoll = reader.ReadSingle();
        float riderRoll = reader.ReadSingle();
        float depth = reader.ReadSingle();
        int heading = reader.ReadSByte();
        bool settled = reader.ReadBoolean();
        bool server = Main.netMode == NetmodeID.Server;
        if (server) rider = sender;
        if (!OlympusDarkSea.Active || (uint)rider >= Main.maxPlayers || (!server && rider == Main.myPlayer) ||
            !(deck.X >= Main.leftWorld && deck.X <= Main.rightWorld && deck.Y >= 0f &&
                deck.Y <= OlympusDarkSeaWaterDepth.SurfaceWorldY + 32f) ||
            !(Math.Abs(hullRoll) <= MathHelper.Pi && Math.Abs(riderRoll) <= MathHelper.Pi && Math.Abs(depth) <= 1f) ||
            heading is not (-1 or 1) || Main.player[rider] is not { active: true, dead: false } player)
            return;

        var voyage = player.GetModPlayer<OlympusVoyagePlayer>();
        if (voyage.AtHelm) return;
        var pose = new OlympusEjectedBoatPose(deck, hullRoll, riderRoll, depth, heading, settled);
        voyage.ReceiveEjectedBoat(pose);
        if (server)
            SendEjectedBoat(player, pose, ignore: rider);
    }
}
