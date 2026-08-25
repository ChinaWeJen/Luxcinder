using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.DataStructures;
using Terraria.Audio;
using Luxcinder.Content.Projectiles.Malice;
using Luxcinder.Content.Effects;
using Luxcinder.Common.Graphics.Particles;
using Luxcinder.Core.ParticleSystem;

namespace Luxcinder.Content.Items.Weapons
{
    public class Malice : ModItem
    {
        public const int MaliceCountRequired = 3;
        public const float RecoilForce = 7f;
        public const float RecoilShakeStrength = 6f;
        public const float RecoilShakeRadius = 2000f;
        public const float ReloadParticleSpeed = 19.556f;
        public const int ReloadLingerFrames = 60;
        public const int PostReloadDisableFrames = 24;

        public override void SetDefaults()
        {
            Item.width = 50;
            Item.height = 30;
            Item.scale = 0.35f;
            Item.damage = 27;
            Item.DamageType = DamageClass.Ranged;
            Item.useTime = 60;
            Item.useAnimation = 60;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.knockBack = 2.5f;
            Item.crit = 4;
            Item.value = Item.buyPrice(gold: 5);
            Item.rare = ItemRarityID.Blue;
            Item.UseSound = SoundID.Item11;
            Item.autoReuse = false;
            Item.noMelee = true;
            Item.shoot = ModContent.ProjectileType<MaliceMotherBullet>();
            Item.shootSpeed = MaliceMotherBullet.Speed;
            Item.useTurn = false;
        }

        public override Vector2? HoldoutOffset()
        {
            return new Vector2(-35f, 0f);
        }

        public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
        {
            scale = Item.scale;
            return true;
        }

        public override bool CanUseItem(Player player)
        {
            if (player.GetModPlayer<MalicePlayer>().reloading || player.GetModPlayer<MalicePlayer>().postReloadCooldown > 0)
                return false;
            return true;
        }
    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            Vector2 direction = velocity.SafeNormalize(Vector2.UnitX);
            var mp = player.GetModPlayer<MalicePlayer>();

            if (mp.NextShotIsMalice)
            {
                if (mp.reloading)
                    return false;

                int maliceDamage = (int)Math.Round(damage * 1.7f);
                Projectile.NewProjectile(source, position, direction * MaliceBullet.Speed,
                    ModContent.ProjectileType<MaliceBullet>(), maliceDamage, knockback, player.whoAmI,
                    ai0: Item.damage);

                mp.maliceCount = 0;

                if (player.whoAmI == Main.myPlayer)
                    player.velocity -= direction * RecoilForce;
                ScreenShakeSystem.ShakeAt(player.Center, RecoilShakeStrength, RecoilShakeRadius);

                return false;
            }

            Projectile mother = Projectile.NewProjectileDirect(source, position, direction * MaliceMotherBullet.Speed,
                ModContent.ProjectileType<MaliceMotherBullet>(), damage, knockback, player.whoAmI);
            mother.localAI[1] = Item.damage;
            return false;
        }
    }

    public class MalicePlayer : ModPlayer
    {
        public int maliceCount;
        public bool reloading;

        public bool NextShotIsMalice => maliceCount >= Malice.MaliceCountRequired;

        public void TryStartAutoReload(Vector2 enemyPos)
        {
            if (reloading || !NextShotIsMalice)
                return;

            reloading = true;
            SpawnReloadParticles(enemyPos);
        }

        public int postReloadCooldown;

        private void SpawnReloadParticles(Vector2 enemyPos)
        {
            Color bright = new Color(230, 140, 255);
            Color purple = new Color(170, 60, 255);

            for (int i = 0; i < 5; i++)
            {
                Vector2 dir = Main.rand.NextVector2Unit();
                Vector2 pos = enemyPos + dir * Main.rand.NextFloat(0f, 24f);
                Vector2 vel = dir * Main.rand.NextFloat(3f, 7f);
                new ShinyOrbParticle(pos, vel, bright, Main.rand.Next(12, 20), Main.rand.NextFloat(0.35f, 0.6f)).Spawn();
            }

            for (int i = 0; i < 14; i++)
            {
                float scale = Main.rand.NextFloat(0.35f, 0.6f);
                new ReloadFlyParticle(enemyPos, 7f * 16f, Malice.ReloadLingerFrames, Player.whoAmI, purple, Malice.ReloadParticleSpeed, scale).Spawn();
            }
        }
        public override void PostUpdateEquips()
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            if (postReloadCooldown > 0)
                postReloadCooldown--;

            if (!reloading)
                return;

            int maliceSlot = FindMaliceSlot();
            if (maliceSlot >= 0)
                Player.selectedItem = maliceSlot;

            Player.itemAnimation = Player.itemAnimationMax = 2;

            if (!HasActiveReloadParticles())
            {
                reloading = false;
                postReloadCooldown = Malice.PostReloadDisableFrames;
                SoundEngine.PlaySound(SoundID.Item4);
            }
        }

        private bool HasActiveReloadParticles()
        {
            foreach (BaseParticle particle in BaseParticleManager.ActiveParticlesAdditive)
            {
                if (particle is ReloadFlyParticle)
                    return true;
            }
            return false;
        }

        private int FindMaliceSlot()
        {
            for (int i = 0; i < 10; i++)
            {
                if (Player.inventory[i].type == ModContent.ItemType<Malice>())
                    return i;
            }
            return -1;
        }
    }
}