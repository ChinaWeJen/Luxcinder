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

        public override void SetStaticDefaults()
        {
            Main.RegisterItemAnimation(Item.type, new Terraria.DataStructures.DrawAnimationVertical(8, 9));
            ItemID.Sets.AnimatesAsSoul[Item.type] = true;

        }
        // 世界中的掉落物粒子效果（数量减少40%）

        public override void SetDefaults()
        {
            // 物品基本设置
            Item.width = 16;
            Item.height = 16;
            Item.maxStack = 9999;
            Item.rare = ItemRarityID.Green;
            Item.useTurn = true;
            Item.autoReuse = true;
            Item.useAnimation = 15;
            Item.useTime = 10;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.UseSound = SoundID.Tink;
            Item.value = Item.buyPrice(0, 0, 2, 0);
            Item.consumable = true;
            Item.createTile = ModContent.TileType<QuenchedTile>();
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
    }
}
