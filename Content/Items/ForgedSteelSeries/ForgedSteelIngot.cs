using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;
using Terraria;
using Terraria.Audio;
using Luxcinder.Content.Tiles.Building;
using Terraria.DataStructures;
using Luxcinder.Common.GlobalInstance.Items; // 引入音效命名空间

namespace Luxcinder.Content.Items.ForgedSteelSeries
{
    public class ForgedSteelIngot : ModItem
    {
        public override void SetStaticDefaults()
        {
            CreativeItemSacrificesCatalog.Instance.SacrificeCountNeededByItemId[Type] = 2;

            Main.RegisterItemAnimation(Item.type, new DrawAnimationVertical(8, 6));
            ItemID.Sets.AnimatesAsSoul[Item.type] = true;
        }

        public override void SetDefaults()
        {
            Item.width = 32;
            Item.height = 26;
            Item.value = Item.sellPrice(silver: 1);
            Item.rare = 1;
            ; // 蓝色
            Item.maxStack = 999;
            Item.value = Item.sellPrice(0, 0, 5, 0);
            Item.useStyle = ItemUseStyleID.Swing;
            Item.useTurn = true;
            Item.useAnimation = 15;
        }
        public override void AddRecipes()
        {
            CreateRecipe().
                AddRecipeGroup(RecipeGroupID.IronBar, 2).
                AddRecipeGroup(LuxRecipeGroup.AnyCopperBar).
                AddTile<StoneBlastFurnaceTile>().
                Register();
        }
    }
}
