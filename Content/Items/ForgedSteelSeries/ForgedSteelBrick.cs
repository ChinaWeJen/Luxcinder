using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.ForgedSteelSeries
{
    public class ForgedSteelBrick : ModItem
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
            Item.value = Item.sellPrice(0, 0, 5, 0);
            Item.useAnimation = 15;
            Item.useTime = 10;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.consumable = true;
            Item.rare = 2;; // 绿色
            Item.createTile = ModContent.TileType<Tiles.Block.ForgedSteelBrickFrameDiagram>();
        }

        public override void AddRecipes()
        {
            // 新合成：2个黑铁锭 → 5个黑铁砖（需在高炉附近合成）
			Recipe recipe = CreateRecipe();
			recipe.AddIngredient<ForgedSteelIngot>(10); // 与原版铂金斧材料数量一致
			recipe.AddIngredient(ItemID.Wood, 8); // 添加木材作为辅助材料
			recipe.AddTile<StoneBlastFurnace>()
			.AddTile(TileID.Anvils)
			.Register();
            

        }
    }
}