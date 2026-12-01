using System;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Core.ParticleSystem;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Graphics.Particles
{

    public class MaliceHitImpactParticle : BaseParticle
    {
        public override int UseBlendStateID => BlendStateID.Additive;

        private const int StreakCount = 12;

        private readonly Vector2[] _streakDirs;
        private readonly float[] _streakLens;
        private readonly float[] _streakWidths;
        private readonly float[] _streakColors;

        public MaliceHitImpactParticle(Vector2 center)
        {
            Position = center;
            Lifetime = 13;
            Opacity = 1f;
            Scale = 1f;
            DrawColor = Color.White;

            _streakDirs = new Vector2[StreakCount];
            _streakLens = new float[StreakCount];
            _streakWidths = new float[StreakCount];
            _streakColors = new float[StreakCount];

            Color deep = new(120, 30, 210);
            Color bright = new(235, 160, 255);
            for (int i = 0; i < StreakCount; i++)
            {
                _streakDirs[i] = Main.rand.NextVector2Unit();
                _streakLens[i] = Main.rand.NextFloat(16f, 38f);
                _streakWidths[i] = Main.rand.NextFloat(1.1f, 2.6f);
                _streakColors[i] = Main.rand.NextFloat();
            }
        }

        public override void Update()
        {
            base.Update();
        }

        private static Texture2D _sharedNoise;
        private static Texture2D SharedNoise => _sharedNoise ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise", AssetRequestMode.ImmediateLoad).Value;

        public override void Draw(SpriteBatch spriteBatch)
        {
            Effect ringEffect = LuxShader.RingTrail;
            Effect sparkEffect = LuxShader.MuzzleSpark;
            if (ringEffect is null || ringEffect.IsDisposed || sparkEffect is null || sparkEffect.IsDisposed)
                return;

            Texture2D noise = SharedNoise;

            float t = MathHelper.Clamp(Time / (float)Lifetime, 0f, 1f);
            float inv = 1f - t;
            float easeOut = 1f - (1f - t) * (1f - t);

            spriteBatch.End();
            try
            {

                float radius = MathHelper.Lerp(6f, 46f, easeOut);
                float ringWidth = MathHelper.Lerp(9f, 1.5f, t);
                int ringCount = 32;
                Vector2[] ringPts = new Vector2[ringCount];
                for (int i = 0; i < ringCount; i++)
                {
                    float ang = i / (float)ringCount * MathHelper.TwoPi;
                    ringPts[i] = Position + new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * radius;
                }
                Color ringColor = Color.Lerp(new Color(210, 130, 255), new Color(140, 50, 255), t) * (inv * 0.85f);
                LuxPrimitiveTrail ringTrail = new(
                    _ => ringWidth,
                    _ => ringColor,
                    ringEffect, 26, true);
                ringTrail.Draw(ringPts, -Main.screenPosition, noise, (float)Main.time * 0.35f, closed: true);

                for (int i = 0; i < StreakCount; i++)
                {
                    float len = _streakLens[i] * (0.3f + 0.7f * easeOut);
                    Vector2 head = Position + _streakDirs[i] * len;
                    Vector2 mid = Position + _streakDirs[i] * len * 0.55f;
                    Color col = Color.Lerp(new Color(120, 30, 210), new Color(235, 160, 255), _streakColors[i]) * (inv * 0.9f);
                    LuxPrimitiveTrail streak = new(
                        _ => _streakWidths[i],
                        _ => col,
                        sparkEffect, 12, false);
                    streak.Draw(new Vector2[] { Position, mid, head, head + _streakDirs[i] * 2f }, -Main.screenPosition, noise,
                        (float)Main.GlobalTimeWrappedHourly * 1.9f + i * 1.7f, false);
                }
            }
            catch
            {
            }
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        }
    }
}