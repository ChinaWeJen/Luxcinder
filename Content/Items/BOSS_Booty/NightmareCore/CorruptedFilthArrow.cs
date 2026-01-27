using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Projectiles;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    /// <summary>
    /// 污魇箭 - 特殊箭矢弹药，命中敌人造成溃烂debuff
    /// </summary>
    public class CorruptedFilthArrow : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 14;
            Item.height = 32;
            Item.maxStack = 999;
            Item.consumable = true;
            Item.damage = 8;
            Item.DamageType = DamageClass.Ranged;
            Item.knockBack = 2f;
            Item.value = Item.sellPrice(0, 0, 0, 10);
            Item.rare = ItemRarityID.Green;
            Item.shoot = ModContent.ProjectileType<CorruptedFilthArrowProjectile>();
            Item.shootSpeed = 3f;
            Item.ammo = AmmoID.Arrow;
        }

        public override void AddRecipes()
        {
            // 配方1: 使用腐化碎片
            CreateRecipe(50)
                .AddIngredient(ModContent.ItemType<DecayedFragments>(), 1)
                .AddIngredient(ItemID.WoodenArrow, 50)
                .AddTile(TileID.WorkBenches)
                .Register();

            // 配方2: 使用腐肉
            CreateRecipe(50)
                .AddIngredient(ItemID.RottenChunk, 2)
                .AddIngredient(ItemID.WoodenArrow, 50)
                .AddTile(TileID.WorkBenches)
                .Register();
        }
    }
}
