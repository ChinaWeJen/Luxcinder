using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using NightmareCoreBoss = Luxcinder.Content.NPCs.Bosses.NightmareCore.NightmareCore;

namespace Luxcinder.Content.Projectiles.Bosses.NightmareCore
{
    // 梦魇腐化幻影 (视觉特效 Projectile)
    public class NightmareAfterimage : ModProjectile
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmareCore/NightmareCore";
        public const int Life = 30;
        public const int Alpha = 105;

        public override void SetDefaults()
        {
            Projectile.width = NightmareCoreBoss.Width;
            Projectile.height = NightmareCoreBoss.Height;
            Projectile.alpha = Alpha;
            Projectile.timeLeft = Life;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.damage = 0;
            Projectile.hostile = false;
            Projectile.friendly = false;
        }

        public override void AI()
        {
            Projectile.scale += 0.1f;
            Projectile.alpha += (255 - Alpha) / Life;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = ModContent.Request<Texture2D>("Luxcinder/Content/NPCs/Bosses/NightmareCore/NightmareCore").Value;
            Vector2 drawPos = Projectile.Center - Main.screenPosition;

            Main.spriteBatch.Draw(texture, drawPos, new Rectangle(0, 0, texture.Width, texture.Height / NightmareCoreBoss.FrameCount),
                                 Color.White * (1f - Projectile.alpha / 255f),
                                 Projectile.rotation, new Vector2(texture.Width, texture.Height / NightmareCoreBoss.FrameCount) / 2,
                                 Projectile.scale, SpriteEffects.None, 0f);
            return false;
        }

        // 禁止碰撞
        public override bool? CanHitNPC(NPC target) => false;
        public override bool CanHitPlayer(Player target) => false;
        public override bool CanHitPvp(Player target) => false;
    }
}
