using System.IO;
using Luxcinder.Configs;
using Luxcinder.Content.World.WholeBuildings;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.OlympusRange;

[LegacyName("OlympusCrossingEncounters")]
internal sealed class OlympusDarkSeaEncounters : ModSystem
{
    private enum VoyageRoll : byte { Unarmed, Eastbound, Westbound, Used }

    private readonly VoyageRoll[] _voyages = new VoyageRoll[Main.maxPlayers];
    private Point? _floating;
    private bool _floatingRegistered;
    private bool _floatingPending;
    private Point? _submerged;
    private long _nextRollUtcTicks;

    public override void ClearWorld()
    {
        Array.Clear(_voyages);
        _floating = _submerged = null;
        _floatingRegistered = false;
        _floatingPending = false;
        _nextRollUtcTicks = 0;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (Floating is Point floating) tag["CrossingFloatingRuin"] = floating;
        if (_floatingRegistered) tag["CrossingFloatingRuinRegistered"] = true;
        if (_floatingPending) tag["CrossingFloatingRuinPending"] = true;
        if (_submerged is Point submerged) tag["CrossingSubmergedRuin"] = submerged;
        if (_nextRollUtcTicks > 0) tag["CrossingEncounterNextRoll"] = _nextRollUtcTicks;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        _floating = tag.ContainsKey("CrossingFloatingRuin") ? tag.Get<Point>("CrossingFloatingRuin") : null;
        _floatingRegistered = tag.GetBool("CrossingFloatingRuinRegistered");
        _floatingPending = !_floating.HasValue && tag.GetBool("CrossingFloatingRuinPending");
        _submerged = tag.ContainsKey("CrossingSubmergedRuin") ? tag.Get<Point>("CrossingSubmergedRuin") : null;
        _nextRollUtcTicks = tag.GetLong("CrossingEncounterNextRoll");
    }

    public override void NetSend(BinaryWriter writer)
    {
        WritePoint(writer, Floating);
        WritePoint(writer, _submerged);
        writer.Write(Main.GameUpdateCount);
        ModContent.GetInstance<WholeBuildingSystem>().WriteFloatingRuins(writer);
    }

    public override void NetReceive(BinaryReader reader)
    {
        _floating = ReadPoint(reader);
        _submerged = ReadPoint(reader);
        OlympusStormSea.SyncClock(reader.ReadUInt32());
        ModContent.GetInstance<WholeBuildingSystem>().ReadFloatingRuins(reader);
    }

    private static void WritePoint(BinaryWriter writer, Point? point)
    {
        writer.Write(point.HasValue);
        if (point is not Point position) return;
        writer.Write(position.X);
        writer.Write(position.Y);
    }

    private static Point? ReadPoint(BinaryReader reader) =>
        reader.ReadBoolean() ? new Point(reader.ReadInt32(), reader.ReadInt32()) : null;

    public override void PostUpdatePlayers()
    {
        if (!OlympusDarkSea.Active || Main.netMode == NetmodeID.MultiplayerClient) return;

        if (!_floatingRegistered && _floating is Point legacy)
        {
            bool registered = OlympusDarkSeaRuinPlacement.RegisterFloatingRuin(legacy);
            _floatingRegistered = true;
            if (registered && Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }

#if !LUXCINDER_PRODUCTION
        if (DevelopmentBridge.DarkSeaWorkbench.Previewing) return;
#endif
        if (_floatingPending && Main.GameUpdateCount % 30 == 0)
        {
            bool placed = TryDiscover(false, out bool waitingForClearView);
            _floatingPending = !placed && waitingForClearView;
            if (placed)
                FinishRoll();
        }

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (!player.active)
            {
                _voyages[i] = VoyageRoll.Unarmed;
                continue;
            }
            if (player.dead || !OlympusDarkSea.At(player.Center.X) || _voyages[i] == VoyageRoll.Used ||
                !player.GetModPlayer<OlympusVoyagePlayer>().AtHelm)
                continue;

            float x = OlympusDarkSea.ToLayoutX(player.Center.X / 16f);
            if (_voyages[i] == VoyageRoll.Unarmed)
            {
                if (x <= 99f) _voyages[i] = VoyageRoll.Eastbound;
                else if (x >= 501f) _voyages[i] = VoyageRoll.Westbound;
                continue;
            }

            bool reached = _voyages[i] == VoyageRoll.Eastbound ? x >= 110f : x <= 490f;
            if (!reached) continue;
            _voyages[i] = VoyageRoll.Used;
            Roll();
        }
    }

    private void Roll()
    {
        if (HasChestSite || GetInstance<OlympusDarkSeaBuildingEncounters>().ReservesChestSite ||
            DateTime.UtcNow.Ticks < _nextRollUtcTicks)
            return;

        var config = LuxcinderWorldGenConfig.Instance;
        if (Main.rand.Next(100) >= config.CrossingEncounterChance) return;

        bool preferSubmerged = Main.rand.NextBool();
        if (TryDiscover(preferSubmerged, out bool waiting) ||
            (!waiting && TryDiscover(!preferSubmerged, out waiting)))
            FinishRoll();
        else
            _floatingPending = waiting;
    }

    private void FinishRoll()
    {
        _nextRollUtcTicks = DateTime.UtcNow.AddMinutes(LuxcinderWorldGenConfig.Instance.CrossingEncounterCooldownMinutes).Ticks;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    private bool TryDiscover(bool submerged, out bool waitingForClearView, bool keepOffscreen = true)
    {
        waitingForClearView = false;
        if ((submerged ? _submerged : _floating).HasValue ||
            !OlympusDarkSeaRuinPlacement.TryPlace(submerged, keepOffscreen, out Point origin, out waitingForClearView))
            return false;
        if (submerged) _submerged = origin;
        else
        {
            _floating = origin;
            _floatingRegistered = true;
            _floatingPending = false;
        }
        return true;
    }

    internal Point? Floating => ModContent.GetInstance<WholeBuildingSystem>()
        .FindOrigin(OlympusDarkSeaRuinPlacement.FloatingBuildingKey) ?? _floating;
    internal Point? Submerged => _submerged;
    internal bool HasChestSite => _floatingPending || _floating.HasValue || _submerged.HasValue;

#if !LUXCINDER_PRODUCTION
    internal Point? LocateForDevelopment(bool submerged)
    {
        Point? existing = submerged ? Submerged : Floating;
        if (existing.HasValue) return existing;
        if (!TryDiscover(submerged, out _, keepOffscreen: false)) return null;
        return submerged ? Submerged : Floating;
    }
#endif
}

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusDarkSeaRuinGuide : ModPlayer
{
    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer || Player.dead || !OlympusDarkSea.At(Player.Center.X)) return;

        var encounters = ModContent.GetInstance<OlympusDarkSeaEncounters>();
        Point here = Player.Center.ToTileCoordinates();
        if (encounters.Submerged is not Point submerged) return;
        int x = submerged.X + OlympusDarkSeaRuinPlacement.ChainOffset;
        int distanceX = Math.Abs(here.X - x);
        if (distanceX > 70) return;

        int top = OlympusDarkSeaRuinPlacement.ChainTop;
        int bottom = submerged.Y + OlympusDarkSeaRuinPlacement.ChainEndOffset;

        for (int y = Math.Max(top, here.Y - 46); y <= Math.Min(bottom, here.Y + 46); y++)
        {
            bool air = OlympusDarkSeaRuinPlacement.IsAirStation(y, bottom);
            if ((!air && (y - top) % 3 != 0) || !HasChain(x, y))
                continue;

            Vector2 position = new Vector2(x * 16 + 8, y * 16 + 8);
            var tint = y == top ? new Vector3(.48f, .33f, .14f) :
                air ? new Vector3(.16f, .47f, .44f) : new Vector3(.11f, .20f, .19f);
            Lighting.AddLight(position, tint);
            if (!air) continue;

            if (y == bottom)
                Lighting.AddLight(position + new Vector2(8f, 32f), new Vector3(.15f, .32f, .29f));

            if (distanceX <= 2 && Math.Abs(here.Y - y) <= 2 && OlympusDarkSeaHazards.InSea(Player))
                Player.breath = Player.breathMax;

            if (Main.GameUpdateCount % 22 == (ulong)(y % 22))
            {
                Dust dust = Dust.NewDustPerfect(position + new Vector2(Main.rand.Next(-7, 8), -3f),
                    DustID.BreatheBubble, new Vector2(0f, -.85f), Scale: .8f);
                dust.noGravity = true;
            }
        }
    }

    private static bool HasChain(int x, int y)
    {
        Tile tile = Framing.GetTileSafely(x, y);
        return tile.HasTile && tile.TileType == TileID.Chain && tile.TileColor == PaintID.BrownPaint;
    }
}
