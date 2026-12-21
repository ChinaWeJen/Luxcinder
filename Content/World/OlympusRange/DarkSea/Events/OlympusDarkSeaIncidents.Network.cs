using System.IO;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Core.Physics;
using Luxcinder.Functions.Networking;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed partial class OlympusDarkSeaIncidents
{
    private void WriteState(BinaryWriter writer)
    {
        writer.Write(_serial);
        writer.Write((byte)Kind);
        if (Kind == Incident.None) return;
        writer.Write((ushort)_age);
        writer.Write(_origin);
        writer.Write((sbyte)_direction);
        writer.Write(_spoutSeed);
        if (IsSpout) writer.Write(_spoutApproachesLane);
        writer.Write((byte)_remaining);
        writer.Write((byte)_sunkCells);
        writer.Write((sbyte)_lastHitCell);
        writer.Write((ushort)_emptiedAt);
    }

    private void ReadState(BinaryReader reader, bool showFeedback)
    {
        uint serial = reader.ReadUInt32();
        Incident incident = (Incident)reader.ReadByte();
        bool same = _serial == serial && Kind == incident;
        int previousRemaining = _remaining;
        _serial = serial;
        Kind = incident;
        if (Kind == Incident.None)
        {
            ResetIncident();
            return;
        }
        _age = reader.ReadUInt16();
        _origin = reader.ReadSingle();
        _direction = reader.ReadSByte();
        _spoutSeed = reader.ReadUInt32();
        _spoutApproachesLane = IsSpout && reader.ReadBoolean();
        _remaining = reader.ReadByte();
        _sunkCells = reader.ReadByte();
        _lastHitCell = reader.ReadSByte();
        _emptiedAt = reader.ReadUInt16();
        if (Drift && !same) UpdateDriftMotion(reset: true);
        if (IsSpout) UpdateSpoutPosition();
        if (same && showFeedback && Drift && _remaining < previousRemaining)
            ShowHarvest(_remaining == 0);
    }

    public override void NetSend(BinaryWriter writer) => WriteState(writer);
    public override void NetReceive(BinaryReader reader) => ReadState(reader, false);

    private ModPacket OpenPacket(Packet kind)
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Olympus_CrossingIncident);
        packet.Write((byte)kind);
        return packet;
    }

    private void Publish()
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = OpenPacket(Packet.State);
        WriteState(packet);
        packet.Send();
    }

    internal void Receive(BinaryReader reader, int sender)
    {
        Packet packet = (Packet)reader.ReadByte();
        if (packet == Packet.State && Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (OlympusDarkSea.Active) ReadState(reader, true);
        }
        else if (packet == Packet.Harvest && Main.netMode == NetmodeID.Server && (uint)sender < Main.maxPlayers)
        {
            uint serial = reader.ReadUInt32();
            Point localHit = new(reader.ReadInt16(), reader.ReadInt16());
            if (serial == _serial) Harvest(Main.player[sender], localHit);
        }
    }
}
