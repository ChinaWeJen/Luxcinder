using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using ReLogic.Content;
using Luxcinder.Assets.Register;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities
{
    public class DazedGraspPortal : ModProjectile
    {
        private const int OpenTicks = 42;
        private const int HoldTicks = 30;
        private const int FadeTicks = 30;
        private const int TotalTicks = OpenTicks + HoldTicks + FadeTicks;
        private const string NoiseTexturePath = "Luxcinder/Assets/Textures/SoftNoise";

        private int Timer => (int)Projectile.localAI[0];
        private static Texture2D _whitePixel;

        public override string Texture => NoiseTexturePath;

        public override void SetDefaults()
        {
            Projectile.width = 112;
            Projectile.height = 48;
            Projectile.aiStyle = -1;
            Projectile.tileCollide = false;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.damage = 0;
            Projectile.penetrate = -1;
            Projectile.netImportant = true;
            Projectile.timeLeft = TotalTicks + 10;
        }

        public override void AI()
        {
            Projectile.localAI[0]++;
            int timer = Timer;

            if (Main.netMode != NetmodeID.MultiplayerClient && timer == OpenTicks)
            {
                int slotIndex = (int)Projectile.ai[0];
                int bossId = (int)Projectile.ai[1];
                Vector2 spawnPos = Projectile.Center + new Vector2(0f, 4f);
                int index = NPC.NewNPC(Projectile.GetSource_FromAI(), (int)spawnPos.X, (int)spawnPos.Y,
                    ModContent.NPCType<NucleusDazedGrasp>(), ai0: slotIndex, ai1: bossId);
                if (index < Main.maxNPCs)
                {
                    NPC grasp = Main.npc[index];
                    grasp.Center = spawnPos;
                    grasp.netUpdate = true;
                }
            }

            if (timer >= TotalTicks)
            {
                Projectile.Kill();
                return;
            }
            if (Main.dedServ)
                return;

            if (timer == OpenTicks)
            {
                for (int i = 0; i < 14; i++)
                {
                    Dust dust = Dust.NewDustDirect(Projectile.Center + new Vector2(-52f, -12f), 104, 26, DustID.PurpleTorch);
                    dust.velocity = new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-3.4f, -0.8f));
                    dust.noGravity = true;
                    dust.fadeIn = 1.1f;
                }
            }
            float glow = OpenProgress * FadeAlpha;
            Lighting.AddLight(Projectile.Center, new Vector3(0.42f, 0.14f, 0.62f) * glow);

            if (Timer % 5 == 0 && Main.rand.NextFloat() < glow)
            {
                Dust dust = Dust.NewDustDirect(
                    Projectile.Center + new Vector2(Main.rand.NextFloat(-100f, 100f), Main.rand.NextFloat(-26f, 16f)),
                    4, 4, DustID.PurpleTorch);
                dust.velocity = new Vector2(Main.rand.NextFloat(-0.35f, 0.35f), Main.rand.NextFloat(-1.7f, -0.5f));
                dust.noGravity = true;
                dust.fadeIn = 1f;
                dust.alpha = 120;
            }

        }

        private float OpenProgress => MathHelper.Clamp(Timer / (float)OpenTicks, 0f, 1f);

        private float FadeAlpha => Timer < OpenTicks + HoldTicks ? 1f : MathHelper.Clamp(1f - (Timer - OpenTicks - HoldTicks) / (float)FadeTicks, 0f, 1f);

        public override bool PreDraw(ref Color lightColor)
        {
            Asset<Texture2D> noise = ModContent.Request<Texture2D>(NoiseTexturePath, AssetRequestMode.ImmediateLoad);
            if (_whitePixel is null)
            {
                _whitePixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
                _whitePixel.SetData(new[] { Color.White });
            }
            Texture2D pixel = _whitePixel;

            float progress = OpenProgress * FadeAlpha;
            Vector2 drawPos = Projectile.Center - Main.screenPosition;
            Vector2 scale = new Vector2(Projectile.width * 2f, Projectile.height * 1.85f);

            Effect effect = LuxShader.DazedGraspPortal;
            bool shaderReady = effect is { IsDisposed: false };

            SpriteBatch spriteBatch = Main.spriteBatch;
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearWrap, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

            Main.EntitySpriteDraw(noise.Value, drawPos, null, new Color(0.4f, 0.15f, 0.8f) * (0.38f * FadeAlpha), 0f, noise.Size() * 0.5f, new Vector2(0.5f, 0.19f), SpriteEffects.None);

            if (shaderReady)
            {
                Matrix view = Main.GameViewMatrix.TransformationMatrix;
                Matrix projection = Matrix.CreateOrthographicOffCenter(
                    0f,
                    Main.instance.GraphicsDevice.Viewport.Width,
                    Main.instance.GraphicsDevice.Viewport.Height,
                    0f,
                    0f,
                    1f);
                float swirlAngle = Timer * 0.035f;
                if (VfxMaterials.TryConfigurePortal(effect,progress,view*projection,Timer/60f))
                {
                    effect.CurrentTechnique.Passes[0].Apply();
                    Main.instance.GraphicsDevice.Textures[1] = noise.Value;
                    Main.instance.GraphicsDevice.SamplerStates[1] = SamplerState.LinearWrap;
                    Main.EntitySpriteDraw(pixel,drawPos,null,Color.White,0f,pixel.Size()*0.5f,scale,SpriteEffects.None);
                }
            }

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
            return false;
        }
    }
}
