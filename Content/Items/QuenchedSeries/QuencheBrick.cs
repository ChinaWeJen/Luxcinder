using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.QuenchedSeries
{
    public class QuencheBrick : ModItem
    {
        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 100;
        }

        public override void SetDefaults()
        {
            Item.width = 24; // 贴图宽度
            Item.height = 20; // 贴图高度
            Item.maxStack = 9999;
            Item.useTurn = true;
            Item.autoReuse = true;
            Item.useAnimation = 15;
            Item.useTime = 10;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.consumable = true;
            Item.createTile = ModContent.TileType<Tiles.Block.QuencheBrickFrameDiagram>();
            Item.value = Item.buyPrice(0, 0, 15, 0); //售卖价值
			Item.rare = 3;//橙色

        }

        public override void AddRecipes()
        {
            CreateRecipe(10)
                .AddIngredient<QuenchedIngot>()
                .AddTile<StoneBlastFurnaceTile>()
                .Register();
        }
    }
}
