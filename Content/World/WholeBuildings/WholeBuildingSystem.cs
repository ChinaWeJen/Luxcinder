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
    private readonly Dictionary<string, WholeBuilding> _remoteFloatingRuins = new();
    private int _ticks;

    private enum Action : byte { Activate, Carry, MoveAuthored, RuinShape, OpenRuinCrate, DebrisMotion, SeaContact }

    public override void OnWorldUnload()
    {
        _buildings.Clear();
        _riders.Clear();
        _remoteOrigins.Clear();
        _remoteFloatingRuins.Clear();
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
            if (building != null && (building.Key != null || _buildings.Count(b => !b.IsDebris) < MaxBuildings) &&
                !_buildings.Exists(other => (building.Key != null && other.Key == building.Key) || building.SharesMembers(other)))
                _buildings.Add(building);
        }
    }

    public override void PreUpdatePlayers()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && _buildings.Count > 0 && ++_ticks >= StepInterval)
            StepBuildings();

        // 系泊漂浮物体由航路提供锚点，与漂浮建筑共用浮体运动。
        if (!Main.dedServ)
            ModContent.GetInstance<OlympusVoyage>().UpdatePassageBuoys();

        if (!OlympusDarkSea.Active)
            return;

        IEnumerable<WholeBuilding> buildings = Main.netMode == NetmodeID.MultiplayerClient
            ? _remoteFloatingRuins.Values : _buildings;
        foreach (WholeBuilding building in buildings)
            if (OlympusDarkSeaRuinPlacement.IsFloatingKey(building.Key))
                OlympusDarkSeaRuinMotion.Advance(building);

        if (Main.netMode == NetmodeID.Server && Main.GameUpdateCount % 6 == 0)
            SendDebrisMotion();
    }

    internal bool TryDrift(WholeBuilding body, int direction)
    {
        float leadingEdge = (direction > 0 ? body.Bounds.Right + 1 : body.Bounds.Left - 1) * 16f - (direction > 0 ? 1f : 0f);
        if (!OlympusDarkSea.At(leadingEdge) || !body.TryDrift(direction, out Rectangle changed))
            return false;

        if (Main.netMode == NetmodeID.Server)
        {
            SendAuthoredMove(body, -1, 0);
            OlympusDarkSeaRuinPlacement.Sync(changed);
        }
        return true;
    }

    private void StepBuildings()
    {
        _ticks = 0;
        for (int i = _buildings.Count - 1; i >= 0; i--)
        {
            WholeBuilding building = _buildings[i];
            bool syncRuin = Main.netMode == NetmodeID.Server && OlympusDarkSeaRuinPlacement.IsFloatingKey(building.Key);
            int revision = building.ShapeRevision;
            building.PruneMinedLayers();
            if (!building.HasBlocks)
            {
                _buildings.RemoveAt(i);
                if (OlympusDarkSeaRuinPlacement.IsFloatingKey(building.Key))
                    OlympusDarkSeaRuinMotion.Forget(building.Key);
                if (syncRuin)
                    SendFloatingShape();
                continue;
            }

            bool floating = OlympusDarkSea.Active && OlympusDarkSeaRuinPlacement.IsFloatingKey(building.Key);
            int step = building.GetVerticalStep();
            _riders.Clear();
            BuildingPose? pose = OlympusDarkSeaRuinMotion.PoseOf(building);
            if (step == 0 || !building.TryMove(step, Main.maxPlayers, out Rectangle changed, _riders, out int chest, pose))
            {
                if (floating) OlympusDarkSeaRuinMotion.Track(building).RecordVerticalStep(step, moved: false);
                if (syncRuin && revision != building.ShapeRevision)
                    SendFloatingShape();
                continue;
            }

            if (floating) OlympusDarkSeaRuinMotion.Track(building).RecordVerticalStep(step, moved: true);

            if (Main.netMode == NetmodeID.Server)
            {
                if (building.Key != null)
                    SendAuthoredMove(building, chest, step);
                OlympusDarkSeaRuinPlacement.Sync(changed);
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

    internal void WriteFloatingRuins(BinaryWriter writer)
    {
        var ruins = _buildings.FindAll(building => OlympusDarkSeaRuinPlacement.IsFloatingKey(building.Key));
        writer.Write((byte)ruins.Count);
        foreach (WholeBuilding ruin in ruins)
        {
            writer.Write(ruin.Key);
            ruin.WriteShape(writer);
        }
    }

    internal void ReadFloatingRuins(BinaryReader reader)
    {
        var ruins = new Dictionary<string, WholeBuilding>();
        int count = reader.ReadByte();
        if (count > OlympusDarkSeaBuildings.Plans.Count + 1 + OlympusDarkSeaRuinDebris.MaxBodies)
            throw new InvalidDataException("Invalid floating structure count.");
        for (int i = 0; i < count; i++)
        {
            string key = reader.ReadString();
            if (!OlympusDarkSeaRuinPlacement.IsFloatingKey(key) || ruins.ContainsKey(key))
                throw new InvalidDataException("Invalid floating structure key.");
            ruins.Add(key, WholeBuilding.ReadShape(key, reader));
        }

        foreach (string key in _remoteFloatingRuins.Keys)
            if (!ruins.ContainsKey(key))
            {
                _remoteOrigins.Remove(key);
                OlympusDarkSeaRuinMotion.Forget(key);
            }
        _remoteFloatingRuins.Clear();
        foreach (var (key, ruin) in ruins)
        {
            _remoteOrigins.Remove(key);
            _remoteFloatingRuins.Add(key, ruin);
        }
    }

    private void SendFloatingShape()
    {
        ModPacket packet = Packet(Action.RuinShape);
        WriteFloatingRuins(packet);
        packet.Send();
    }

    internal static Rectangle MakeArea(Point first, Point second) => new(
        Math.Min(first.X, second.X), Math.Min(first.Y, second.Y),
        Math.Abs(first.X - second.X) + 1, Math.Abs(first.Y - second.Y) + 1);

    internal bool StraddlesSeaRegion(int left, int right) => _buildings.Exists(building =>
        (building.Bounds.Left < left && building.Bounds.Right > left) ||
        (building.Bounds.Left < right && building.Bounds.Right > right));

    internal void RemoveArchivedSeaBuildings(int left, int right)
    {
        bool removed = false;
        for (int i = _buildings.Count - 1; i >= 0; i--)
        {
            var building = _buildings[i];
            if (building.Bounds.Left < left || building.Bounds.Right > right) continue;
            if (OlympusDarkSeaRuinPlacement.IsFloatingKey(building.Key)) OlympusDarkSeaRuinMotion.Forget(building.Key);
            _buildings.RemoveAt(i);
            removed = true;
        }
        if (removed && Main.netMode == NetmodeID.Server) SendFloatingShape();
    }

    internal static bool FitsSelection(Rectangle area) => WholeBuilding.FitsWorld(area) &&
        area.Width is > 0 and <= WholeBuilding.MaxSelectionSize && area.Height is > 0 and <= WholeBuilding.MaxSelectionSize;

    internal Point? FindOrigin(string key) => Main.netMode == NetmodeID.MultiplayerClient
        ? (_remoteFloatingRuins.TryGetValue(key, out WholeBuilding ruin) ? ruin.Bounds.Location :
            _remoteOrigins.TryGetValue(key, out Point origin) ? origin : null)
        : _buildings.Find(building => building.Key == key)?.Bounds.Location;

    internal bool RegisterAuthored(string key, Rectangle area, int waterlineRow, Point? chestOffset,
        Func<Point, ushort, bool> ownsBlock, Func<Point, ushort, bool> ownsWall)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !WholeBuilding.FitsSize(area, key) || !WholeBuilding.FitsWorld(area) ||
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
        else if (_buildings.Count(building => !building.IsDebris) >= MaxBuildings)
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
                ReadFloatingRuins(reader);
                break;
            case Action.OpenRuinCrate when Main.netMode == NetmodeID.Server && (uint)whoAmI < Main.maxPlayers && length >= 4:
            {
                string key = reader.ReadString();
                Point local = new(reader.ReadByte(), reader.ReadByte());
                if (OlympusDarkSeaRuinDebris.IsKey(key) && _buildings.Find(building => building.Key == key) is WholeBuilding body)
                    OpenRuinCrate(Main.player[whoAmI], body, local);
                break;
            }
            case Action.DebrisMotion when Main.netMode == NetmodeID.MultiplayerClient && length >= 2:
                ReceiveDebrisMotion(reader);
                break;
            case Action.SeaContact when Main.netMode == NetmodeID.MultiplayerClient && length >= 7:
            {
                string key = reader.ReadString();
                float speed = reader.ReadSingle();
                bool falling = reader.ReadBoolean();
                if (speed is > 0f and <= 17f && _remoteFloatingRuins.TryGetValue(key, out WholeBuilding body))
                    OlympusDarkSeaRuinMotion.Track(body).EnterWater(speed, falling && !body.IsDebris);
                break;
            }
        }
    }

    internal void SendSeaContact(string key, float speed, bool falling)
    {
        ModPacket packet = Packet(Action.SeaContact);
        packet.Write(key);
        packet.Write(speed);
        packet.Write(falling);
        packet.Send();
    }

    private void SendDebrisMotion()
    {
        // Every client receives the same authoritative pose for floats in occupied sections.
        var nearby = OlympusDarkSeaRuinMotion.Active.Where(motion => motion.Body.IsDebris &&
            Array.Exists(Main.player, player => player.active && !player.dead &&
                Math.Abs(player.Center.X - motion.Pose.Pivot.X) < 2560f &&
                Math.Abs(player.Center.Y - motion.Pose.Pivot.Y) < 1440f)).ToArray();
        if (nearby.Length == 0)
            return;

        ModPacket packet = Packet(Action.DebrisMotion);
        packet.Write((byte)nearby.Length);
        foreach (var motion in nearby)
        {
            Vector2 center = motion.Pose.Pivot + motion.Pose.Offset;
            packet.Write(motion.Body.Key);
            packet.Write(center.X);
            packet.Write(center.Y);
            packet.Write(motion.Pose.Angle);
            packet.Write(motion.InWater);
        }
        packet.Send();
    }

    private void ReceiveDebrisMotion(BinaryReader reader)
    {
        int count = reader.ReadByte();
        if (count > OlympusDarkSeaRuinDebris.MaxBodies)
            throw new InvalidDataException("Invalid floating debris count.");
        for (int i = 0; i < count; i++)
        {
            string key = reader.ReadString();
            Vector3 pose = new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            bool wet = reader.ReadBoolean();
            if (!_remoteFloatingRuins.TryGetValue(key, out WholeBuilding body) || !body.IsDebris)
                continue;
            if (!float.IsFinite(pose.X) || !float.IsFinite(pose.Y) || !float.IsFinite(pose.Z) ||
                Math.Abs(pose.X - body.MotionPivot.X) > 24f || Math.Abs(pose.Y - body.MotionPivot.Y) > 96f)
                continue;
            OlympusDarkSeaRuinMotion.Track(body).ReceiveDebris(pose, wet);
        }
    }

    internal void OpenRuinCrate(Player player, WholeBuilding body, Point local)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ModPacket packet = Packet(Action.OpenRuinCrate);
            packet.Write(body.Key);
            packet.Write((byte)local.X);
            packet.Write((byte)local.Y);
            packet.Send();
            return;
        }

        if (!OlympusDarkSeaRuinDebris.TryOpen(player, body, local))
            return;

        _buildings.Remove(body);
        OlympusDarkSeaRuinMotion.Forget(body.Key);
        if (Main.netMode == NetmodeID.Server)
            SendFloatingShape();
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
        if (_remoteFloatingRuins.TryGetValue(key, out WholeBuilding ruin))
            ruin.SetRemoteOrigin(origin);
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
