using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using HJScarletRework.Core.PixelatedRender;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Enums;
using Luxcinder.Common.Graphics.Particles;
using Luxcinder.Core.Primitives.Trail;
using Luxcinder.Functions.Utilities.Drawing;

namespace Luxcinder.Content.Projectiles.Mission
{
    public class IceDaggerBolt : ModProjectile, IPixelatedRenderer
    {
        private const int BaseHitboxSize = 16;
        private const int FlightTicks = 72;
        private const int FadeTicks = 30;
        private const float GravityPerUpdate = 0.025f;
        private const float MaxFallSpeed = 5f;

        public BlendState BlendState => BlendState.Additive;
        public DrawLayer LayerToRenderTo => DrawLayer.BeforeDusts;
        public override string Texture => LuxTexture.InvisAsset.Path;
        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.TrailCacheLength[Type] = 20;
            ProjectileID.Sets.TrailingMode[Type] = 2;
        }
        public bool Init = false;
        public override void SetDefaults()
        {
            Projectile.width = Projectile.height = 16;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.extraUpdates = 1;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 60;
            Projectile.penetrate = 1;
            Projectile.noEnchantmentVisuals = true;
            Projectile.stopsDealingDamageAfterPenetrateHits = true;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.timeLeft = FlightTicks;
        }
        public override void AI()
        {
            if (!Init)
            {
                ApplyGrowthScale();
                SoundEngine.PlaySound(SoundID.Item28 with { Pitch = 0.30f, PitchVariance = 0.20f }, Projectile.Center);
                for (int i = 0; i < 6; i++)
                {
                    Vector2 pos = Projectile.Center + Projectile.velocity.SafeNormalize(Vector2.UnitX) * 10f + Main.rand.NextVector2Circular(6f, 3f);
                    Vector2 vel = Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedByRandom(MathHelper.PiOver4) * Main.rand.NextFloat(0.1f, 6.4f);
                    new KiraStar(pos, vel, Color.Lerp(Color.RoyalBlue, Color.DeepSkyBlue, Main.rand.NextFloat()), 40, 0.147f, 1f).Spawn();
                    new KiraStar(pos, vel, Color.White, 40, 0.107f, 1f).Spawn();
                }
                for (int i = 0; i < 16; i++)
                {
                    Vector2 pos = Projectile.Center + Projectile.velocity.SafeNormalize(Vector2.UnitX) * 10f + Main.rand.NextVector2Circular(6f, 3f);
                    Vector2 vel = Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedByRandom(MathHelper.ToRadians(15f)) * Main.rand.NextFloat(0.1f, 9.4f);
                    new ShinyOrbParticle(pos, vel, Color.Lerp(Color.RoyalBlue, Color.DeepSkyBlue, Main.rand.NextFloat()), 40, 0.86f).Spawn();
                }
                Init = true;
            }

            Projectile.velocity.Y = Math.Min(Projectile.velocity.Y + GravityPerUpdate, MaxFallSpeed);
            UpdateLifetimeFade();
            Projectile.rotation = Projectile.velocity.ToRotation();
            if (Main.rand.NextBool(3))
            {
                Color lerpColor = Color.Lerp(Color.DeepSkyBlue, Color.RoyalBlue, Main.rand.NextFloat());
                new ShinyOrbParticle(Projectile.Center + Main.rand.NextVector2Circular(3f, 3f), Projectile.velocity / 4f, lerpColor, 40, Main.rand.NextFloat(0.27f, 0.38f) * 2.3f).Spawn();
            }
            if (Main.rand.NextBool(8))
            {
                Vector2 pos = Projectile.Center + Main.rand.NextVector2Circular(6f, 3f);
                Vector2 vel = Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedByRandom(MathHelper.PiOver4) * Main.rand.NextFloat(0.1f, 1.4f);
                new KiraStar(pos, vel, Color.Lerp(Color.RoyalBlue, Color.DeepSkyBlue, Main.rand.NextFloat()), 40, 0.127f, 1f).Spawn();
                new KiraStar(pos, vel, Color.White, 40, 0.097f, 1f).Spawn();
            }
        }
        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            modifiers.DisableCrit();
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            Projectile.Kill();
        }
        public override void OnKill(int timeLeft)
        {
            if (timeLeft <= 1)
                return;

            new CrossGlow(Projectile.Center, Color.RoyalBlue, 40, 0.12f, 1f).Spawn();
            new CrossGlow(Projectile.Center, Color.SkyBlue, 40, 0.08f, 1f).Spawn();
            new CrossGlow(Projectile.Center, Color.White, 40, 0.06f, 1f).Spawn();
            for(int i = 0;i<16;i++)
            {
                Vector2 vel = Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2() * Main.rand.NextFloat(0.1f, 2.9f);
                Color lerpColor = Color.Lerp(Color.DeepSkyBlue, Color.RoyalBlue, Main.rand.NextFloat());
                new ShinyOrbParticle(Projectile.Center + Main.rand.NextVector2Circular(3f, 3f), vel, lerpColor, 40, Main.rand.NextFloat(0.27f, 0.38f) * 2.3f).Spawn();
            }
            SoundEngine.PlaySound(SoundID.NPCHit5 with { Pitch = 0.30f, PitchVariance = 0.20f}, Projectile.Center);
        }
        public override bool PreDraw(ref Color lightColor)
        {
            PixelatedRenderManager.BeginDrawProj = true;
            return false;
        }

        public void RenderPixelated(SpriteBatch sb)
        {
            RenderingExtensions.EnterShaderAreaPixel(BlendState.Additive);
            DrawCoreStar(sb);
            DrawTrails(LuxTexture.Trail_ManaStreak.Texture, Color.RoyalBlue, 1.28f);
            DrawTrails(LuxTexture.Trail_ManaStreak.Texture, Color.DeepSkyBlue, 1.06f);
            DrawTrails(LuxTexture.Trail_ManaStreak.Texture, Color.SkyBlue,0.68f);
            DrawTrails(LuxTexture.Trail_ManaStreak.Texture, Color.AliceBlue, 0.34f);
            RenderingExtensions.EndShaderAreaPixel();
        }

        public void DrawCoreStar(SpriteBatch sb)
        {

            Texture2D star = LuxTexture.Particle_SharpTear;
            Texture2D fuseball = LuxTexture.Particle_FusableBall.Value;
            Texture2D projTex = LuxTexture.Particle_ShinyOrbHard.Value;
            float oriScale = 0.72f;
            float fuseballScale = oriScale * 0.13f;
            float projTexScale = oriScale * 0.72f;

            QuickDraw(sb, fuseball, Color.RoyalBlue, new Vector2(1.5f, 0.5f), fuseballScale, 0f);
            QuickDraw(sb, fuseball, Color.DeepSkyBlue, new Vector2(1.2f, 0.8f), fuseballScale, 0);
            QuickDraw(sb, projTex, Color.White, new Vector2(1.5f, 0.5f), projTexScale, 0f);
            QuickDraw(sb, star, Color.DeepSkyBlue, new Vector2(1.27f, 0.5f), 0.72f, 0f, MathHelper.PiOver2);
            QuickDraw(sb, star, Color.SkyBlue, new Vector2(1.27f, 0.5f), 0.62f, 0f, MathHelper.PiOver2);
            QuickDraw(sb, projTex, Color.White, new Vector2(1.2f, 0.8f), projTexScale);
        }
        public void QuickDraw(SpriteBatch sb, Texture2D tex, Color color, Vector2 shape, float scaleMul, float posOffset = 0f, float rotFixer = 0f)
        {
            Vector2 projPos = Projectile.Center - Main.screenPosition;
            sb.Draw(tex, projPos - Projectile.velocity.SafeNormalize(Vector2.UnitX) * posOffset, null, color * Projectile.Opacity, Projectile.rotation + rotFixer, tex.Size()/2f, Projectile.scale * shape * scaleMul, 0, 0);
        }
        public void DrawTrails(Asset<Texture2D> useTex, Color drawColor, float multipleSize = 1f, float alphaValue = 1f, float offsetHeight = 1f)
        {
            float laserLength = 50;
            LuxShader.StandardFlowShader.Parameters["LaserTextureSize"].SetValue(useTex.Size());
            LuxShader.StandardFlowShader.Parameters["targetSize"].SetValue(new Vector2(laserLength, useTex.Height()));
            LuxShader.StandardFlowShader.Parameters["uTime"].SetValue(Main.GlobalTimeWrappedHourly * -55.2f);
            LuxShader.StandardFlowShader.Parameters["uColor"].SetValue(drawColor.ToVector4() * alphaValue * Projectile.Opacity);
            LuxShader.StandardFlowShader.Parameters["uFadeoutLength"].SetValue(0.8f);
            LuxShader.StandardFlowShader.Parameters["uFadeinLength"].SetValue(0.1f);
            LuxShader.StandardFlowShader.CurrentTechnique.Passes[0].Apply();
            if (Projectile.oldPos.Length < 3)
                return;

            Projectile.GetValidTrailHistory(out List<Vector2> validPosition, out List<float> validRot, Projectile.oldPos, Projectile.oldRot);
            DrawSetting drawSetting = new DrawSetting(useTex.Value, true, false);
            List<TrailDrawDate> trailDrawDates = [];
            int posCount = validPosition.Count;
            for (int j = 0; j < posCount - 1; j++)
            {
                float rot = (validPosition[j + 1] - validPosition[j]).ToRotation();
                float ratio = j / (posCount - 1);
                Vector2 posOffset = rot.ToRotationVector2().RotatedBy(MathHelper.PiOver2) * offsetHeight;
                trailDrawDates.Add(new(validPosition[j] + Projectile.Size / 2 + posOffset, drawColor, new Vector2(0, 8 * multipleSize * Projectile.scale), rot));
            }
            TrailRender.DrawTrail([.. trailDrawDates], drawSetting);
        }
        public float GetAlphaFade(float t)
        {
            return MathHelper.Lerp(0.3f, 1f, t);
        }
        public Vector2 GetScale(float t)
        {
            Vector2 starScale = new(1.2f, 0.8f);
            Vector2 beginScale = new(0.5f, 0.2f);
            return Vector2.Lerp(beginScale, starScale, t) * 0.921f;
        }

        private void ApplyGrowthScale()
        {
            float progress = MathHelper.Clamp(Projectile.ai[0], 0f, 1f);
            Projectile.scale = MathHelper.Lerp(1f, 0.5f, progress);

            Vector2 center = Projectile.Center;
            int hitboxSize = Math.Max(1, (int)MathF.Round(BaseHitboxSize * Projectile.scale));
            Projectile.width = hitboxSize;
            Projectile.height = hitboxSize;
            Projectile.Center = center;
        }

        private void UpdateLifetimeFade()
        {
            if (Projectile.timeLeft > FadeTicks)
            {
                Projectile.Opacity = 1f;
                return;
            }

            float fade = MathHelper.Clamp(Projectile.timeLeft / (float)FadeTicks, 0f, 1f);
            Projectile.Opacity = fade * fade * (3f - 2f * fade);
        }

        public override bool? CanDamage()
            => Projectile.timeLeft > 4 && Projectile.Opacity > 0.15f ? null : false;
    }
}
