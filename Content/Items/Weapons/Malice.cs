using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.DataStructures;
using Terraria.Audio;
using Luxcinder.Content.Projectiles.Malice;

namespace Luxcinder.Content.Items.Weapons
{
    public class Malice : ModItem
    {
        public const int MaliceCountRequired = 3;

        public override void SetDefaults()
        {
            Item.width = 50;
            Item.height = 30;
            Item.scale = 0.35f;
            Item.damage = 21;
            Item.DamageType = DamageClass.Ranged;
            Item.useTime = 34;
            Item.useAnimation = 34;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.knockBack = 2.5f;
            Item.crit = 4;
            Item.value = Item.buyPrice(gold: 5);
            Item.rare = ItemRarityID.Blue;
            Item.UseSound = SoundID.Item11;
            Item.autoReuse = true;
            Item.noMelee = true;
            Item.shoot = ModContent.ProjectileType<MaliceMotherBullet>();
            Item.shootSpeed = MaliceMotherBullet.Speed;
            Item.useTurn = false;
        }

        public override Vector2? HoldoutOffset()
        {
            return new Vector2(-6f, 0f);
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            Vector2 direction = velocity.SafeNormalize(Vector2.UnitX);
            var mp = player.GetModPlayer<MalicePlayer>();

            if (mp.NextShotIsMalice)
            {
                mp.maliceCount = 0;
                int maliceDamage = (int)Math.Round(damage * 1.7f);
                Projectile.NewProjectile(source, position, direction * MaliceBullet.Speed,
                    ModContent.ProjectileType<MaliceBullet>(), maliceDamage, knockback, player.whoAmI,
                    ai0: Item.damage);
                SoundEngine.PlaySound(SoundID.Item14, player.Center);
            }
            else
            {
                Projectile mother = Projectile.NewProjectileDirect(source, position, direction * MaliceMotherBullet.Speed,
                    ModContent.ProjectileType<MaliceMotherBullet>(), damage, knockback, player.whoAmI);
                mother.localAI[1] = Item.damage;
            }
            return false;
        }
    }

    public class MalicePlayer : ModPlayer
    {
        public int maliceCount;

        public bool NextShotIsMalice => maliceCount >= Malice.MaliceCountRequired;
    }
}
