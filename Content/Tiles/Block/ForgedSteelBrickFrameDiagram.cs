using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Block
{
    public class ForgedSteelBrickFrameDiagram : ModTile
    {
        public override void SetStaticDefaults()
        {
            // 基础物块属性
            Main.tileSolid[Type] = true; // 设置为固体物块，玩家无法穿过
            Main.tileMergeDirt[Type] = true; // 允许与泥土合并
            Main.tileBlockLight[Type] = true; // 阻挡光线
            Main.tileStone[Type] = true; // 标记为石头类物块

            // 挖掘属性
            MineResist = 2f; // 物块被挖掘时受到"伤害"的系数，越大则越难以破坏
            MinPick = 55;   // 能被挖掘需要的最小镐力（55对应金镐或更高）
            HitSound = SoundID.Tink; // 挖掘音效（金属敲击声）
            DustType = DustID.Iron;  // 挖掘时产生的粒子（金属粒子）

            // 发光和地图设置
            AddMapEntry(new Color(100, 100, 100), CreateMapEntryName()); // 地图上显示的颜色和名称
        }
    }
}

            
