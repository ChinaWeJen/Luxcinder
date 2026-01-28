using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.DataStructures;
using Terraria.Audio;
using Terraria.Localization;
using Luxcinder.Content.Projectiles;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    /// <summary>
    /// 恶言轻弓 - 将任意箭矢转化为污魇箭，右键蓄力发射强化污魇箭
    /// </summary>
    public class MaliceWhisperBow : ModItem
    {
        // 蓄力计时器
        private int chargeTimer = 0;
        private const int MaxChargeTime = 60; // 1秒蓄力时间
        private const int HealthCost = 8; // 蓄力消耗的生命值
        private const int ChargeCooldown = 1800; // 右键蓄力冷却：30秒 = 1800帧

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 48;
            Item.damage = 18;
            Item.DamageType = DamageClass.Ranged;
            Item.useTime = 9;
            Item.useAnimation = 9;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.knockBack = 2.5f;
            Item.value = Item.buyPrice(gold: 5);
            Item.rare = ItemRarityID.Orange;
            Item.UseSound = SoundID.Item5;
            Item.autoReuse = true;
            Item.noMelee = true;
            Item.useAmmo = AmmoID.Arrow;
            Item.shoot = ProjectileID.WoodenArrowFriendly;
            Item.shootSpeed = 9f; // 9 方块/秒
            Item.channel = true; // 启用蓄力
        }

        public override bool AltFunctionUse(Player player)
        {
            return true; // 启用右键功能
        }

        public override bool CanUseItem(Player player)
        {
            if (player.altFunctionUse == 2)
            {
                // 检查右键蓄力冷却
                var modPlayer = player.GetModPlayer<MaliceWhisperBowPlayer>();
                if (modPlayer.chargeCooldown > 0)
                {
                    // 显示冷却时间
                    float secondsLeft = modPlayer.chargeCooldown / 60f;
                    CombatText.NewText(player.getRect(), Color.Gray, Language.GetTextValue("Mods.Luxcinder.Items.MaliceWhisperBow.OnCooldown", secondsLeft.ToString("F1")));
                    return false;
                }
                
                // 右键蓄力模式
                Item.useTime = 60;
                Item.useAnimation = 60;
                Item.autoReuse = false;
            }
            else
            {
                // 左键正常模式
                Item.useTime = 9;
                Item.useAnimation = 9;
                Item.autoReuse = true;
            }
            return base.CanUseItem(player);
        }

        public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
        {
            if (player.altFunctionUse != 2)
            {
                // 左键：将任意箭矢转化为污魇箭
                type = ModContent.ProjectileType<CorruptedFilthArrowProjectile>();
            }
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            if (player.altFunctionUse == 2)
            {
                // 右键：蓄力发射强化污魇箭

                // 检查玩家生命值是否足够
                if (player.statLife <= HealthCost)
                {
                    CombatText.NewText(player.getRect(), Color.Red, Language.GetTextValue("Mods.Luxcinder.Items.MaliceWhisperBow.NotEnoughHealth"));
                    return false;
                }

                // 消耗生命值
                player.statLife -= HealthCost;
                player.lifeRegenTime = 0;
                CombatText.NewText(player.getRect(), Color.Purple, Language.GetTextValue("Mods.Luxcinder.Items.MaliceWhisperBow.HealthCost", HealthCost));

                // 生命消耗的视觉效果
                for (int i = 0; i < 10; i++)
                {
                    Dust dust = Dust.NewDustDirect(
                        player.position,
                        player.width,
                        player.height,
                        DustID.LifeDrain,
                        Main.rand.NextFloat(-2f, 2f),
                        Main.rand.NextFloat(-2f, 2f),
                        100,
                        default,
                        1.2f
                    );
                    dust.noGravity = true;
                }

                // 发射强化污魇箭 - 更快的弹速
                Vector2 enhancedVelocity = velocity * 1.5f;

                int proj = Projectile.NewProjectile(
                    source,
                    position,
                    enhancedVelocity,
                    ModContent.ProjectileType<EnhancedCorruptedFilthArrow>(),
                    (int)(damage * 1.5f), // 1.5倍伤害
                    knockback * 1.2f,
                    player.whoAmI,
                    Item.damage // 传递武器基础伤害用于溃烂计算
                );

                // 设置30秒冷却
                var modPlayer = player.GetModPlayer<MaliceWhisperBowPlayer>();
                modPlayer.chargeCooldown = ChargeCooldown;

                // 播放特殊音效
                SoundEngine.PlaySound(SoundID.Item72 with { Pitch = -0.2f }, player.Center);

                // 蓄力完成的视觉效果
                for (int i = 0; i < 15; i++)
                {
                    Dust dust = Dust.NewDustDirect(
                        position,
                        8,
                        8,
                        DustID.PurpleTorch,
                        velocity.X * 0.5f + Main.rand.NextFloat(-1f, 1f),
                        velocity.Y * 0.5f + Main.rand.NextFloat(-1f, 1f),
                        100,
                        default,
                        1.5f
                    );
                    dust.noGravity = true;
                }

                return false; // 我们已经手动发射了弹幕
            }
            else
            {
                // 左键：发射普通污魇箭，传递武器伤害
                int proj = Projectile.NewProjectile(
                    source,
                    position,
                    velocity,
                    ModContent.ProjectileType<CorruptedFilthArrowProjectile>(),
                    damage,
                    knockback,
                    player.whoAmI,
                    Item.damage // 传递武器基础伤害
                );

                return false;
            }
        }

        public override Vector2? HoldoutOffset()
        {
            return new Vector2(-2, 0);
        }

        public override void AddRecipes()
        {
            // 配方1: 使用腐化材料
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<DecayedFragments>(), 8)
                .AddIngredient(ModContent.ItemType<NightmareEssence>(), 3)
                .AddIngredient(ItemID.ShadowScale, 10)
                .AddTile(TileID.MythrilAnvil)
                .Register();

            // 配方2: 使用猩红材料（替代配方）
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<DecayedFragments>(), 8)
                .AddIngredient(ModContent.ItemType<NightmareEssence>(), 3)
                .AddIngredient(ItemID.TissueSample, 10)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }

    /// <summary>
    /// 恶言轻弓专用玩家数据 - 管理右键蓄力攻击冷却
    /// </summary>
    public class MaliceWhisperBowPlayer : ModPlayer
    {
        // 右键蓄力攻击冷却（30秒 = 1800帧）
        public int chargeCooldown = 0;

        public override void PostUpdateEquips()
        {
            // 递减冷却
            if (chargeCooldown > 0)
                chargeCooldown--;
        }
    }
}
