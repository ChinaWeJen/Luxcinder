using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Tiles.Block;
using Luxcinder.Content.Tiles.Building;

namespace Luxcinder.Content.Items.QuenchedSeries
{
    public class Quenched : ModItem
    {

        // 世界中的掉落物粒子效果（数量减少40%）

        public override void SetDefaults()
        {
             Main.RegisterItemAnimation(Item.type, new Terraria.DataStructures.DrawAnimationVertical(8, 9));
			ItemID.Sets.AnimatesAsSoul[Item.type] = true;
            // 物品基本设置
            Item.width = 16;    // 物品宽度（像素）
            Item.height = 16;   // 物品高度（像素）
            Item.maxStack = 999; // 最大堆叠数量

            Item.useTurn = true; // 使用时会转向
            Item.autoReuse = true; // 自动重复使用
            Item.useAnimation = 15; // 使用动画时间
            Item.useTime = 10;     // 使用间隔时间
            Item.useStyle = ItemUseStyleID.Swing; // 使用动作
            Item.UseSound = SoundID.Tink; // 金属放置音效
            Item.value = Item.buyPrice(0,0,60,0); //售卖价值
            Item.consumable = true; // 物品会被消耗

            // 设置放置的Tile类型
            Item.createTile = ModContent.TileType<QuenchedTile>();

            // 物品稀有度
            Item.rare = ItemRarityID.Orange;
            // ItemRarityID.White`（白色）：适合基础材料，如矿石、木材等。
            // ItemRarityID.Blue/Green`（蓝/绿）：适合早期游戏装备或普通魔法物品。
            // ItemRarityID.Orange/LightRed`（橙/浅红）：适合Boss掉落或困难模式初期装备。
            // ItemRarityID.Pink/LightPurple`（粉/浅紫）：适合后期高级装备。
            // ItemRarityID.Yellow/Red`（黄/红）：适合终极装备或大师模式专属物品。
        }
        
        public override void PostDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, float rotation, float scale, int whoAmI)
        {
            if (Item == null || Item.IsAir)
                return;

            // 保留动图逻辑


            // 10%几率生成世界中的火焰粒子（视觉反馈）
            if (Main.rand.NextBool(10))
            {
                Dust fire = Dust.NewDustDirect(
                    Item.position,
                    Item.width,
                    Item.height,
                    DustID.Torch,
                    Main.rand.NextFloat(-0.5f, 0.5f),
                    Main.rand.NextFloat(-0.5f, 0.5f),
                    150, // 半透明
                    new Color(255, 150, 50, 150), // 橙黄色
                    1.2f
                );
                if (fire != null)
                {
                    fire.noGravity = true;
                    fire.fadeIn = 0.8f;
                    fire.velocity *= 0.6f;
                }
            }
        }

        // 可选：添加合成配方

        }
    }
