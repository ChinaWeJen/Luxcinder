
using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;
using Luxcinder.Content.Items.ForgedSteelSeries;
using Luxcinder.Content.Items.QuenchedSeries;
using Luxcinder.Content.Tiles.Building;
using Terraria;
using Terraria.GameContent.Creative;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.CompoundAccessories
{
    /// <summary>
    /// 塔尔塔罗斯之盾 - 提供生命值、防御和近战增强效果
    /// </summary>
    public class InitialEmbers : ModItem
    {
        public override void SetStaticDefaults()
        {
            Main.RegisterItemAnimation(Item.type, new Terraria.DataStructures.DrawAnimationVertical(8, 8));
            ItemID.Sets.AnimatesAsSoul[Item.type] = true;
        }

        public override void SetDefaults()
        {
            // 基础属性
            Item.width = 20;
            Item.height = 20;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.LightRed;
            Item.defense = 1;

            // 使用属性
            Item.useStyle = ItemUseStyleID.None;//饰品无法挥动
            Item.useTime = 10;
            Item.useAnimation = 15;
            Item.useTurn = true;
            Item.autoReuse = false;
            Item.placeStyle = 0;

            // 饰品属性
            Item.accessory = true;

            // 价值(35金币)
            Item.value = Item.sellPrice(gold: 35);
        }

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            // 基础效果
            player.statLifeMax2 += 40;
            player.lifeRegen += 1;
            player.noKnockback = true;

            // 免疫效果
            player.buffImmune[BuffID.Burning] = true;
            player.buffImmune[BuffID.OnFire] = true;

            // 近战增强
            player.GetAttackSpeed(DamageClass.Melee) += 0.07f;
            player.GetCritChance(DamageClass.Melee) += 0.07f;
            player.GetDamage(DamageClass.Melee) += 0.15f;

            // 高生命值奖励
            if (player.statLifeMax2 >= 200)
            {
                player.statDefense += 1;
                player.GetDamage(DamageClass.Generic) += 0.03f;
            }
        }

        public override void AddRecipes()
        {

            CreateRecipe()
                .AddIngredient<ForgedSteelIngot>(10)
                .AddIngredient<QuenchedIngot>(4)
                .AddIngredient<MeatminCeshell>(20)
                .AddTile<global::Luxcinder.Content.Tiles.Building.ForgedSteelAnvil>()
                .Register();

            CreateRecipe()
                .AddIngredient<ForgedSteelIngot>(10)
                .AddIngredient<QuenchedIngot>(4)
                .AddIngredient<Bloodfang>(20)
                .AddTile<global::Luxcinder.Content.Tiles.Building.ForgedSteelAnvil>()
                .Register();
        }
    }
}
