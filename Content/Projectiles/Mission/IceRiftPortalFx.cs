using Luxcinder.Common.Graphics.Vfx;
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics;
using ReLogic.Content;
using Luxcinder.Assets.Register;

namespace Luxcinder.Content.Projectiles.Mission
{
    public class IceRiftPortalFx : ModProjectile
    {
        private const int OpeningOpen = 24;
        private const int OpeningHold = 52;
        private const int OpeningFade = 30;
        private const int OpeningTotal = OpeningOpen + OpeningHold + OpeningFade;
        private const int StartPeak = 24;
        private const int StartShrink = 26;
        private const int StartTotal = StartPeak + StartShrink;
        public const int ClosingFadeTicks = 40;
        private const string NoiseTexturePath = "Luxcinder/Assets/Textures/SoftNoise";

        private int Timer => (int)Projectile.localAI[0];
        private static Texture2D _whitePixel;
        private static Texture2D _underglow;
        private static Texture2D _softRing;
        private static Texture2D _hardRing;
        private static Texture2D _softOrb;
        private static Texture2D _hardOrb;
        private static Texture2D _coreGlow;

        private bool Shrinking => Projectile.ai[0] == 1f;
        // ai[0] = 2: close an already-open portal gradually (shrink/fade over ClosingFadeTicks).
        private bool Closing => Projectile.ai[0] == 2f;

        private float ExtraHoldTicks => (Shrinking || Closing) ? 0f : MathF.Max(0f, Projectile.ai[2]);

        private int FullTicks => Shrinking ? StartTotal : Closing ? ClosingFadeTicks : OpeningTotal + (int)ExtraHoldTicks;

        public override string Texture => NoiseTexturePath;

        public override void SetDefaults()
        {
            Projectile.width = 112;
            Projectile.height = 112;
            Projectile.aiStyle = -1;
            Projectile.tileCollide = false;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.damage = 0;
            Projectile.penetrate = -1;
            Projectile.netImportant = true;
            Projectile.timeLeft = OpeningTotal + 10;
        }

        public override void AI()
        {
            Projectile.localAI[0]++;
            int timer = Timer;
            bool closing = Closing;
            if (closing)
            {
                Projectile.localAI[1]++;
                int closeTimer = (int)Projectile.localAI[1];
                int needed = Math.Max(1, ClosingFadeTicks - closeTimer + 1);
                if (Projectile.timeLeft < needed)
                    Projectile.timeLeft = needed;
                if (closeTimer >= ClosingFadeTicks)
                {
                    Projectile.active = false;
                    return;
                }
            }
            else if (!Shrinking && ExtraHoldTicks > 0f)
            {
                int needed = FullTicks - timer + 1;
                if (Projectile.timeLeft < needed)
                    Projectile.timeLeft = needed;
            }

            float glow = Progress;
            Lighting.AddLight(Projectile.Center, new Vector3(0.15f, 0.62f, 1.0f) * glow);

            bool coreActive = !Shrinking && !closing && timer >= OpeningOpen - 6;
            if (timer % 4 == 0 && Main.rand.NextFloat() < MathF.Min(1f, glow * 0.8f))
            {
                Dust dust = Dust.NewDustDirect(
                    Projectile.Center + new Vector2(Main.rand.NextFloat(-64f, 64f), Main.rand.NextFloat(-17f, 16f)),
                    4, 4, DustID.IceTorch);
                dust.velocity = new Vector2(Main.rand.NextFloat(-0.4f, 0.4f), Main.rand.NextFloat(-0.9f, 0.2f));
                dust.noGravity = true;
                dust.fadeIn = 1f;
                dust.alpha = 120;
            }

            if (coreActive && Main.rand.NextFloat() < 0.12f)
            {
                Dust burst = Dust.NewDustPerfect(
                    Projectile.Center + Main.rand.NextVector2Circular(16f, 16f),
                    DustID.IceTorch,
                    Main.rand.NextVector2Circular(0.8f, 0.8f),
                    160,
                    default,
                    1f);
                burst.noGravity = true;
                burst.fadeIn = 1f;
            }

            if (!closing && timer >= FullTicks)
                Projectile.active = false;
        }

        private float Progress
        {
            get
            {
                int t = Timer;
                if (Shrinking)
                {
                    if (t < StartPeak) return 1f;
                    return 1f - SmootherStep((t - StartPeak) / (float)StartShrink);
                }
                else if (Closing)
                {
                    return 1f - SmootherStep(Projectile.localAI[1] / (float)ClosingFadeTicks);
                }
                else
                {
                    if (t < OpeningOpen)
                        return SmootherStep(t / (float)OpeningOpen);
                    int holdEnd = OpeningOpen + OpeningHold + (int)ExtraHoldTicks;
                    if (t >= holdEnd)
                        return 1f - SmootherStep((t - holdEnd) / (float)OpeningFade);
                    return 1f;
                }
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Asset<Texture2D> noise = ModContent.Request<Texture2D>(NoiseTexturePath, AssetRequestMode.ImmediateLoad);
            if (_whitePixel is null)
            {
                _whitePixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
                _whitePixel.SetData(new[] { Color.White });
            }
            if (_underglow is null)
                _underglow = TextureCache.Get("Luxcinder/Assets/Textures/Procedural/SoftGasBlob");
            if (_softRing is null)
                _softRing = TextureCache.Get("Luxcinder/Assets/Textures/Particles/Particle_Ring");
            if (_hardRing is null)
                _hardRing = TextureCache.Get("Luxcinder/Assets/Textures/Particles/Particle_RingHard");
            if (_softOrb is null)
                _softOrb = TextureCache.Get("Luxcinder/Assets/Textures/Particles/Particle_ShinyOrb");
            if (_hardOrb is null)
                _hardOrb = TextureCache.Get("Luxcinder/Assets/Textures/Particles/Particle_ShinyOrbHard");
            if (_coreGlow is null)
                _coreGlow = TextureCache.Get("Luxcinder/Assets/Textures/Particles/Particle_FusableBall");

            Texture2D pixel = _whitePixel;
            float progress = Progress;
            if (progress <= 0.001f)
                return false;

            Vector2 drawPos = Projectile.Center - Main.screenPosition;
            bool sideCircle = Projectile.ai[1] == 1f;
            float diskPx = Projectile.width * 1.0f;
            float sizeScale = diskPx / 112f;
            Vector2 scale = sideCircle
                ? new Vector2(diskPx * 2.8f / 1.7f, diskPx * 1.1f / 1.7f)
                : new Vector2(diskPx, diskPx);
            int timer = Timer;
            float pulse = 1f + MathF.Sin(timer * 0.041f) * 0.02f;
            float openScale = Shrinking
                ? 1f
                : Closing
                    ? MathHelper.Clamp(progress, 0.02f, 1f)
                    : SmootherStep(MathHelper.Clamp(timer / (float)OpeningOpen, 0f, 1f));

            Effect effect = LuxShader.IceRiftPortal;
            bool shaderReady = effect is { IsDisposed: false };

            SpriteBatch spriteBatch = Main.spriteBatch;
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearWrap, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

            if (!sideCircle)
            {
                float underTarget = diskPx * 2.1f * openScale;
                spriteBatch.Draw(
                    _underglow,
                    drawPos,
                    null,
                    new Color(0.15f, 0.50f, 1.0f) * (0.55f * progress),
                    0f,
                    _underglow.Size() * 0.5f,
                    new Vector2(underTarget / MathF.Max(1f, _underglow.Width)),
                    SpriteEffects.None,
                    0f);
            }

            float softRingTarget = diskPx * (sideCircle ? 1.05f : 1.18f) * openScale;
            spriteBatch.Draw(
                _softRing,
                drawPos,
                null,
                new Color(0.14f, 0.42f, 0.90f) * (0.38f * progress),
                timer * 0.0025f,
                _softRing.Size() * 0.5f,
                new Vector2(softRingTarget * pulse / MathF.Max(1f, _softRing.Width)),
                SpriteEffects.None,
                0f);

            if (!sideCircle)
            {
                float hardRingTarget = diskPx * 1.04f * pulse * openScale;
                spriteBatch.Draw(
                    _hardRing,
                    drawPos,
                    null,
                    new Color(0.55f, 0.88f, 1.0f) * (0.7f * progress),
                    -timer * 0.004f,
                    _hardRing.Size() * 0.5f,
                    new Vector2(hardRingTarget / MathF.Max(1f, _hardRing.Width)),
                    SpriteEffects.None,
                    0f);

                float coreTarget = diskPx * 0.55f * (1f + 0.12f * MathF.Sin(timer * 0.07f)) * openScale;
                spriteBatch.Draw(
                    _coreGlow,
                    drawPos,
                    null,
                    Color.White * (0.9f * progress),
                    0f,
                    _coreGlow.Size() * 0.5f,
                    new Vector2(coreTarget / MathF.Max(1f, _coreGlow.Width)),
                    SpriteEffects.None,
                    0f);

                if (!Shrinking && timer <= 56)
                {
                    float ripple = SmootherStep(timer / 52f);
                    float rippleFade = 1f - SmootherStep((timer - 16f) / 36f);
                    float radius = MathHelper.Lerp(47f, 199f, ripple) * sizeScale * openScale;
                    float ringScale = radius * 2f / MathF.Max(1f, _softRing.Width);
                    spriteBatch.Draw(
                        _softRing,
                        drawPos,
                        null,
                        new Color(0.45f, 0.82f, 1.0f) * (0.55f * rippleFade),
                        0f,
                        _softRing.Size() * 0.5f,
                        new Vector2(ringScale * 0.62f, ringScale),
                        SpriteEffects.None,
                        0f);
                }

                for (int i = 0; i < 26; i++)
                {
                    int age = timer - i * 6;
                    if (age < 0 || age > 66) continue;
                    float travel = age / 66f;
                    float enter = SmootherStep(travel / 0.10f);
                    float exit = 1f - SmootherStep((1f - travel) / 0.15f);
                    float amount = progress * enter * exit;
                    if (amount <= 0.001f) continue;

                    float angle = DeterministicRange(i * 131 + 17, 0f, MathHelper.TwoPi);
                    float radius = MathHelper.Lerp(13f, 182f, travel) * sizeScale * openScale;
                    float wobble = MathF.Sin(timer * 0.05f + i * 0.35f) * MathHelper.Lerp(4.2f, 1.2f, travel) * sizeScale * openScale;
                    Vector2 pos = drawPos + new Vector2(
                        MathF.Cos(angle) * radius * (travel < 0.4f ? MathHelper.Lerp(0.4f, 1f, travel / 0.4f) : 1f),
                        MathF.Sin(angle) * radius + wobble);
                    Color color = Color.Lerp(
                        new Color(0.30f, 0.70f, 1.0f),
                        new Color(1.0f, 1.0f, 1.0f),
                        (i % 6) / 5f);

                    spriteBatch.Draw(
                        _softOrb,
                        pos,
                        null,
                        color * (amount * 0.75f),
                        angle,
                        _softOrb.Size() * 0.5f,
                        new Vector2((0.14f + (i % 5) * 0.03f) * sizeScale),
                        SpriteEffects.None,
                        0f);

                    if (i % 3 == 0)
                    {
                        spriteBatch.Draw(
                            _hardOrb,
                            pos,
                            null,
                            new Color(0.9f, 0.97f, 1.0f) * (amount * 0.85f),
                            0f,
                            _hardOrb.Size() * 0.5f,
                            (0.09f + (i % 5) * 0.02f) * sizeScale,
                            SpriteEffects.None,
                            0f);
                    }
                }
            }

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
                if (VfxMaterials.TryConfigurePortal(effect,progress,view*projection,timer/60f))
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

        private static float SmootherStep(float value)
        {
            value = MathHelper.Clamp(value, 0f, 1f);
            return value * value * value * (value * (value * 6f - 15f) + 10f);
        }

        private static float DeterministicRange(int seed, float minimum, float maximum)
        {
            uint value = unchecked((uint)(seed * 747796405 + 2891336453));
            value = ((value >> ((int)(value >> 28) + 4)) ^ value) * 277803737u;
            value = (value >> 22) ^ value;
            float amount = (value & 0x00FFFFFFu) / 16777215f;
            return MathHelper.Lerp(minimum, maximum, amount);
        }
    }
}
