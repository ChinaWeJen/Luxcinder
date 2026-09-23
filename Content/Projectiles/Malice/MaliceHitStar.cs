using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;

namespace Luxcinder.Content.Projectiles.Malice
{
    public class MaliceHitStar : ModProjectile
    {
        public override string Texture => LuxTexture.InvisAsset.Path;
        private const int Lifetime = 42;

        public override void SetDefaults()
        {
            Projectile.width = 10;
            Projectile.height = 10;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = Lifetime;
            Projectile.penetrate = -1;
            Projectile.Opacity = 1f;
        }

        public override void AI()
        {
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Vector2 dir = new Vector2(Projectile.ai[0], Projectile.ai[1]).SafeNormalize(Vector2.UnitX);
            float progress = MathHelper.Clamp(1f - Projectile.timeLeft / (float)Lifetime, 0f, 1f);
            float breath = 1f + 0.08f * MathF.Sin(Main.GlobalTimeWrappedHourly * 18f + Projectile.Center.X * 0.01f);
            float outerScale = MathHelper.Lerp(0.28f, 1.35f, Easing(progress)) * breath;
            float fadeIn = MathHelper.Clamp(Projectile.timeLeft > 0 ? (Lifetime - Projectile.timeLeft) / 6f : 1f, 0f, 1f);
            float fadeOut = 1f - MathHelper.SmoothStep(0f, 1f, progress);
            float alpha = fadeIn * fadeOut * Projectile.Opacity;

            Texture2D starTex = LuxTexture.Particle_CrossGlow.Value;
            Texture2D diamondTex = LuxTexture.Particle_DiamondBloom.Value;
            if (starTex == null || starTex.IsDisposed) return false;

            Vector2 drawPos = Projectile.Center - Main.screenPosition;
            Vector2 starOrigin = starTex.Size() * 0.5f;

            try { Main.spriteBatch.End(); } catch { }
            bool began = false;
            try
            {
                Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.AnisotropicClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
                began = true;
                Main.spriteBatch.Draw(starTex, drawPos, null, new Color(190, 110, 255) * alpha * 0.54f, 0f, starOrigin, outerScale * 1.35f, SpriteEffects.None, 0f);
                if (diamondTex != null && !diamondTex.IsDisposed)
                {
                    Vector2 diamondOrigin = diamondTex.Size() * 0.5f;
                    float diamondRot = dir.ToRotation() + MathHelper.PiOver2;
                    float diamondScale = outerScale * 0.496f;
                    Main.spriteBatch.Draw(diamondTex, drawPos, null, new Color(240, 200, 255) * alpha * 0.6f, diamondRot, diamondOrigin, diamondScale, SpriteEffects.None, 0f);
                }
            }
            catch { }
            try { if (began) Main.spriteBatch.End(); } catch { }
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Main.GameViewMatrix.TransformationMatrix);
            return false;
        }

        private static float Easing(float t)
        {
            t = MathHelper.Clamp(t, 0f, 1f);
            return 1f - MathF.Pow(1f - t, 3f);
        }
    }
}