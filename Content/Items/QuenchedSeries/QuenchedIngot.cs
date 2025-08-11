
using Luxcinder.Content.Items.ForgedSteelSeries;
using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.QuenchedSeries
{
    public class QuenchedIngot : ModItem
    {
        public override void SetStaticDefaults()
        {

            ItemID.Sets.SortingPriorityMaterials[Item.type] = 90;
            Main.RegisterItemAnimation(Item.type, new Terraria.DataStructures.DrawAnimationVertical(8, 9));
			ItemID.Sets.AnimatesAsSoul[Item.type] = true;
        }


        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 24;
            Item.maxStack = 999;
            Item.value = Item.buyPrice(0,1,0,0); //售卖价值

            // 使用 Swing 或 Throwing 而不是 SwingThrow
            Item.useStyle = ItemUseStyleID.Swing; // 或者 ItemUseStyleID.Throwing
            Item.useTime = 15;
            Item.useAnimation = 15;
            Item.useTurn = true;
            Item.autoReuse = true;

            Item.placeStyle = 0;

            // 物品稀有度
            Item.rare = ItemRarityID.Orange;
            // ItemRarityID.White`（白色）：适合基础材料，如矿石、木材等。
            // ItemRarityID.Blue/Green`（蓝/绿）：适合早期游戏装备或普通魔法物品。
            // ItemRarityID.Orange/LightRed`（橙/浅红）：适合Boss掉落或困难模式初期装备。
            // ItemRarityID.Pink/LightPurple`（粉/浅紫）：适合后期高级装备。
            // ItemRarityID.Yellow/Red`（黄/红）：适合终极装备或大师模式专属物品。
        }

        public override void AddRecipes()
        {
            CreateRecipe(1) // 产出2个
                .AddIngredient(ModContent.ItemType<Quenched>(), 1)
                .AddIngredient(ModContent.ItemType<ForgedSteelIngot>(), 2)
                .AddIngredient(ItemID.DemoniteBar, 1) // 暗影锭
                .AddTile(TileID.Hellforge) // 地狱熔炉
                .AddTile<StoneBlastFurnace>()
                .Register();

            CreateRecipe(1) // 产出2个
                .AddIngredient(ModContent.ItemType<Quenched>(), 1)
                .AddIngredient(ModContent.ItemType<ForgedSteelIngot>(), 2)
                .AddIngredient(ItemID.CrimtaneBar, 1) // 血腥锭
                .AddTile(TileID.Hellforge) // 地狱熔炉
                .AddTile<StoneBlastFurnace>()
                .Register();
        }

        public override void PostUpdate()
        {
            Lighting.AddLight(Item.Center, 0.8f, 0.4f, 0.1f); // 红橙色发光效果
        }
    }
}