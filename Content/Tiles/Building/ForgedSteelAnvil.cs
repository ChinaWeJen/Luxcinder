using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.ObjectData;
using Terraria.DataStructures;
using Terraria.Enums;
namespace Luxcinder.Content.Tiles.Building
{
    public class ForgedSteelAnvil : ModTile
    {
         public override void SetStaticDefaults()
        {
            // 设置瓦片的重要属性
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = true;
            AdjTiles = new[] { (int)TileID.Anvils };

            // 从预定义样式复制数据
            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x2);
            TileObjectData.newTile.Width = 3; // 设置宽度
            TileObjectData.newTile.Height = 2; // 设置高度

            // 设置每个瓦片在Y轴上的高度
            TileObjectData.newTile.CoordinateHeights = new int[] { 16, 16 };
            // 设置每个瓦片在X轴上的宽度
            TileObjectData.newTile.CoordinateWidth = 16;
            // 设置瓦片之间的间距
            TileObjectData.newTile.CoordinatePadding = 2;

            // 设置瓦片底部的锚点
            TileObjectData.newTile.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide, TileObjectData.newTile.Width, 0);

            // 添加瓦片到游戏中
            TileObjectData.addTile(Type);
            AddMapEntry(new Color(112, 124, 138), CreateMapEntryName());
        }
    }
}
