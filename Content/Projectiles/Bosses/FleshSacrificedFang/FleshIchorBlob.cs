using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang
{
    public class FleshIchorBlob : ModProjectile
    {
        private const int HitboxSizePx = 14;
        private const int PenetrateCount = 1;
        private const int TrailingMode = 0;

        public const int DefaultTimeLeft = 300;
        public const int TrailCacheLength = 14;
        public const int ExtraUpdates = 1;
        public const float GravityPerTick = 0.30f;

        private const int DustChanceDenominator = 3;
        private const float DustVelocityFactor = 0.15f;
        private const float TrailAlphaStart = 0.65f;
        private const float TrailAlphaEnd = 0.05f;
        private const float TrailScaleStart = 1.00f;
        private const float TrailScaleEnd = 0.85f;
        // 复刻原版黄金雨的弹幕观感/运动（但不附带灵液 debuff）
        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.GoldenShowerFriendly;

        public override void SetStaticDefaults()
        {
            // 旧位置拖尾（纯视觉），伤害拖尾由 extraUpdates 提高命中采样实现   
            ProjectileID.Sets.TrailCacheLength[Type] = TrailCacheLength;
            ProjectileID.Sets.TrailingMode[Type] = TrailingMode;
        }

        public override void SetDefaults()
        {
            Projectile.width = HitboxSizePx;
            Projectile.height = HitboxSizePx;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.penetrate = PenetrateCount;
            Projectile.timeLeft = DefaultTimeLeft;
            Projectile.tileCollide = true;
            Projectile.ignoreWater = false;

            // 提高更新频率，让命中更“像带拖尾的雨”而不是离散点（也会更吃性能）
            Projectile.extraUpdates = ExtraUpdates;
        }

        public override void AI()
        {
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;

            // extraUpdates 会导致 AI 多次运行；重力只在每 tick 施加一次，保持弹道与Boss端反推一致
            if (Projectile.numUpdates == 0)
            {
                float substeps = Projectile.extraUpdates + 1f;
                Projectile.velocity.Y += GravityPerTick / MathF.Max(1f, substeps);
            }

            if (Main.rand.NextBool(DustChanceDenominator))
            {
                Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.IchorTorch);
                d.noGravity = true;
                d.velocity *= DustVelocityFactor;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Rectangle frame = tex.Frame();
            Vector2 origin = frame.Size() * 0.5f;

            // 拖尾
            for (int i = 0; i < Projectile.oldPos.Length; i++)
            {
                Vector2 p = Projectile.oldPos[i];
                if (p == Vector2.Zero)
                    continue;

                float t = i / (float)Math.Max(1, Projectile.oldPos.Length - 1);
                float a = MathHelper.Lerp(TrailAlphaStart, TrailAlphaEnd, t);
                float s = MathHelper.Lerp(TrailScaleStart, TrailScaleEnd, t);
                Color c = lightColor * a;
                Vector2 drawPos = p + Projectile.Size * 0.5f - Main.screenPosition;
                Main.EntitySpriteDraw(tex, drawPos, frame, c, Projectile.rotation, origin, Projectile.scale * s, SpriteEffects.None, 0);
            }

            // 本体
            Vector2 center = Projectile.Center - Main.screenPosition;
            Main.EntitySpriteDraw(tex, center, frame, lightColor, Projectile.rotation, origin, Projectile.scale, SpriteEffects.None, 0);
            return false;
        }

        public override void OnHitPlayer(Player target, Player.HurtInfo info)
        {
            // 不附带灵液 debuff（保险：即使未来更换底层默认也不会残留）
            target.ClearBuff(BuffID.Ichor);
        }
    }
}
