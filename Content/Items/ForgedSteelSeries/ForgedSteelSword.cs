using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.Audio;

using System;
using Luxcinder.Content.Items.Placement;
using Luxcinder.Common.GlobalInstance.Items;
using Luxcinder.Content.Tiles.Building;

namespace Luxcinder.Content.Items.ForgedSteelSeries
{
    public class ForgedSteelSword : ModItem
    {
        // 新常量定义
        private const float SmallDamageChance = 0.9f; // 调高15伤害概率
        private const float MediumDamageChance = 0.125f; // 26伤害概率减半
        private const float HighDamageChance = 0.015f; // 40伤害概率减半
        private const int SmallDamageValue = 15;
        private const int MediumDamageValue = 26;      
        private const int HighDamageValue = 40;


        public override void SetStaticDefaults()
        {
            ItemID.Sets.SortingPriorityMaterials[Item.type] = 60; // 影响物品在材料列表中的排序位置
        }

        public override void SetDefaults()
        {
            Item.width = Item.height = 40;
            Item.damage = 20;
            Item.DamageType = DamageClass.Melee;
            Item.useTime = Item.useAnimation = 22;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.UseSound = SoundID.Item1;
            Item.rare = ItemRarityID.Green;
		 	Item.value = Item.sellPrice(0, 0, 12, 0);
            Item.knockBack = 5f;
            Item.autoReuse = true;
        }
        //下次别用AI写模组了
        //给武器增加的基础暴击率在SD里面写是不可能起效果的
        public override void ModifyWeaponCrit(Player player, ref float crit) => crit += 3;

        // 音效路径
        private const string SlashSoundPath = "Luxcinder/Assets/Sounds/WeaponSounds/BlackWeapons/SlashingSoundEffect01";

        // 优化后的伤害计算逻辑
        public override void ModifyHitNPC(Player player, NPC target, ref NPC.HitModifiers modifiers)
        {
            float randomChance = Main.rand.NextFloat();
            int damageValue = Item.damage; // 默认伤害值

            // 根据概率设置伤害值
            if (randomChance < HighDamageChance)
            {
                damageValue = HighDamageValue;
                modifiers.Knockback *= 100f; // 超强击退效果
                SoundEngine.PlaySound(new SoundStyle(SlashSoundPath), target.Center); // 高伤害音效
                
                // 生成血喷射粒子效果
                for (int i = 0; i < 15; i++)
                {
                    Vector2 velocity = new Vector2(
                        Main.rand.NextFloat(-5f, 5f),
                        Main.rand.NextFloat(-5f, 0f)
                    );
                    Dust.NewDustPerfect(
                        target.Center,
                        DustID.Blood,
                        velocity,
                        Alpha: 100,
                        newColor: Color.Red,
                        Scale: 1.5f
                    );
                }
            }
            else if (randomChance < MediumDamageChance)
            {
                damageValue = MediumDamageValue;
                modifiers.Knockback *= 40f; // 超强击退效果
                SoundEngine.PlaySound(new SoundStyle(SlashSoundPath), target.Center); // 中等伤害音效
            }
            else if (randomChance < SmallDamageChance)
            {
                damageValue = SmallDamageValue;
            }

            Item.damage = damageValue;
        }

        // 优化后的暴击特效生成逻辑
        public override void OnHitNPC(Player player, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (!hit.Crit) return; // 非暴击时跳过

            // 生成10个血色粒子（优化性能）
            for (int i = 0; i < 10; i++)
            {
                Vector2 velocity = new Vector2(
                    Main.rand.NextFloat(-3f, 3f),
                    Main.rand.NextFloat(-3f, 3f)
                );

                Dust.NewDustPerfect(
                    target.Center, // 粒子生成位置（NPC中心）
                    DustID.Blood,  // 粒子类型（血色）
                    velocity,      // 粒子速度
                    Alpha: 50,     // 透明度
                    newColor: new Color(255, 50, 50), // 粒子颜色
                    Scale: 1.2f     // 粒子大小
                );
            }
        }

        // 合成配方（示例）
        public override void AddRecipes()
        {
            CreateRecipe().
                AddIngredient<ForgedSteelIngot>(12).
                AddRecipeGroup(LuxRecipeGroup.AnyGoldBar, 5).
                AddTile<global::Luxcinder.Content.Tiles.Building.ForgedSteelAnvil>().
                Register();
        }
    }
}
