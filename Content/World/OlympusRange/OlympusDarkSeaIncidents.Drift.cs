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
    private float DriftX => _origin - _direction * (Seconds * 8.5f + MathF.Sin(Seconds * 1.3f) * 3f);

    internal DriftPose DriftTransform
    {
        get
        {
            float sink = _emptiedAt > 0 ? 34f * Fade(_emptiedAt, _emptiedAt + 65, _age)
                : 32f * Fade(DriftSinking, DriftLife, _age);
            return new DriftPose(new Vector2(DriftX, Surface + _driftMotion.Position.X + sink),
                _driftMotion.Position.Y);
        }
    }

    internal readonly struct DriftPose(Vector2 center, float rotation)
    {
        private readonly Vector2 _axis = new(MathF.Cos(rotation), MathF.Sin(rotation));
        internal Vector2 Center { get; } = center;
        internal float Rotation { get; } = rotation;
        internal float VerticalScale => _axis.X;
        internal Vector2 ToWorld(Vector2 local) => Center + new Vector2(
            local.X * _axis.X - local.Y * _axis.Y, local.X * _axis.Y + local.Y * _axis.X);
        internal Vector2 ToLocal(Vector2 world)
        {
            Vector2 offset = world - Center;
            return new Vector2(offset.X * _axis.X + offset.Y * _axis.Y, offset.Y * _axis.X - offset.X * _axis.Y);
        }
    }

    internal static float DriftWaterlineAt(float x, Vector3 phases) =>
        Surface - OlympusStormSea.LiftAt(x, phases) -
        2.6f * MathF.Sin(x * .0039f + phases.Y + 1.1f) - 2f * MathF.Sin(x * .025f + phases.X);

    private void UpdateDriftMotion(bool reset = false)
    {
        Vector3 phases = OlympusStormSea.Phases;
        float x = DriftX;
        bool tree = Kind == Incident.Driftwood;
        float halfSpan = tree ? 23f : 52f;
        float left = DriftWaterlineAt(x - halfSpan, phases);
        float right = DriftWaterlineAt(x + halfSpan, phases);
        float middle = DriftWaterlineAt(x, phases);
        float pitch = MathF.Atan2(right - left, 2f * halfSpan);
        Vector2 target = new((left + 2f * middle + right) * .25f - Surface,
            Math.Clamp(pitch * (tree ? 1.35f : 1f), -.28f, .28f));
        if (reset) _driftMotion.Reset(target);
        else _driftMotion.Update(target, 1f / 60f);
    }

    internal static Rectangle SodCell(int cell) =>
        new(-64 + 32 * cell, -(cell is 0 or 3 ? 23 : 28), 32, 33);

    private int HitCell(Point hit)
    {
        if (Kind == Incident.Driftwood)
        {
            bool hasCrown = _remaining > TreeCrownThreshold;
            bool trunk = new Rectangle(-10, hasCrown ? -56 : -24, 20, hasCrown ? 67 : 35).Contains(hit);
            bool roots = new Rectangle(-25, -9, 50, 20).Contains(hit);
            bool crown = hasCrown && new Rectangle(-37, -108, 74, 66).Contains(hit);
            return trunk || roots || crown ? 0 : -1;
        }
        for (int cell = 0; cell < SodCellCount; cell++)
            if ((_sunkCells & 1 << cell) == 0 && SodCell(cell).Contains(hit))
                return cell;
        return -1;
    }

    internal bool UseTool(Player player, Item tool, Point hit)
    {
        if (!Drift) return false;
        Point localHit = DriftTransform.ToLocal(hit.ToVector2()).Floor().ToPoint();
        if (!CanHit(player, tool, localHit, out _, out _)) return false;
        if (Main.netMode == NetmodeID.SinglePlayer)
            return Harvest(player, localHit);
        ModPacket packet = OpenPacket(Packet.Harvest);
        packet.Write(_serial);
        // The server checks reach using its current pose even if the wave moved during transit.
        packet.Write((short)localHit.X);
        packet.Write((short)localHit.Y);
        packet.Send();
        return true;
    }

    private bool CanHit(Player player, Item tool, Point localHit, out int cell, out Point worldHit)
    {
        cell = -1;
        worldHit = default;
        if (!OlympusDarkSea.Active || !Drift || _remaining <= 0 || _age >= DriftLife ||
            !player.active || player.dead || (Kind == Incident.Driftwood ? tool.axe <= 0 : tool.pick <= 0))
            return false;
        if (Math.Abs(player.velocity.X) > 4.6f || (cell = HitCell(localHit)) < 0)
            return false;
        worldHit = DriftTransform.ToWorld(localHit.ToVector2() + new Vector2(.5f)).ToPoint();
        return player.IsInTileInteractionRange(worldHit.X / 16, worldHit.Y / 16, TileReachCheckSettings.Simple);
    }

    private bool Harvest(Player player, Point localHit)
    {
        int index = player.whoAmI;
        Item tool = player.HeldItem;
        if (Main.GameUpdateCount < _nextToolHit[index] ||
            !CanHit(player, tool, localHit, out int cell, out Point hit)) return false;

        _nextToolHit[index] = Main.GameUpdateCount + (ulong)Math.Clamp(tool.useTime / 2, 4, 12);
        _lastHitCell = cell;
        IEntitySource source = player.GetSource_ItemUse(tool);
        Rectangle drop = new(hit.X - 7, hit.Y - 22, 14, 10);
        if (Kind == Incident.Driftwood)
        {
            _remaining = Math.Max(0, _remaining - Math.Clamp(tool.axe * 8, 24, 57));
            if (_remaining == 0)
            {
                Item.NewItem(source, drop, ItemID.Wood, Main.rand.Next(9, 16));
                if (Main.rand.NextBool(4)) Item.NewItem(source, drop, ItemID.Acorn);
            }
        }
        else
        {
            _sunkCells |= 1 << cell;
            _remaining--;
            Item.NewItem(source, drop, ItemID.DirtBlock, cell % 2 == 0 ? 2 : 1);
            if (cell == 2 && Main.rand.NextBool()) Item.NewItem(source, drop, ItemID.ClayBlock, Main.rand.Next(1, 3));
        }
        if (_remaining == 0) _emptiedAt = Math.Max(_age, 1);
        if (Main.netMode == NetmodeID.SinglePlayer) ShowHarvest(_remaining == 0);
        Publish();
        return true;
    }

    private void ShowHarvest(bool final)
    {
        Vector2 local = Kind == Incident.Sod && _lastHitCell >= 0
            ? SodCell(_lastHitCell).Center.ToVector2()
            : new Vector2(0, -19f);
        Vector2 position = DriftTransform.ToWorld(local);
        float pitch = Kind == Incident.Driftwood ? -.11f : .02f;
        SoundEngine.PlaySound(SoundID.Dig with { Volume = final ? .66f : .46f, Pitch = pitch }, position);
        int dust = Kind == Incident.Driftwood ? DustID.WoodFurniture : DustID.Dirt;
        for (int i = 0; i < (final ? 15 : 7); i++)
            Dust.NewDust(position - new Vector2(12f, 7f), 24, 14, dust, Main.rand.NextFloat(-1.7f, 1.7f), -2f);
    }
}
