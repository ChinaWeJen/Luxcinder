using System;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.Items.Weapons;
using Luxcinder.Core.ParticleSystem;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader;

namespace Luxcinder.Common.Graphics.Particles
{
    public class MuzzleSparkBurstParticle : BaseParticle
    {
        public override int UseBlendStateID => BlendStateID.Additive;

        private const int StreakCount = 14;

        private readonly struct SparkStreak
        {
            public readonly Vector2 Dir;
            public readonly float Length;
            public readonly float Width;
            public readonly float Jitter;
            public readonly Color Color;
            public readonly int Delay;

            public SparkStreak(Vector2 dir, float length, float width, float jitter, Color color, int delay)
            {
                Dir = dir;
                Length = length;
                Width = width;
                Jitter = jitter;
                Color = color;
                Delay = delay;
            }
        }

        private Vector2 _basePos;
        private readonly Player _player;
        private readonly float _muzzleLen;
        private readonly SparkStreak[] _streaks;

        public MuzzleSparkBurstParticle(Vector2 muzzle, Vector2 aimDir, Player player, float muzzleLen)
        {
            _player = player;
            _muzzleLen = muzzleLen;
            _basePos = muzzle;
            Position = muzzle;
            Lifetime = 12;
            Opacity = 1f;
            Scale = 1f;
            DrawColor = Color.White;

            Color deep = new(120, 30, 210);
            Color bright = new(235, 160, 255);

            _streaks = new SparkStreak[StreakCount];
            for (int i = 0; i < StreakCount; i++)
            {
                float spread = Main.rand.NextFloat(-0.6f, 0.85f);
                Vector2 dir = aimDir.SafeNormalize(Vector2.UnitX).RotatedBy(spread);
                float len = Main.rand.NextFloat(18f, 44f);
                float width = Main.rand.NextFloat(1.1f, 2.6f);
                float jitter = Main.rand.NextFloat(0f, 25f);
                Color col = Color.Lerp(deep, bright, Main.rand.NextFloat());
                int delay = Main.rand.Next(0, 3);
                _streaks[i] = new SparkStreak(dir, len, width, jitter, col, delay);
            }
        }

        public override void OnSpawn()
        {
        }

        public override void Update()
        {

            if (_player is not null)
            {
                MalicePlayer mp = _player.GetModPlayer<MalicePlayer>();
                if (mp is not null)
                {

                    if (mp.RaisedMuzzleWorld is Vector2 worldMuzzle)
                    {
                        _basePos = worldMuzzle;
                    }
                    else
                    {
                        Vector2 gunDir = _player.itemRotation.ToRotationVector2() * _player.direction;
                        Vector2 muzzle = _player.Center + gunDir * _muzzleLen;
                        _basePos = mp.RaisedMuzzle(muzzle);
                    }
                }
            }
            Position += Velocity;
            base.Update();
        }

        private static Texture2D _sharedNoise;
        private static Texture2D SharedNoise => _sharedNoise ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise", AssetRequestMode.ImmediateLoad).Value;

        public override void Draw(SpriteBatch spriteBatch)
        {
            Effect effect = LuxShader.MuzzleSpark;
            if (effect is null || effect.IsDisposed)
                return;

            Texture2D noise = SharedNoise;

            spriteBatch.End();
            try
            {
                for (int i = 0; i < _streaks.Length; i++)
                {
                    SparkStreak s = _streaks[i];
                    if (Time < s.Delay)
                        continue;

                    int activeFrames = Lifetime - s.Delay;
                    if (activeFrames <= 0)
                        continue;
                    float localT = MathHelper.Clamp((Time - s.Delay) / (float)activeFrames, 0f, 1f);
                    float alpha = (1f - localT) * 0.9f;
                    if (alpha <= 0f)
                        continue;

                    float lenFactor = MathHelper.Lerp(0.25f, 1f, (float)Math.Sqrt(localT));
                    float widthFactor = 1f - localT * localT;

                    Vector2 head = _basePos + s.Dir * s.Length * lenFactor;
                    Vector2 mid = _basePos + s.Dir * s.Length * 0.55f * lenFactor
                        + s.Dir.RotatedBy(MathHelper.PiOver2) * 2.5f * (float)Math.Sin(s.Jitter + s.Length);

                    Color col = s.Color * alpha;
                    LuxPrimitiveTrail trail = new(
                        _ => s.Width * widthFactor + 0.2f,
                        _ => col,
                        effect, 26, false);
                    trail.Draw(new Vector2[] { _basePos, mid, head, head + s.Dir * 2f }, -Main.screenPosition, noise,
                        (float)Main.GlobalTimeWrappedHourly * 1.9f + s.Jitter, false);
                }
            }
            catch
            {
            }
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        }
    }
}