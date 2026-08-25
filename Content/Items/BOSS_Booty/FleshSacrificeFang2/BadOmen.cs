using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;
using Luxcinder.Content.Projectiles.Bosses;
using Luxcinder.Content.Projectiles.Bosses.GolemScorpionProjectiles;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;
using static tModPorter.ProgressUpdate;

namespace Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang2
{
    public class BadOmen : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 16;
            Item.height = 16;
            Item.maxStack = 1;
            Item.value = Item.sellPrice(0, 1, 0, 0);
            Item.rare = ItemRarityID.Green;
            Item.consumable = false;

            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.noUseGraphic = true;
            Item.damage = 28;
            Item.useTime = 30;
            Item.useAnimation = 30;
            Item.noMelee = true;
            Item.channel = true;
            Item.knockBack = 1f;
            Item.autoReuse = true;
            Item.DamageType = DamageClass.Melee;
            Item.shoot = ModContent.ProjectileType<BadOmenHand>();
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            Vector2 mouse = Main.MouseWorld;
            Vector2 vector = mouse - player.Center;
            float rot = 0;
            float flag = 0; //右侧1，左侧-1
            if (vector.X >= 0)
            {
                rot = vector.ToRotation() + MathHelper.ToRadians(85);
                flag = 1;
            }
            if (vector.X < 0)
            {
                rot = vector.ToRotation() - MathHelper.ToRadians(85);
                flag = -1;
            }
            position = new Vector2(80f, 0).RotatedBy(rot);
            Projectile.NewProjectile(source, position, Vector2.Zero, type, (int)(damage * 1.5f), knockback, player.whoAmI, rot, flag);
            return false;
        }
    }

    public class BadOmenHand : ModProjectile
    {
        private int generateTime = 30;
        private int fadeTime = 30;
        private int slashTime = 70;
        private bool isGenerating = true;
        private bool toSlash1 = false;
        private bool toSlash2 = false;
        private int slashNumber = 1;
        private bool isFading = false;
        private float slashRot1 = 0;
        private float slashRot2 = 0;

        public override void SetDefaults()
        {
            Projectile.width = 160;
            Projectile.height = 32;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.timeLeft = 90;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = false;
            Projectile.scale = 1f;
            Projectile.penetrate = -1;
        }

        public override void AI() => Projectile.velocity = Vector2.Zero; //还没做完
        //public override void AI()
        //{
        //    Projectile.timeLeft = 90;
        //    Player owner = Main.player[Projectile.owner];

        //    if (!owner.channel || owner.dead || !owner.active)
        //    {
        //        Projectile.Kill(); // 如果松开按键或死亡，则消失
        //        return;
        //    }

        //    Item item = owner.HeldItem;
        //    owner.itemAnimation = item.useAnimation;
        //    owner.itemTime = item.useTime;


        //    Vector2 mouse = Main.MouseWorld;
        //    Vector2 vector = mouse - owner.Center;
        //    float rot1 = vector.ToRotation();
        //    float rot2 = vector.ToRotation();
        //    if (vector.X >= 0)
        //    {
        //        rot1 = vector.ToRotation() + MathHelper.ToRadians(85);
        //        rot2 = vector.ToRotation() - MathHelper.ToRadians(85);
        //    }
        //    if (vector.X < 0)
        //    {
        //        rot1 = vector.ToRotation() - MathHelper.ToRadians(85);
        //        rot2 = vector.ToRotation() + MathHelper.ToRadians(85);
        //    }

        //    if (isGenerating)
        //    {
        //        Generating(rot1);
        //        generateTime--;
        //        slashRot1 = rot1;
        //    }
        //    if (isGenerating && generateTime == 0)
        //    {
        //        Slash(slashRot1, 1);
        //        isGenerating = false;
        //        generateTime = 30;
        //        toSlash1 = false;
        //    }
        //    if (toSlash2 == true)
        //    {
        //        Slash(slashRot2, 2);
        //    }
        //    if (toSlash1 == true)
        //    {
        //        Slash(slashRot1, 1);
        //    }





        //}

        private void Slash(float rot, int slashNumber) 
        {
            slashTime--;
            Player owner = Main.player[Projectile.owner];
            int slashDegCount = (int)((70 - slashTime) * 10f / 3f);
            if (slashTime >= 20)
            {
                if (slashNumber == 2)
                {
                    Projectile.rotation = rot + MathHelper.ToRadians((float)slashDegCount);
                    Projectile.position = new Vector2(80f, 0).RotatedBy(rot) + owner.Center;
                }
                if (slashNumber == 1)
                {
                    Projectile.rotation = rot - MathHelper.ToRadians((float)slashDegCount);
                    Projectile.position = new Vector2(80f, 0).RotatedBy(rot) + owner.Center;
                }
            }

            if (slashTime == 0)
            {
                slashTime = 70;
                SlashEnd(slashNumber);
            }
        }

        private void SlashEnd(int slashNumber)
        {
            if (slashNumber == 2)
            {
                toSlash1 = true;
                toSlash2 = false;
            }
            if (slashNumber == 1)
            {
                toSlash2 = true;
                toSlash1 = false;
            }
            Player owner = Main.player[Projectile.owner];
            Vector2 mouse = Main.MouseWorld;
            Vector2 vector = mouse - owner.Center;
            float rot1 = vector.ToRotation();
            float rot2 = vector.ToRotation();
            if (vector.X >= 0)
            {
                rot1 = vector.ToRotation() + MathHelper.ToRadians(85);
                rot2 = vector.ToRotation() - MathHelper.ToRadians(85);
            }
            if (vector.X < 0)
            {
                rot1 = vector.ToRotation() - MathHelper.ToRadians(85);
                rot2 = vector.ToRotation() + MathHelper.ToRadians(85);
            }
            slashRot1 = rot1;
            slashRot2 = rot2;
        }

        private void Generating(float rot) // 持续跟随在rot上
        {
            Player owner = Main.player[Projectile.owner];
            Projectile.rotation = rot;
            Projectile.position = new Vector2(80f, 0).RotatedBy(rot) + owner.Center;
        }
    }
}