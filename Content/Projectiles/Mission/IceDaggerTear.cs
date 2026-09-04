using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;

namespace Luxcinder.Content.Projectiles.Mission
{
    public class IceDaggerTear : ModProjectile
    {
        public override string Texture => LuxTexture.InvisAsset.Path;

        public override void SetDefaults()
        {
            Projectile.width = 10;
            Projectile.height = 10;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 120;
            Projectile.penetrate = -1;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 120;
        }

        public override void AI()
        {
            float fade = MathHelper.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
            Projectile.Opacity = Projectile.timeLeft > 20 ? 1f : fade;
            Projectile.rotation = (new Vector2(Projectile.localAI[0] - Projectile.ai[0], Projectile.localAI[1] - Projectile.ai[1])).ToRotation();
        }

        private static List<Vector2> SubdivideLine(Vector2 a, Vector2 b, int segments)
        {
            List<Vector2> pts = new(segments + 1);
            for (int i = 0; i <= segments; i++)
                pts.Add(Vector2.Lerp(a, b, i / (float)segments));
            return pts;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Vector2 start = new Vector2(Projectile.ai[0], Projectile.ai[1]);
            Vector2 end = new Vector2(Projectile.localAI[0], Projectile.localAI[1]);
            if (start == Vector2.Zero || end == Vector2.Zero)
                return false;

            float len = Vector2.Distance(start, end);
            if (len < 1f) return false;

            Vector2 dir = (end - start).SafeNormalize(Vector2.UnitX);
            Vector2 mid = (start + end) * 0.5f;

            Effect eff = LuxShader.RingTrail;
            if (eff == null || eff.IsDisposed) eff = LuxShader.MaliceTrail;
            if (eff == null || eff.IsDisposed) return false;

            Texture2D noise = ProceduralNoises.TurbulentNoise;
            if (noise == null || noise.IsDisposed) noise = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise").Value;
            if (noise == null || noise.IsDisposed) noise = Terraria.GameContent.TextureAssets.MagicPixel.Value;

            float mainLen = MathHelper.Max(len, 24f);
            Vector2 axisStart = mid - dir * mainLen * 0.5f;
            Vector2 axisEnd = mid + dir * mainLen * 0.5f;
            float sourceWidth = MathHelper.Clamp(mainLen * 0.12f, 6f, 26f) * 0.7f;

            float life = 1f - Projectile.timeLeft / 120f;
            float diamondFade = 1f - MathHelper.Clamp((life - 0.55f) / 0.45f, 0f, 1f);
            float diamondWidth = sourceWidth * diamondFade;
            Color mainColor = new Color(80, 200, 255) * diamondFade * Projectile.Opacity * 0.65f;
            float shimmerFreq = MathHelper.Lerp(30f, 12f, 1f - diamondFade);
            float shimmerAmp = MathHelper.Lerp(0.7f, 0.25f, 1f - diamondFade);
            float shimmer = (1f - shimmerAmp) + shimmerAmp * (0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * shimmerFreq));

            var mainTrail = new LuxPrimitiveTrail(
                t => MathF.Sin(MathHelper.Pi * t) * diamondWidth,
                _ => mainColor * shimmer,
                eff, 26, false);

            try { Main.spriteBatch.End(); } catch { }
            bool batchIsActive = false;
            try
            {
                mainTrail.Draw(SubdivideLine(axisStart, axisEnd, 20), -Main.screenPosition, noise, (float)Main.time * 0.05f);
            }
            catch { }

            try { if (batchIsActive) Main.spriteBatch.End(); } catch { }
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Main.GameViewMatrix.TransformationMatrix);

            return false;
        }

        public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
        {
        }
    }
}
