using System.IO;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.SnowfieldRefuge;

public sealed class SnowfieldRefugeSystem : ModSystem
{
    private const int LightTick = 48;
    private const int OpenTick = 138;
    private int heatTicks;

    internal bool Repaired => heatTicks > 0;
    internal bool LightsOn => heatTicks >= LightTick;
    internal bool GateOpen => heatTicks >= OpenTick;
    internal Point? Origin { get; private set; }

    public override void ClearWorld()
    {
        Origin = null;
        heatTicks = 0;
    }

    internal void Register(Point location)
    {
        Origin = location;
        heatTicks = 0;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (Origin is not Point location)
            return;
        tag["RefugeX"] = location.X;
        tag["RefugeY"] = location.Y;
        tag["RefugeHeat"] = heatTicks;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        ClearWorld();
        if (!tag.ContainsKey("RefugeX") || !tag.ContainsKey("RefugeY"))
            return;
        SetState(new Point(tag.GetInt("RefugeX"), tag.GetInt("RefugeY")), tag.GetInt("RefugeHeat"));
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(Origin.HasValue);
        if (Origin is not Point location)
            return;
        writer.Write((short)location.X);
        writer.Write((short)location.Y);
        writer.Write((byte)heatTicks);
    }

    public override void NetReceive(BinaryReader reader)
    {
        if (!reader.ReadBoolean())
        {
            ClearWorld();
            return;
        }

        Point location = new(reader.ReadInt16(), reader.ReadInt16());
        int old = Origin == location ? heatTicks : -1;
        SetState(location, reader.ReadByte());
        // World data also arrives on login; do not replay completed repairs for late joiners.
        if (old >= 0 && old < heatTicks && Origin == location)
            PlayTransition(old, SyncedPosition(location));
    }

    private void SetState(Point location, int ticks)
    {
        if (!WorldGen.InWorld(location.X, location.Y, 8) ||
            !WorldGen.InWorld(location.X + SnowfieldRefugeLayout.Width, location.Y + SnowfieldRefugeLayout.Height, 8))
        {
            ClearWorld();
            return;
        }

        Origin = location;
        heatTicks = System.Math.Clamp(ticks, 0, OpenTick);
    }

    internal void RequestRepair(int x, int y)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ModPacket packet = Mod.GetPacket();
            packet.Write((byte)LuxPacketId.SnowfieldRefuge_Repair);
            packet.Write((short)x);
            packet.Write((short)y);
            packet.Send();
        }
        else
            TryRepair(Main.LocalPlayer, x, y);
    }

    internal bool TryRepair(Player player, int x, int y)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Repaired || Origin is not Point location ||
            player is not { active: true, dead: false } || !WorldGen.InWorld(x, y, 5))
            return false;

        Point local = new(x - location.X, y - location.Y);
        Tile control = Main.tile[x, y];
        bool stationSwitch = local == SnowfieldRefugeFittings.Switch && control.HasTile && control.TileType == TileID.Switches;
        if (!stationSwitch && !(SnowfieldRefugeLayout.Coupling.Contains(local) && SnowfieldRefugePropTile.IsCoupling(x, y)))
            return false;

        Vector2 target = new(x * 16 + 8, y * 16 + 8);
        if (Vector2.DistanceSquared(player.Center, target) > 128f * 128f ||
            !Collision.CanHitLine(player.Center, 1, 1, target, 1, 1))
            return false;

        heatTicks = 1;
        Publish(0, location);
        return true;
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Repaired || GateOpen || Origin is not Point location)
            return;

        int old = heatTicks++;
        if (heatTicks == LightTick)
            SnowfieldRefugeFittings.SetHeat(location, true);
        if (GateOpen)
            OpenGate(location);
        if (heatTicks == LightTick || GateOpen)
            Publish(old, location);
    }

    private static void OpenGate(Point location)
    {
        Rectangle gate = SnowfieldRefugeLayout.Gate;
        gate.Offset(location.X, location.Y);
        int gateType = ModContent.TileType<SnowfieldRefugeIceGate>();
        for (int x = gate.Left; x < gate.Right; x++)
        for (int y = gate.Top; y < gate.Bottom; y++)
        {
            Tile tile = Main.tile[x, y];
            if (!tile.HasTile || tile.TileType != gateType)
                continue;
            if (tile.HasActuator)
                tile.IsActuated = true;
            else
                tile.ClearTile();
        }

        WorldGen.RangeFrame(gate.Left - 1, gate.Top - 1, gate.Right + 1, gate.Bottom + 1);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, gate.Left - 1, gate.Top - 1, gate.Width + 2, gate.Height + 2);
    }

    private void Publish(int old, Point location)
    {
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
        else
            PlayTransition(old, SyncedPosition(location));
    }

    private static Vector2 SyncedPosition(Point location)
        => new((location.X + SnowfieldRefugeLayout.Coupling.Center.X) * 16,
               (location.Y + SnowfieldRefugeLayout.Coupling.Center.Y) * 16);

    private void PlayTransition(int old, Vector2 position)
    {
        if (Main.dedServ || Vector2.DistanceSquared(Main.LocalPlayer.Center, position) > 1000f * 1000f)
            return;
        if (old < OpenTick && GateOpen)
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.5f, Volume = 0.65f }, position);
        else if (old < LightTick && LightsOn)
            SoundEngine.PlaySound(SoundID.Item20 with { Pitch = -0.7f, Volume = 0.6f }, position);
        else if (old == 0 && Repaired)
            SoundEngine.PlaySound(SoundID.Unlock with { Pitch = -0.25f, Volume = 0.75f }, position);
    }
}
