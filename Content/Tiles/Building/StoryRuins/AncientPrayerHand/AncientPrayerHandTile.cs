using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Luxcinder.Content.Tiles.Building.StoryRuins
{
    public class AncientPrayerHandTile : ModTile
    {
        public override string Texture => "Luxcinder/Content/Tiles/Building/StoryRuins/AncientPrayerHand/AncientPrayerHandTile";

        public const int Width = 19;
        public const int Height = 9;
        public const int FrameStep = 18;

        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = false;
            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;

            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
            TileObjectData.newTile.Width = Width;
            TileObjectData.newTile.Height = Height;
            TileObjectData.newTile.CoordinateHeights = new int[Height];
            for (int i = 0; i < Height; i++)
                TileObjectData.newTile.CoordinateHeights[i] = 16;
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            TileObjectData.newTile.Origin = new Point16(Width / 2, Height - 1);
            TileObjectData.newTile.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide, Width, 0);
            TileObjectData.addTile(Type);

            AddMapEntry(Color.Black, CreateMapEntryName());
            AddMapEntry(new Color(120, 110, 130), CreateMapEntryName());
        }

        public override ushort GetMapOption(int i, int j)
            => PrayerHandRevealSystem.IsHidden(i, j) ? (ushort)0 : (ushort)1;

        public override void PlaceInWorld(int i, int j, Item item)
        {
            if (TryGetTopLeft(i, j, out Point topLeft) && Main.netMode != NetmodeID.MultiplayerClient)
                PrayerHandRevealSystem.RegisterGeneratedSite(topLeft);
        }

        public override bool RightClick(int i, int j)
        {
            if (!PrayerHandRevealSystem.IsHidden(i, j))
                return false;

            if (!TryGetTopLeft(i, j, out Point topLeft) || !PrayerHandRevealSystem.TryReveal(Main.player[Main.myPlayer], topLeft))
                return true;

            return true;
        }

        private static bool TryGetTopLeft(int tileX, int tileY, out Point topLeft)
        {
            topLeft = default;
            if (!WorldGen.InWorld(tileX, tileY, 1))
                return false;

            Tile tile = Main.tile[tileX, tileY];
            if (tile is not { HasTile: true } || tile.TileType != ModContent.TileType<AncientPrayerHandTile>())
                return false;

            int frameWidth = Width * FrameStep;
            int frameHeight = Height * FrameStep;
            int localFrameX = PositiveModulo(tile.TileFrameX, frameWidth);
            int localFrameY = PositiveModulo(tile.TileFrameY, frameHeight);
            topLeft = new Point(tileX - localFrameX / FrameStep, tileY - localFrameY / FrameStep);
            return topLeft.X >= 0 && topLeft.Y >= 0 &&
                topLeft.X + Width <= Main.maxTilesX &&
                topLeft.Y + Height <= Main.maxTilesY;
        }

        private static int PositiveModulo(int value, int divisor)
        {
            int result = value % divisor;
            return result < 0 ? result + divisor : result;
        }

        public override void NumDust(int i, int j, bool fail, ref int num) => num = fail ? 1 : 3;
    }
}
