#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Luxcinder.Functions.Features.WorldInteraction;
using Luxcinder.Functions.Features.Blueprints;
using Luxcinder.Functions.Networking;

namespace Luxcinder.Content.Tiles.Building.DimLightStoneTabletA
{

    public sealed class DimLightStoneTablet : ModTile
    {
        internal const int TileWidth = 15;
        internal const int TileHeight = 26;
        internal const float InteractionRangePixels = 720f;

        private const int FrameStep = 18;

        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = false;

            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
            TileObjectData.newTile.Width = TileWidth;
            TileObjectData.newTile.Height = TileHeight;

            TileObjectData.newTile.CoordinateHeights = new int[TileHeight];
            for (int i = 0; i < TileHeight; i++)
                TileObjectData.newTile.CoordinateHeights[i] = 16;

            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            TileObjectData.newTile.Origin = new Point16(7, 23);
            TileObjectData.newTile.AnchorBottom = new AnchorData(
                AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide,
                TileObjectData.newTile.Width,
                0);

            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

            TileObjectData.addTile(Type);
            AddMapEntry(new Color(120, 120, 130), CreateMapEntryName());

            WorldBuildingInteractionRegistry.Register(new WorldBuildingInteractionDefinition
            {
                TileType = Type,
                WidthTiles = TileWidth,
                HeightTiles = TileHeight,
                ResolveTopLeft = (x, y) => TryGetTopLeft(x, y, out Point topLeft) ? topLeft : null,
                HoverDelaySeconds = 2f,
                InteractionRangePixels = InteractionRangePixels,
                HighlightStrength = 0.20f,
            });
        }

        public override bool RightClick(int i, int j)
        {
            if (Main.dedServ)
                return false;
            Player player = Main.LocalPlayer;
            if (player is not { active: true, dead: false })
                return false;

            int itemType = GetOfferedItem(player);
            if (!MemoryTabletScene.IsClue(itemType) || !TryGetTopLeft(i, j, out Point topLeft) ||
                DistanceToBounds(topLeft, player.Center) > InteractionRangePixels ||
                StrangeConstructionAnimationSystem.IsAnimating(topLeft.X, topLeft.Y))
                return false;

            if (Main.netMode == NetmodeID.MultiplayerClient)
                LuxNet.RequestTabletProjection(Mod, topLeft, itemType);
            else
                MemoryTabletScene.TryProject(player, topLeft, itemType);
            return true;
        }

        private static int GetOfferedItem(Player player) =>
            Main.mouseItem is { IsAir: false } cursor ? cursor.type : player.HeldItem.type;

        public override void MouseOver(int i, int j)
        {
            Player player = Main.LocalPlayer;
            if (player == null || !player.active || !TryGetTopLeft(i, j, out Point topLeft))
                return;

            int itemType = GetOfferedItem(player);
            if (!MemoryTabletScene.IsClue(itemType) || DistanceToBounds(topLeft, player.Center) > InteractionRangePixels)
                return;

            player.noThrow = 2;
            player.cursorItemIconEnabled = true;
            player.cursorItemIconID = itemType;
        }

        public override void KillMultiTile(int i, int j, int frameX, int frameY) =>
            MemoryTabletScene.Remove(new Point(i, j));

        public override void NumDust(int i, int j, bool fail, ref int num) => num = fail ? 1 : 3;

        private static bool IsTopLeft(int i, int j)
        {
            Tile tile = Main.tile[i, j];
            if (tile == null || !tile.HasTile)
                return false;

            int frameWidthPixels = TileWidth * FrameStep;
            int frameHeightPixels = TileHeight * FrameStep;
            return tile.TileFrameX % frameWidthPixels == 0 && tile.TileFrameY % frameHeightPixels == 0;
        }
        internal static bool TryGetTopLeft(int i, int j, out Point topLeft)
        {
            topLeft = default;
            if (!WorldGen.InWorld(i, j, 1))
                return false;

            Tile tile = Main.tile[i, j];
            int tileType = ModContent.TileType<DimLightStoneTablet>();
            if (tile == null || !tile.HasTile || tile.TileType != tileType)
                return false;

            int frameWidthPixels = TileWidth * FrameStep;
            int frameHeightPixels = TileHeight * FrameStep;
            int localX = tile.TileFrameX % frameWidthPixels / FrameStep;
            int localY = tile.TileFrameY % frameHeightPixels / FrameStep;
            topLeft = new Point(i - localX, j - localY);
            return IsValidTopLeft(topLeft);
        }

        internal static bool IsValidTopLeft(Point topLeft)
        {
            if (!WorldGen.InWorld(topLeft.X, topLeft.Y, 1) ||
                !WorldGen.InWorld(topLeft.X + TileWidth - 1, topLeft.Y + TileHeight - 1, 1))
                return false;

            Tile tile = Main.tile[topLeft.X, topLeft.Y];
            return tile is { HasTile: true } &&
                   tile.TileType == ModContent.TileType<DimLightStoneTablet>() &&
                   IsTopLeft(topLeft.X, topLeft.Y);
        }

        internal static Rectangle GetWorldBounds(Point topLeft)
            => new(topLeft.X * 16, topLeft.Y * 16, TileWidth * 16, TileHeight * 16);

        internal static float DistanceToBounds(Point topLeft, Vector2 point)
        {
            Rectangle bounds = GetWorldBounds(topLeft);
            float x = MathHelper.Clamp(point.X, bounds.Left, bounds.Right);
            float y = MathHelper.Clamp(point.Y, bounds.Top, bounds.Bottom);
            return Vector2.Distance(point, new Vector2(x, y));
        }

    }
}
