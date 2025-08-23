using Terraria;
using Terraria.ID;
using Terraria.GameContent.Creative;
using Terraria.ModLoader;
using Luxcinder.Content.Tiles.Building;
using Luxcinder.Content.Players;

namespace Luxcinder.Content.Items.ForgedSteelSeries
{
    public class ForgedSteelShield : ModItem
    {

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 28;
		 	Item.value = Item.sellPrice(0, 0, 5, 0);
            Item.rare = 2;; // 绿色
            Item.accessory = true;
            Item.defense = 1;
        }

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            if (player.statDefense < 20)
            {
                player.statDefense += 3; // 额外3点防御
            }

            // 抵抗30点伤害，冷却20秒
            var modPlayer = player.GetModPlayer<LuxcinderPlayer>();
            if (modPlayer.shieldCooldown <= 0)
            {
                player.endurance += 0.3f; // 30%伤害减免
                modPlayer.shieldCooldown = 20 * 60; // 20秒冷却（以帧为单位）
            }
            else
            {
                modPlayer.shieldCooldown--;
            }
        }
        public override void AddRecipes()
		{
			Recipe recipe = CreateRecipe();
			recipe.AddIngredient<ForgedSteelIngot>(10); // 与原版铂金斧材料数量一致
			recipe.AddIngredient(ItemID.Wood, 8); // 添加木材作为辅助材料
			recipe.AddTile<StoneBlastFurnace>()
			.AddTile(TileID.Anvils)
			.Register();
		}
    }
}