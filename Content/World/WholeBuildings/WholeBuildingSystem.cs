using System.IO;
using Luxcinder.Content.World.OlympusRange;
using Luxcinder.Functions.Networking;
using Terraria.Chat;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.WholeBuildings;

internal sealed class WholeBuildingSystem : ModSystem
{
    private const int MaxBuildings = 64;
    private const int StepInterval = 6;
    private const int SelectionReach = WholeBuilding.MaxSelectionSize + 6;
    private const string SaveKey = "WholeBuildings";
    internal const string MessagePrefix = "Mods.Luxcinder.WholeBuildings.";

    private readonly List<WholeBuilding> _buildings = new();
    private readonly List<Player> _riders = new();
    private readonly Dictionary<string, Point> _remoteOrigins = new();
    private WholeBuilding _remoteFloatingRuin;
    private int _ticks;

    private enum Action : byte { Activate, Carry, MoveAuthored, RuinShape }

    public override void OnWorldUnload()
    {
        _buildings.Clear();
        _riders.Clear();
        _remoteOrigins.Clear();
        _remoteFloatingRuin = null;
        _ticks = 0;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        List<TagCompound> saved = new();
        foreach (WholeBuilding building in _buildings)
        {
            building.PruneMinedLayers();
            if (building.HasBlocks)
                saved.Add(building.Save());
        }

        if (saved.Count > 0)
            tag[SaveKey] = saved;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        foreach (TagCompound saved in tag.GetList<TagCompound>(SaveKey))
        {
            WholeBuilding building = WholeBuilding.Restore(saved);
            if (building != null && (building.Key != null || _buildings.Count < MaxBuildings) &&
                !_buildings.Exists(other => (building.Key != null && other.Key == building.Key) || building.SharesMembers(other)))
                _buildings.Add(building);
        }
    }

    public override void PreUpdatePlayers()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && _buildings.Count > 0 && ++_ticks >= StepInterval)
            StepBuildings();

        WholeBuilding ruin = OlympusCrossing.Active
            ? (Main.netMode == NetmodeID.MultiplayerClient ? _remoteFloatingRuin : FindFloatingRuin())
            : null;
        OlympusCrossingRuinMotion.Advance(ruin);
    }

    private void StepBuildings()
    {
        _ticks = 0;
        for (int i = _buildings.Count - 1; i >= 0; i--)
        {
            WholeBuilding building = _buildings[i];
            bool syncRuin = Main.netMode == NetmodeID.Server && building.Key == OlympusCrossingRuinPlacement.FloatingBuildingKey;
            int revision = building.ShapeRevision;
            building.PruneMinedLayers();
            if (!building.HasBlocks)
            {
                _buildings.RemoveAt(i);
                if (syncRuin)
                    SendFloatingShape();
                continue;
            }

            int step = building.GetVerticalStep();
            _riders.Clear();
            BuildingPose? pose = OlympusCrossingRuinMotion.PoseOf(building);
            if (step == 0 || !building.TryMove(step, Main.maxPlayers, out Rectangle changed, _riders, out int chest, pose))
            {
                if (syncRuin && revision != building.ShapeRevision)
                    SendFloatingShape();
                continue;
            }

            if (Main.netMode == NetmodeID.Server)
            {
                if (building.Key != null)
                    SendAuthoredMove(building, chest, step);
                NetMessage.SendTileSquare(-1, changed.X, changed.Y, changed.Width, changed.Height);
                if (syncRuin && revision != building.ShapeRevision)
                    SendFloatingShape();
            }

            // Posed riders keep their local contact point across both the wave and a world-grid move.
            if (pose.HasValue)
                continue;
            foreach (Player rider in _riders)
            {
                if (Main.netMode == NetmodeID.Server)
                    SendCarry(rider, changed, step);
                Carry(rider, step);
            }
        }

        _riders.Clear();
    }

    private WholeBuilding FindFloatingRuin() => _buildings.Find(building => building.Key == OlympusCrossingRuinPlacement.FloatingBuildingKey);

    internal void WriteFloatingRuin(BinaryWriter writer)
    {
        WholeBuilding ruin = FindFloatingRuin();
        writer.Write(ruin != null);
        ruin?.WriteShape(writer);
    }

    internal void ReadFloatingRuin(BinaryReader reader)
    {
        string key = OlympusCrossingRuinPlacement.FloatingBuildingKey;
        _remoteOrigins.Remove(key);
        _remoteFloatingRuin = reader.ReadBoolean() ? WholeBuilding.ReadShape(key, reader) : null;
    }

    private void SendFloatingShape()
    {
        ModPacket packet = Packet(Action.RuinShape);
        WriteFloatingRuin(packet);
        packet.Send();
    }

    internal static Rectangle MakeArea(Point first, Point second) => new(
        Math.Min(first.X, second.X), Math.Min(first.Y, second.Y),
        Math.Abs(first.X - second.X) + 1, Math.Abs(first.Y - second.Y) + 1);

    internal static bool FitsSelection(Rectangle area) => WholeBuilding.FitsWorld(area) &&
        area.Width is > 0 and <= WholeBuilding.MaxSelectionSize && area.Height is > 0 and <= WholeBuilding.MaxSelectionSize;

    internal Point? FindOrigin(string key) => Main.netMode == NetmodeID.MultiplayerClient
        ? (_remoteFloatingRuin is { } ruin && ruin.Key == key ? ruin.Bounds.Location :
            _remoteOrigins.TryGetValue(key, out Point origin) ? origin : null)
        : _buildings.Find(building => building.Key == key)?.Bounds.Location;

    internal bool RegisterAuthored(string key, Rectangle area, int waterlineRow, Point chestOffset,
        Func<Point, ushort, bool> ownsBlock, Func<Point, ushort, bool> ownsWall)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !WholeBuilding.FitsSize(area) || !WholeBuilding.FitsWorld(area) ||
            waterlineRow < 1 || waterlineRow >= area.Height)
            return false;

        if (_buildings.Exists(building => building.Key == key))
            return true;

        WholeBuilding candidate = new(area, key, waterlineRow, chestOffset);
        if (!candidate.TryCapture(out _, ownsBlock, ownsWall) || !candidate.HasBlocks || _buildings.Exists(candidate.SharesMembers))
            return false;

        _buildings.Add(candidate);
        return true;
    }

    internal void Activate(Player player, Point first, Point second)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ModPacket packet = Packet(Action.Activate);
            packet.Write((short)first.X);
            packet.Write((short)first.Y);
            packet.Write((short)second.X);
            packet.Write((short)second.Y);
            packet.Send();
            return;
        }

        Rectangle area = MakeArea(first, second);
        if (!FitsSelection(area))
        {
            Notify(player, "Size", WholeBuilding.MaxSelectionSize);
            return;
        }

        Point playerTile = player.Center.ToTileCoordinates();
        if (!WithinReach(first, playerTile) || !WithinReach(second, playerTile))
        {
            Notify(player, "Reach");
            return;
        }

        _buildings.RemoveAll(building =>
        {
            building.PruneMinedLayers();
            return !building.HasBlocks;
        });

        WholeBuilding candidate = new(area);
        if (!candidate.TryCapture(out Point unsupported))
            Notify(player, "Unsupported", unsupported.X, unsupported.Y);
        else if (!candidate.HasBlocks)
            Notify(player, "Empty");
        else if (_buildings.Exists(candidate.SharesMembers))
            Notify(player, "AlreadyActive");
        else if (_buildings.Count >= MaxBuildings)
            Notify(player, "Limit", MaxBuildings);
        else
        {
            _buildings.Add(candidate);
            Notify(player, "Activated");
        }
    }

    internal void Receive(BinaryReader reader, int whoAmI)
    {
        long length = reader.BaseStream.Length - reader.BaseStream.Position;
        if (length < 1)
            return;

        switch ((Action)reader.ReadByte())
        {
            case Action.Activate when length >= 9:
            {
                Point first = new(reader.ReadInt16(), reader.ReadInt16());
                Point second = new(reader.ReadInt16(), reader.ReadInt16());
                if (Main.netMode != NetmodeID.Server || (uint)whoAmI >= Main.maxPlayers)
                    break;

                Player player = Main.player[whoAmI];
                if (player.active && !player.dead && player.HeldItem.type == ItemType<WholeBuildingRuler>())
                    Activate(player, first, second);
                break;
            }
            case Action.Carry when length >= 10:
            {
                int step = reader.ReadSByte();
                float oldY = reader.ReadSingle();
                int left = reader.ReadInt16() * 16;
                int right = reader.ReadInt16() * 16;
                if (Main.netMode != NetmodeID.MultiplayerClient)
                    break;

                Player rider = Main.LocalPlayer;
                if ((step is -1 or 1) && rider.active && !rider.dead && rider.velocity.Y >= 0f &&
                    rider.Right.X > left && rider.Left.X < right && Math.Abs(rider.position.Y - oldY) < 12f)
                {
                    rider.position.Y = oldY;
                    Carry(rider, step);
                    NetMessage.SendData(MessageID.PlayerControls, number: rider.whoAmI);
                }
                break;
            }
            case Action.MoveAuthored when Main.netMode == NetmodeID.MultiplayerClient && length >= 8:
                ReceiveAuthoredMove(reader);
                break;
            case Action.RuinShape when Main.netMode == NetmodeID.MultiplayerClient && length >= 2:
                ReadFloatingRuin(reader);
                break;
        }
    }

    private void SendAuthoredMove(WholeBuilding building, int chest, int step)
    {
        ModPacket packet = Packet(Action.MoveAuthored);
        packet.Write(building.Key);
        packet.Write((short)building.Bounds.X);
        packet.Write((short)building.Bounds.Y);
        packet.Write((short)chest);
        if (chest >= 0)
        {
            Chest container = Main.chest[chest];
            packet.Write((short)container.x);
            packet.Write((short)(container.y - step));
            packet.Write((short)container.y);
        }
        packet.Send();
    }

    private void ReceiveAuthoredMove(BinaryReader reader)
    {
        string key = reader.ReadString();
        Point origin = new(reader.ReadInt16(), reader.ReadInt16());
        int index = reader.ReadInt16();
        if (index >= 0)
        {
            int x = reader.ReadInt16();
            int oldY = reader.ReadInt16();
            int newY = reader.ReadInt16();
            if ((uint)index < Main.chest.Length && Main.chest[index] is Chest chest && chest.x == x && chest.y == oldY)
                chest.y = newY;
        }
        _remoteOrigins[key] = origin;
        if (_remoteFloatingRuin?.Key == key)
            _remoteFloatingRuin.SetRemoteOrigin(origin);
    }

    private void SendCarry(Player rider, Rectangle area, int step)
    {
        ModPacket packet = Packet(Action.Carry);
        packet.Write((sbyte)step);
        packet.Write(rider.position.Y);
        packet.Write((short)area.Left);
        packet.Write((short)area.Right);
        packet.Send(rider.whoAmI);
    }

    private ModPacket Packet(Action action)
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.WholeBuilding);
        packet.Write((byte)action);
        return packet;
    }

    private static void Carry(Player player, int step)
    {
        player.position.Y += step * 16;
        player.velocity.Y = 0f;
        player.fallStart = player.fallStart2 = (int)(player.position.Y / 16f);
    }

    private static bool WithinReach(Point point, Point player) =>
        Math.Abs(point.X - player.X) <= SelectionReach && Math.Abs(point.Y - player.Y) <= SelectionReach;

    internal static void Notify(Player player, string message, params object[] args)
    {
        string key = MessagePrefix + message;
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(key, args), Color.LightSkyBlue, player.whoAmI);
        else
            Main.NewText(Language.GetTextValue(key, args), Color.LightSkyBlue);
    }
}
