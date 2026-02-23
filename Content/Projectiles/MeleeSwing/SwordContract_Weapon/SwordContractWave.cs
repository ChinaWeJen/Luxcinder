using System;
using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;
using Luxcinder.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.MeleeSwing.SwordContract_Weapon
{
    public class SwordContractWave : ModProjectile
    {

        public override void SetStaticDefaults()
        {

            ProjectileID.Sets.TrailingMode[Type] = 2;//这一项赋值2可以记录运动轨迹和旋转方向（用于制作拖尾）
            ProjectileID.Sets.TrailCacheLength[Type] = 20;//这一项代表记录的轨迹最多能追溯到多少帧以前(注意最大值取不到)
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;//这一项代表弹幕超过屏幕外多少距离以内可以绘制
                                                                //用于长条形弹幕绘制
        }


        public override void SetDefaults()
        {
            Projectile.width = 37;
            Projectile.height = 36;
            Projectile.aiStyle = -1;
            Projectile.scale = 1f;
            Projectile.alpha = 75;

            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.penetrate = -1;
            Projectile.tileCollide = true;
            Projectile.ignoreWater = true;
            Projectile.DamageType = DamageClass.Melee;

            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 9999; // 使整段挥砍期内同一NPC只受击一次

            Projectile.timeLeft = 75;
        }

        public override void AI()
        {
            // 旋转弹幕以匹配运动方向
            Projectile.rotation = Projectile.velocity.ToRotation();
            // 添加一些光效
            
            Projectile.velocity *= 0.95f;

            if (Math.Abs(Projectile.velocity.X) < 0.001f && Math.Abs(Projectile.velocity.Y) < 0.01f)
                Projectile.Kill();

        }
        ////OnHitNPC传递
        //public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        //{
        //    var player = Main.player[Projectile.owner];
        //    if (player.HeldItem?.ModItem is SwordContract item)
        //        item.OnHitNPC(player, target, hit, damageDone);
        //}

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = Terraria.GameContent.TextureAssets.Projectile[Type].Value;
            int frames = Main.projFrames[Type];
            if (frames <= 0)
                frames = 1;

            Rectangle frame = texture.Frame(1, frames, 0, Projectile.frame);
            Vector2 origin = frame.Size() * 0.5f;
            Vector2 centerOffset = Projectile.Size * 0.5f;

            int cacheLen = Projectile.oldPos?.Length ?? 0;
            for (int i = 0; i < cacheLen; i++)
            {
                Vector2 oldPos = Projectile.oldPos[i];
                if (oldPos == Vector2.Zero)
                    continue;

                float t = 1f - i / (float)cacheLen;
                t *= t;

                Color trailColor = Color.Black * (0.7f * t);//颜色和浓度
                float rotation = (Projectile.oldRot != null && Projectile.oldRot.Length > i) ? Projectile.oldRot[i] : Projectile.rotation;
                float scale = Projectile.scale * (0.75f + 0.25f * t);
                Vector2 rotatedOffset = new Vector2(0f, Projectile.gfxOffY).RotatedBy(rotation);

                Main.EntitySpriteDraw(
                    texture,
                    oldPos + centerOffset + rotatedOffset - Main.screenPosition,
                    frame,
                    trailColor,
                    rotation,
                    origin,
                    scale,
                    SpriteEffects.None,
                    0
                );
            }

            // 手动绘制本体（并阻止原版重复绘制）
            Color mainColor = lightColor;
            Vector2 mainRotatedOffset = new Vector2(0f, Projectile.gfxOffY).RotatedBy(Projectile.rotation);
            Main.EntitySpriteDraw(
                texture,
                Projectile.position + centerOffset + mainRotatedOffset - Main.screenPosition,
                frame,
                mainColor,
                Projectile.rotation,
                origin,
                Projectile.scale,
                SpriteEffects.None,
                0
            );

            return false;
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            beforeKill();
            return false;
        }

        private void beforeKill()
        {
            Projectile.velocity *= 1f;
            Projectile.timeLeft = 3;
        }


    }
}
