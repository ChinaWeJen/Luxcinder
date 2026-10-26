#nullable enable
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Luxcinder.Content.World.OlympusRange;

namespace Luxcinder.Content.Tiles.Building.AncientPrayerHand;

public sealed class PrayerHandRevealSystem : ModSystem
{
    public const float InteractionRangePixels = 240f;

    private static Point _topLeft;
    private static bool _hasLocation;
    private static bool _revealed;
    private static bool _pendingWorldScan = true;

    public override void OnWorldLoad()
    {
        Clear();
        _pendingWorldScan = true;
    }

    public override void PostUpdateWorld()
    {
        if (_pendingWorldScan && !Main.gameMenu)
        {
            _pendingWorldScan = false;
            RecoverGeneratedSiteFromWorld();
        }
    }

    public override void OnWorldUnload() => Clear();

    public override void SaveWorldData(TagCompound tag)
    {
        if (!_hasLocation)
            return;

        tag["PrayerHandX"] = _topLeft.X;
        tag["PrayerHandY"] = _topLeft.Y;
        tag["PrayerHandRevealed"] = _revealed;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Clear();
        if (!tag.ContainsKey("PrayerHandX") || !tag.ContainsKey("PrayerHandY"))
            return;

        _topLeft = new Point(tag.GetInt("PrayerHandX"), tag.GetInt("PrayerHandY"));
        _hasLocation = true;
        _revealed = tag.GetBool("PrayerHandRevealed");
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(_hasLocation);
        if (!_hasLocation)
            return;

        writer.Write(_topLeft.X);
        writer.Write(_topLeft.Y);
        writer.Write(_revealed);
    }

    public override void NetReceive(BinaryReader reader)
    {
        Clear();
        if (!reader.ReadBoolean())
            return;

        _topLeft = new Point(reader.ReadInt32(), reader.ReadInt32());
        _hasLocation = true;
        _revealed = reader.ReadBoolean();
    }

    public static void RegisterGeneratedSite(Point topLeft)
    {
        if (_hasLocation)
            return;

        _topLeft = topLeft;
        _hasLocation = true;
        _revealed = false;
    }

    private static void RecoverGeneratedSiteFromWorld()
    {
        if (_hasLocation || Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (OlympusRangeWorldSystem.TryGetTempleBounds(out int left, out int right, out int top, out int bottom))
        {
            if (ScanForCompleteHand(left, right, top, bottom))
                return;
        }

        ScanForCompleteHand(2, Main.maxTilesX - 2, 2, Main.maxTilesY - 2);
    }

    private static bool ScanForCompleteHand(int left, int right, int top, int bottom)
    {
        int handType = ModContent.TileType<AncientPrayerHandTile>();
        int frameWidth = AncientPrayerHandTile.Width * AncientPrayerHandTile.FrameStep;
        int frameHeight = AncientPrayerHandTile.Height * AncientPrayerHandTile.FrameStep;
        int xLo = Math.Max(2, left);
        int xHi = Math.Min(Main.maxTilesX - 2, right);
        int yLo = Math.Max(2, top);
        int yHi = Math.Min(Main.maxTilesY - 2, bottom);
        for (int x = xLo; x < xHi; x++)
        {
            for (int y = yLo; y < yHi; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile is not { HasTile: true } || tile.TileType != handType)
                    continue;

                int localFrameX = PositiveModulo(tile.TileFrameX, frameWidth) / AncientPrayerHandTile.FrameStep;
                int localFrameY = PositiveModulo(tile.TileFrameY, frameHeight) / AncientPrayerHandTile.FrameStep;
                Point topLeft = new(x - localFrameX, y - localFrameY);
                if (topLeft.X < 2 || topLeft.Y < 2 ||
                    topLeft.X + AncientPrayerHandTile.Width >= Main.maxTilesX - 2 ||
                    topLeft.Y + AncientPrayerHandTile.Height >= Main.maxTilesY - 2)
                {
                    continue;
                }

                if (!HasCompleteFootprint(topLeft.X, topLeft.Y, handType))
                    continue;

                RegisterGeneratedSite(topLeft);
                return true;
            }
        }

        return false;
    }

    private static bool HasCompleteFootprint(int topLeftX, int topLeftY, int handType)
    {
        if (!WorldGen.InWorld(topLeftX, topLeftY, 1) ||
            !WorldGen.InWorld(topLeftX + AncientPrayerHandTile.Width - 1, topLeftY + AncientPrayerHandTile.Height - 1, 1))
        {
            return false;
        }

        for (int x = 0; x < AncientPrayerHandTile.Width; x++)
        for (int y = 0; y < AncientPrayerHandTile.Height; y++)
        {
            Tile tile = Main.tile[topLeftX + x, topLeftY + y];
            if (tile is not { HasTile: true } || tile.TileType != handType)
                return false;
        }

        return true;
    }

    public static bool IsHidden(int tileX, int tileY)
    {
        return !_revealed
            && (!_hasLocation
                || (tileX >= _topLeft.X && tileX < _topLeft.X + AncientPrayerHandTile.Width &&
                    tileY >= _topLeft.Y && tileY < _topLeft.Y + AncientPrayerHandTile.Height));
    }

    public static bool IsFoundationTile(int tileX, int tileY)
    {
        if (!_hasLocation || _revealed)
            return false;

        int foundationY = _topLeft.Y + AncientPrayerHandTile.Height;
        return tileY == foundationY
            && tileX >= _topLeft.X
            && tileX < _topLeft.X + AncientPrayerHandTile.Width;
    }

    public static bool IsRevealed => _revealed;

    public static bool TryReveal(Player player, Point topLeft)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || _revealed)
            return false;

        Rectangle bounds = new(
            topLeft.X * 16,
            topLeft.Y * 16,
            AncientPrayerHandTile.Width * 16,
            AncientPrayerHandTile.Height * 16);
        float clampX = MathHelper.Clamp(player.Center.X, bounds.Left, bounds.Right);
        float clampY = MathHelper.Clamp(player.Center.Y, bounds.Top, bounds.Bottom);
        if (Vector2.Distance(player.Center, new Vector2(clampX, clampY)) > InteractionRangePixels)
            return false;

        if (!_hasLocation)
        {
            _topLeft = topLeft;
            _hasLocation = true;
        }

        _revealed = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
        return true;
    }

    private static int PositiveModulo(int value, int divisor)
    {
        int result = value % divisor;
        return result < 0 ? result + divisor : result;
    }

    private static void Clear()
    {
        _topLeft = default;
        _hasLocation = false;
        _revealed = false;
    }
}