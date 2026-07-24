
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Microsoft.Xna.Framework;
using Terraria.GameContent;
using Terraria.DataStructures;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Content.Players;

namespace Luxcinder.Content.Items.Mission
{
    public class IceDagger : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 40;
            Item.height = 40;
            Item.damage = 19;
            Item.knockBack = 4.5f;
            Item.crit = 25;
            Item.DamageType = DamageClass.Melee;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.useTime = 20;
            Item.useAnimation = 20;
            Item.useTurn = true;
            Item.autoReuse = true;
            Item.rare = ItemRarityID.Blue;
            Item.value = Item.sellPrice(0, 5, 0, 0);
            Item.UseSound = SoundID.Item1;


            // 寒冰特效
            Item.shoot = ProjectileType<IceDaggerBolt>();
            Item.shootSpeed = 8f;
        }

        public override void OnHitNPC(Player player, NPC target, NPC.HitInfo hit, int damageDone)
        {
            // 20%几率冻结敌人
            if (Main.rand.NextBool(5))
            {
                target.AddBuff(BuffID.Frostburn, 180);
                // 冻结特效
                for (int i = 0; i < 10; i++)
                {
                    Dust.NewDust(target.position, target.width, target.height, DustID.IceTorch, 0f, 0f, 100, default, 1.5f);
                }
                SoundEngine.PlaySound(SoundID.Item28, target.position);
            }
        }

        public override float UseSpeedMultiplier(Player player)
        {
            float progress = player.GetModPlayer<IceDaggerPlayer>().SpeedProgress;
            return MathHelper.Lerp(0.3f, 2f, progress);
        }

        public override bool Shoot(
            Player player,
            EntitySource_ItemUse_WithAmmo source,
            Vector2 position,
            Vector2 velocity,
            int type,
            int damage,
            float knockback)
        {
            float progress = player.GetModPlayer<IceDaggerPlayer>().SpeedProgress;
            float damageMultiplier = MathHelper.Lerp(1f, 0.6f, progress);
            int scaledDamage = System.Math.Max(1, (int)System.MathF.Round(damage * damageMultiplier));

            Projectile.NewProjectile(
                source,
                position,
                velocity,
                type,
                scaledDamage,
                knockback,
                player.whoAmI,
                progress);
            return false;
        }

        public override void HoldItem(Player player)
        {
            if (player.statLife <= player.statLifeMax2 / 2)
                Lighting.AddLight(player.Center, 0.5f, 0.7f, 1f);
        }

        public override void MeleeEffects(Player player, Rectangle hitbox)
        {
            // 武器挥舞时的冰晶特效
            if (Main.rand.NextBool(3))
            {
                Dust.NewDust(new Vector2(hitbox.X, hitbox.Y), hitbox.Width, hitbox.Height, DustID.IceTorch);
            }
        }

        public override void AddRecipes()
        {
            //为什么这个东西需要视域之魂？
            CreateRecipe()
                .AddIngredient(ItemID.SoulofSight, 12)
                .AddIngredient(ItemID.IceBlade, 1)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }
}
