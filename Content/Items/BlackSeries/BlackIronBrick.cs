using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BlackSeries
{
    public class BlackIronBrick : ModItem
    {
        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 100;
        }

        public override void SetDefaults()
        {
            Item.width = 24; // 贴图宽度
            Item.height = 20; // 贴图高度
            Item.maxStack = 999;
            Item.useTurn = true;
            Item.autoReuse = true;
            Item.useAnimation = 15;
            Item.useTime = 10;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.consumable = true;
            Item.createTile = ModContent.TileType<Tiles.Block.BlackIronBrickFrameDiagram>();
        }

        public override void AddRecipes()
        {
            // 原版合成：1个铁锭 → 10个黑铁砖
            CreateRecipe(10)
                .AddIngredient(ItemID.IronBar, 1)
                .AddTile(TileID.Furnaces)
                .Register();

            // 新合成：2个黑铁锭 → 5个黑铁砖（需在高炉附近合成）
            CreateRecipe(5)
                .AddIngredient<BlackIronIngot>(2)
                .AddTile<GiantStoneBlastFurnace>()
                .Register();
        }
    }
}