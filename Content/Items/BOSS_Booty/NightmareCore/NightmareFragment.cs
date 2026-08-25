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
using XPT.Core.Audio.MP3Sharp.Decoding.Decoders.LayerIII;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{

    public class NightmareFragment : ModItem
    {
        private int crystalCount = 0;
        public override void SetDefaults()
        {
            Item.width = 64;
            Item.height = 64;
            Item.maxStack = 1;
            Item.value = Item.sellPrice(0, 1, 0, 0);
            Item.rare = ItemRarityID.Green;
            Item.consumable = false;

            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.damage = 28;
            Item.useTime = 30;
            Item.useAnimation = 30;
            Item.noMelee = true;
            Item.knockBack = 1f;
            Item.autoReuse = true;
            Item.DamageType = DamageClass.Magic;
            Item.mana = 10;
            Item.shoot = ModContent.ProjectileType<NightmareFragmentProjectile>();

        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            //裂缝
            Vector2 end = Main.MouseWorld;
            Vector2 start = player.Center;
            Vector2 dir = end - start;
            float distance = dir.Length();
            float rot = dir.ToRotation();
            Projectile.NewProjectile(source, start + dir / distance * 24, dir, type, damage, knockback, player.whoAmI, rot, 0);
            Projectile.NewProjectile(source, start + dir / distance * 72, dir, type, damage, knockback, player.whoAmI, rot, 1);
            Projectile.NewProjectile(source, start + dir / distance * 120, dir, type, damage, knockback, player.whoAmI, rot, 2);
            Projectile.NewProjectile(source, start + dir / distance * 168, dir, type, damage, knockback, player.whoAmI, rot, 3);
            Projectile.NewProjectile(source, start + dir / distance * 216, dir, type, damage, knockback, player.whoAmI, rot, 4); //长条形弹幕

            //水晶
            crystalCount++;
            if (crystalCount == 5 && player.ownedProjectileCounts[ModContent.ProjectileType<NightmareFragmentCrystal>()] <= 2)
            {
                Projectile.NewProjectile(source, start, dir, ModContent.ProjectileType<NightmareFragmentCrystal>(), damage, knockback, player.whoAmI, player.ownedProjectileCounts[ModContent.ProjectileType<NightmareFragmentCrystal>()]);
                crystalCount = 0;
            }


            return false;
        }
    }

    public class NightmareFragmentProjectile : ModProjectile
    {
        public override void SetDefaults()
        {
            Projectile.width = 14;
            Projectile.height = 14;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 180;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = false;
            Projectile.scale = 3f;

            Projectile.penetrate = -1;

            DrawOriginOffsetX = -1;
            DrawOriginOffsetY = 1;
        }

        public override void AI()
        {
            Projectile.velocity = new Vector2(0, 0);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            float rot = Projectile.ai[0];
            Vector2 scale = new Vector2(5 * Projectile.scale, Projectile.scale);
            Vector2 mainDrawPos = (Projectile.position - Main.screenPosition) + new Vector2(Projectile.width * 0.5f, Projectile.height * 0.5f) + new Vector2(0f, Projectile.gfxOffY);
            if (Projectile.ai[1] == 2)
            {
                Main.EntitySpriteDraw(TextureAssets.Projectile[Projectile.type].Value, mainDrawPos, null, lightColor, rot, new Vector2(7, 7), scale, SpriteEffects.None, 0);
            }

            return false;
        }
    }

    public class NightmareFragmentCrystal : ModProjectile
    {
        private int orbitTime = 180;
        private int shootTime = 30;
        private bool is1to2 = false;
        private bool is2to3 = false;
        private bool is1 = false;
        private bool is2 = false;
        private bool is3 = false;
        public override void SetDefaults()
        {
            Projectile.width = 18;
            Projectile.height = 46;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 180;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = false;
            Projectile.scale = 1f;
            Projectile.penetrate = -1;
            Projectile.light = 0.5f;
        }

        public override bool? CanDamage() => false;

        public override void AI()
        {

            Player owner = Main.player[Projectile.owner];

            Projectile.timeLeft--;
            if (owner.HeldItem.type == ModContent.ItemType<NightmareFragment>())
                Projectile.timeLeft = 180;

            //判断存在个数变化
            if (owner.ownedProjectileCounts[ModContent.ProjectileType<NightmareFragmentCrystal>()] == 3) is3 = true;
            if (is3 == true && is2 == true) is2to3 = true;
            if (is3 == false || is2 ==false) is2to3 = false;
            if (owner.ownedProjectileCounts[ModContent.ProjectileType<NightmareFragmentCrystal>()] != 2) is2 = false;
            if (owner.ownedProjectileCounts[ModContent.ProjectileType<NightmareFragmentCrystal>()] == 2) is2 = true;
            if (is2 == true && is1 == true) is1to2 = true;
            if (is2 == false || is1 == false) is1to2 = false;
            if (owner.ownedProjectileCounts[ModContent.ProjectileType<NightmareFragmentCrystal>()] != 1) is1 = false;
            if (owner.ownedProjectileCounts[ModContent.ProjectileType<NightmareFragmentCrystal>()] == 1) is1 = true;

            if (is1to2 == true || is2to3 == true) orbitTime = 180; //切换个数重置状态保证环绕时排序
            orbitTime--;
            if (orbitTime == 0) orbitTime = 180;
            OrbitBehaviour(owner, orbitTime); //环绕玩家

            shootTime--;
            if (shootTime == 0)
            {
                shootTime = 30;
                Vector2 shootDir = (Main.MouseWorld - Projectile.Center).SafeNormalize(Vector2.Zero);
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, shootDir * 8f, ModContent.ProjectileType<NightmareFragmentSubProjectile>(), (int)(Projectile.damage * 0.5f), Projectile.knockBack, owner.whoAmI);
            }
        }

        private void OrbitBehaviour(Player owner, int orbitTime)
        {
            Vector2 orbitCenter = owner.Center;
            float orbitRadius = 66f;
            Vector2 center = orbitCenter + new Vector2(0, -orbitRadius).RotatedBy(((float)(-orbitTime) / 90f * Math.PI) + (2f * Math.PI * (float)(Projectile.ai[0]) / (float)Math.Max(owner.ownedProjectileCounts[ModContent.ProjectileType<NightmareFragmentCrystal>()], 1)));

            Vector2 projectileDistanceToOrbitCenter = Projectile.Center - center;
            Projectile.velocity = projectileDistanceToOrbitCenter * -0.15f;
        }

        public override bool PreDraw(ref Color lightColor)
        {


            return true;
        }
    }

    public class NightmareFragmentSubProjectile : ModProjectile
    {
        public override void SetDefaults()
        {
            Projectile.width = 28;
            Projectile.height = 22;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 180;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = true;
            Projectile.scale = 1f;
            Projectile.penetrate = 1;
            Projectile.light = 0.5f;
        }

        public override void AI()
        {
            NPC target = Projectile.FindTargetWithinRange(800f);

            if (target == null)
            {
                Projectile.velocity *= 1.03f;
            }

            float distance = target != null ? Vector2.Distance(Projectile.Center, target.Center) : Vector2.Distance(Projectile.Center, Projectile.Center);

            if (target != null && distance > 150f && Projectile.timeLeft < 180)
            {
                Vector2 targetPos = target.Center;
                // 目标速度
                var targetVel = Vector2.Normalize(targetPos - Projectile.Center) * 10f;
                // 加权平均 1份目标速度和10份当前速度
                Projectile.velocity = (targetVel * 2 + Projectile.velocity * 11.39f) / 13f;
            }
            

            if (Projectile.velocity.LengthSquared() > 0.01f)
                Projectile.rotation = Projectile.velocity.ToRotation();// 旋转与速度方向一致
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Main.EntitySpriteDraw(TextureAssets.Projectile[Projectile.type].Value, (Projectile.position - Main.screenPosition) + new Vector2(Projectile.width * 0.5f, Projectile.height * 0.5f) + new Vector2(0f, Projectile.gfxOffY), null, lightColor, Projectile.rotation, new Vector2(14, 11), Projectile.scale, SpriteEffects.None, 0);
            return false;
        }
    }
}