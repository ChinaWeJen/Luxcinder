using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ID;
using Terraria.ObjectData;
using Terraria.DataStructures;
using Terraria.Enums;

namespace Luxcinder.Content.Tiles.Building
{
    public class StoneBlastFurnaceTile : ModTile
    {
        public override void SetStaticDefaults()
        {

            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = true;
            AdjTiles = new[] { (int)TileID.Furnaces };

            // 7宽9高的建筑
            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
            TileObjectData.newTile.Width = 7;
            TileObjectData.newTile.Height = 9;
            TileObjectData.newTile.CoordinateHeights = new int[] { 16, 16, 16, 16, 16, 16, 16, 16, 16 };
            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            TileObjectData.newTile.Origin = new Point16(6, 8); // 设置右下角为锚点
            TileObjectData.newTile.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide, TileObjectData.newTile.Width, 0);
            TileObjectData.addTile(Type);

            AnimationFrameHeight = 160; // 每帧高度160像素
            AddMapEntry(new Color(118, 86, 66), CreateMapEntryName());
        }

        public override void AnimateTile(ref int frame, ref int frameCounter)
        {
            // 4帧动画
            if (++frameCounter >= 6) // 每6帧切换一次
            {
                frameCounter = 0;
                frame = (frame + 1) % 4;
            }
        }

        public override void PostDraw(int i, int j, SpriteBatch spriteBatch)
        {


                // 随机产生少量粒子
                if (Main.rand.NextBool(30)) // 1/30几率产生粒子
                {
                    Vector2 position = new Vector2(i * 16, j * 16) - Main.screenPosition;

                    // 烟雾粒子
                    Dust dust = Dust.NewDustPerfect(
                        position + new Vector2(Main.rand.Next(7 * 16), Main.rand.Next(9 * 16)),
                        DustID.Smoke,
                        new Vector2(0, -0.5f),
                        100, Color.Gray, 0.8f);
                    dust.noGravity = true;

                    // 火焰粒子
                    if (Main.rand.NextBool(3)) // 1/3几率产生火焰
                    {
                        Dust.NewDustPerfect(
                            position + new Vector2(Main.rand.Next(7 * 16), Main.rand.Next(9 * 16)),
                            DustID.Firefly,
                            new Vector2(0, -0.8f),
                            100, Color.Orange, 1f);
                    }
                }
            }
        }
    }
