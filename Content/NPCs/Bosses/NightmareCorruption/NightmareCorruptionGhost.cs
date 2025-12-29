using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption
{
    // 梦魇腐化幻影 (视觉特效 Projectile)
    public class NightmareCorruptionGhost : ModProjectile
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmareCorruption/NightmareOfCorruption";
        public const int Life = 30;
        public const int Alpha = 105;

        public override void SetDefaults()
        {
            Projectile.width = NightmareOfCorruption.Width;
            Projectile.height = NightmareOfCorruption.Height;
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
            Texture2D texture = ModContent.Request<Texture2D>("Luxcinder/Content/NPCs/Bosses/NightmareCorruption/NightmareOfCorruption").Value;
            Vector2 drawPos = Projectile.Center - Main.screenPosition;

            Main.spriteBatch.Draw(texture, drawPos, new Rectangle(0, 0, texture.Width, texture.Height / NightmareOfCorruption.FrameCount),
                                 Color.White * (1f - Projectile.alpha / 255f),
                                 Projectile.rotation, new Vector2(texture.Width, texture.Height / NightmareOfCorruption.FrameCount) / 2,
                                 Projectile.scale, SpriteEffects.None, 0f);
            return false;
        }

        // 禁止碰撞
        public override bool? CanHitNPC(NPC target) => false;
        public override bool CanHitPlayer(Player target) => false;
        public override bool CanHitPvp(Player target) => false;
    }
}
