using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.DataStructures;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.Localization;
using Luxcinder.Content.Players;
using Luxcinder.Content.Projectiles;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    /// <summary>
    /// 恶言轻弓 - 将任意箭矢转化为污魇箭，右键蓄力发射强化污魇箭
    /// </summary>
    public class MaliceWhisperBow : ModItem
    {
        // 蓄力计时器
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

        // 右键不再走原版 alt-use：原版要求「没按住左键」才会把 altFunctionUse 拉起来
        // （Player.ItemCheck_ManageRightClickFeatures 里的 !controlUseItem），
        // 坐在左键连发里根本插不进去。现在由 MaliceWhisperBowPlayer 监听右键按下直接调 FireAltShot。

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
            // 左键：发射普通污魇箭，传递武器伤害
            Projectile.NewProjectile(source, position, velocity,
                ModContent.ProjectileType<CorruptedFilthArrowProjectile>(),
                damage, knockback, player.whoAmI,
                Item.damage); // 传递武器基础伤害

            return false;
        }

        /// <summary>
        /// 右键：血矢（2026-12-12 改成手动触发）。
        /// 不经过原版 alt-use，所以不占 itemAnimation / itemTime —— 按住左键连发时也能随时穿插，
        /// 右键本身也不会给左键塞冷却。弹药照旧抽一根、伤害含弹药。
        /// </summary>
        public void FireAltShot(Player player)
        {
            var modPlayer = player.GetModPlayer<MaliceWhisperBowPlayer>();

            if (modPlayer.chargeCooldown > 0)
            {
                float secondsLeft = modPlayer.chargeCooldown / 60f;
                CombatText.NewText(player.getRect(), Color.Gray,
                    Language.GetTextValue("Mods.Luxcinder.Items.MaliceWhisperBow.OnCooldown", secondsLeft.ToString("F1")));
                return;
            }

            if (player.statLife <= HealthCost)
            {
                CombatText.NewText(player.getRect(), Color.Red,
                    Language.GetTextValue("Mods.Luxcinder.Items.MaliceWhisperBow.NotEnoughHealth"));
                return;
            }

            // 抽一根箭；没箭就静默不射（原版也是这个行为），不扣血也不进冷却
            // （右键这一发固定消耗弹药，不享受左键的 1/3 白嫖）
            modPlayer.forceConsumeAmmo = true;
            bool pickedAmmo = player.PickAmmo(Item, out _, out float speed, out int damage, out float knockback, out _);
            modPlayer.forceConsumeAmmo = false;
            if (!pickedAmmo)
                return;

            Vector2 fallback = new(player.direction == 0 ? 1f : player.direction, 0f);
            Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(fallback);
            Vector2 position = player.MountedCenter + aim * 12f;
            Vector2 velocity = aim * speed;

            // 消耗生命值
            player.statLife -= HealthCost;
            player.lifeRegenTime = 0;
            CombatText.NewText(player.getRect(), Color.Purple,
                Language.GetTextValue("Mods.Luxcinder.Items.MaliceWhisperBow.HealthCost", HealthCost));

            // 生命消耗的视觉效果
            for (int i = 0; i < 10; i++)
            {
                Dust dust = Dust.NewDustDirect(
                    player.position, player.width, player.height, DustID.LifeDrain,
                    Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-2f, 2f), 100, default, 1.2f);
                dust.noGravity = true;
            }

            // 发射强化污魇箭 - 更快的弹速
            Projectile.NewProjectile(player.GetSource_ItemUse(Item), position, velocity * 1.5f,
                ModContent.ProjectileType<EnhancedCorruptedFilthArrow>(),
                (int)(damage * 1.5f), knockback * 1.2f, player.whoAmI,
                Item.damage); // 传递武器基础伤害用于溃烂计算

            modPlayer.chargeCooldown = ChargeCooldown;
            player.GetModPlayer<BowAltShotPosePlayer>().BeginBowPose();

            SoundEngine.PlaySound(SoundID.Item72 with { Pitch = -0.2f }, player.Center);

            // 蓄力完成的视觉效果
            for (int i = 0; i < 15; i++)
            {
                Dust dust = Dust.NewDustDirect(
                    position, 8, 8, DustID.PurpleTorch,
                    velocity.X * 0.5f + Main.rand.NextFloat(-1f, 1f),
                    velocity.Y * 0.5f + Main.rand.NextFloat(-1f, 1f),
                    100, default, 1.5f);
                dust.noGravity = true;
            }
        }

        /// <summary>
        /// 左键每发只有 2/3 概率消耗箭矢（2026-12-12 DxP）。右键血矢固定消耗。
        /// </summary>
        public override bool CanConsumeAmmo(Item ammo, Player player)
        {
            if (player.altFunctionUse == 2 || player.GetModPlayer<MaliceWhisperBowPlayer>().forceConsumeAmmo)
                return true;

            return Main.rand.Next(3) != 0;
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

        /// <summary>右键手动抽箭时置位：这一发强制消耗弹药，不吃左键的 1/3 白嫖。</summary>
        public bool forceConsumeAmmo;

        private bool _wasRightDown;

        public override void PostUpdateEquips()
        {
            // 递减冷却
            if (chargeCooldown > 0)
                chargeCooldown--;
        }

        /// <summary>
        /// 右键血矢：手动监听按下边沿，不经过原版 alt-use。
        /// 原版 ItemCheck_ManageRightClickFeatures 要求 !controlUseItem（没按左键）才给 altFunctionUse，
        /// 所以按住左键连发时右键永远插不进去；这里绕开那个闸门，也不动 itemAnimation，左键节奏不被打断。
        /// </summary>
        public override void ProcessTriggers(TriggersSet triggersSet)
        {
            if (Player.whoAmI != Main.myPlayer || Main.gameMenu || Player.dead || Player.CCed
                || Player.mouseInterface || Main.blockInput)
            {
                _wasRightDown = false;
                return;
            }

            if (Player.HeldItem.ModItem is not MaliceWhisperBow bow)
            {
                _wasRightDown = false;
                return;
            }

            if (!Player.controlUseTile)
            {
                _wasRightDown = false;
                return;
            }

            if (_wasRightDown)
                return;

            _wasRightDown = true;
            bow.FireAltShot(Player);
        }
    }
}
