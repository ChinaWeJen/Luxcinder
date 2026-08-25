using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Content.Projectiles.Bosses;
using Luxcinder.Content.Projectiles.Bosses.GolemScorpionProjectiles;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;
using static tModPorter.ProgressUpdate;


namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    public class RumourTrappedInDream : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 48;
            Item.height = 48;
            Item.maxStack = 1;
            Item.value = Item.sellPrice(0, 1, 0, 0);
            Item.rare = ItemRarityID.Green;
            Item.consumable = false;

            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.damage = 18;
            Item.useTime = 10;
            Item.useAnimation = 10;
            Item.noMelee = true;
            Item.knockBack = 1f;
            Item.autoReuse = true;
            Item.DamageType = DamageClass.Magic;
            Item.mana = 7;
            Item.shoot = ModContent.ProjectileType<RumourTrappedInDreamCrack>();
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            Vector2 center = player.Center;
            Random rnd = new Random((int)DateTime.Now.Ticks);
            int distance = rnd.Next(48, 72);
            Double rot = rnd.NextDouble() * 10;
            position = center + new Vector2(distance, 0).RotatedBy(rot);

            Projectile.NewProjectile(source, position, Vector2.Zero, type, damage, knockback, player.whoAmI, (float)rot);

            return false;
        }
    }

    public class RumourTrappedInDreamCrack : ModProjectile
    {
        
        public override void SetDefaults()
        {
            Projectile.width = 48;
            Projectile.height = 32;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic;
            Projectile.timeLeft = 90;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = false;
            Projectile.scale = 0.5f;
            Projectile.penetrate = -1;
        }

        public override bool? CanDamage()
        {
            return false;
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            Projectile.velocity = Vector2.Zero;
            if (Projectile.timeLeft <= 71 && Projectile.timeLeft % 10 == 1)
            {
                Vector2 center = Projectile.Center;
                Random rnd = new Random((int)DateTime.Now.Ticks);
                double rot = rnd.NextDouble() * 10;
                Vector2 velocity = new Vector2 (0, 10f).RotatedBy(rot);
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), center, velocity, ModContent.ProjectileType<RumourTrappedInDreamProj>(), Projectile.damage, Projectile.knockBack, owner.whoAmI);
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = ModContent.Request<Texture2D>("Luxcinder/Content/Items/BOSS_Booty/NightmareCore/RumourTrappedInDreamCrack").Value;
            float alpha = 1f;
            float scaleH = Projectile.scale;
            if (Projectile.timeLeft >= 70)
            {
                alpha = (90 - Projectile.timeLeft) / 20f;
                scaleH = Projectile.scale * (90 - Projectile.timeLeft) / 20f;
            }
            else if (Projectile.timeLeft >= 20 && Projectile.timeLeft < 70)
            {
                alpha = 255;
                scaleH = Projectile.scale;
            }
            else if (Projectile.timeLeft < 20)
            {
                alpha = Projectile.timeLeft / 20f;
                scaleH = Projectile.scale * Projectile.timeLeft / 20f;
            }
            Vector2 scale = new Vector2(Projectile.scale, scaleH);
            Color color = Color.Lerp(Color.Transparent, lightColor, alpha);
            Main.EntitySpriteDraw(texture, 
                (Projectile.position - Main.screenPosition) + new Vector2(Projectile.width * 0.5f, Projectile.height * 0.5f) + new Vector2(0f, Projectile.gfxOffY), 
                null, 
                color, 
                Projectile.ai[0] + MathHelper.PiOver2, 
                new Vector2(Projectile.width * 0.5f, Projectile.height * 0.5f), 
                scale, 
                SpriteEffects.None, 
                0);

            return false;
        }
    }

    public class RumourTrappedInDreamProj : ModProjectile
    {
        public override void SetDefaults()
        {
            Projectile.width = 48;
            Projectile.height = 32;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic;
            Projectile.timeLeft = 230;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = false;
            Projectile.scale = 0.5f;
            Projectile.penetrate = 1;
        }

        public override void AI()
        {
            if (Projectile.timeLeft > 180)
            {
                Projectile.velocity *= 0.95f;
            }
            else
            {
                NPC target = Projectile.FindTargetWithinRange(800f);

                float distance = target != null ? Vector2.Distance(Projectile.Center, target.Center) : Vector2.Distance(Projectile.Center, Projectile.Center);

                if (target != null && Projectile.timeLeft <= 180)
                {
                    Vector2 targetPos = target.Center;
                    // 目标速度
                    var targetVel = Vector2.Normalize(targetPos - Projectile.Center) * 10f;
                    // 加权平均 1份目标速度和10份当前速度
                    Projectile.velocity = (targetVel * 1 + Projectile.velocity * 12f) / 13f;
                }
            }
        }
    }
}

