using System;
using Microsoft.Xna.Framework;
using Terraria;
using Luxcinder.Assets.Register;
using Luxcinder.Core.ParticleSystem;

namespace Luxcinder.Common.Graphics.Particles
{
    public class ReloadFlyParticle : BaseParticle
    {
        public override string Texture => LuxTexture.Particle_ShinyOrb.Path;
        public override int UseBlendStateID => BlendStateID.Additive;

        private readonly Color _initColor;
        private readonly float _initScale;
        private readonly Vector2 _center;
        private readonly float _ringRadius;
        private readonly int _lingerFrames;
        private readonly int _owner;
        private readonly float _speed;
        private readonly float _phase;
        private float _angle;
        private float _orbitSpeed;

        public ReloadFlyParticle(Vector2 ringCenter, float ringRadius, int lingerFrames, int owner, Color color, float speed, float scale)
        {
            _center = ringCenter;
            _ringRadius = ringRadius;
            _lingerFrames = lingerFrames;
            _owner = owner;
            _initColor = DrawColor = color;
            _initScale = scale;
            Scale = scale;
            _speed = speed;
            _angle = Main.rand.NextFloat(0f, MathHelper.TwoPi);
            _phase = Main.rand.NextFloat(0f, MathHelper.TwoPi);
            _orbitSpeed = Main.rand.Next(2) == 0
                ? Main.rand.NextFloat(0.02f, 0.04f)
                : -Main.rand.NextFloat(0.02f, 0.04f);

            Position = ringCenter + new Vector2((float)Math.Cos(_angle), (float)Math.Sin(_angle)) * ringRadius;
            Lifetime = _lingerFrames + 300;
        }

        public override void Update()
        {
            if (Time < _lingerFrames)
            {
                float expandT = MathHelper.Clamp(Time / 12f, 0f, 1f);
                float wobble = (float)Math.Sin(Time * 0.08f + _phase) * 8f;
                _angle += _orbitSpeed;
                float radius = MathHelper.Lerp(6f, _ringRadius + wobble, expandT);
                Vector2 target = _center + new Vector2((float)Math.Cos(_angle), (float)Math.Sin(_angle)) * radius;
                Velocity = target - Position;
                Opacity = 1f;
                Scale = _initScale;
                return;
            }

            Player player = Main.player[_owner];
            Vector2 aim = (Main.MouseWorld - player.Center).SafeNormalize(Vector2.UnitX);
            Vector2 muzzle = player.MountedCenter + aim * 16f;
            Vector2 toMuzzle = muzzle - Position;
            float dist = toMuzzle.Length();

            if (dist < 12f)
            {
                Kill();
                return;
            }

            Velocity = toMuzzle / dist * _speed;

            float arrive = MathHelper.Clamp(dist / (_speed * 6f), 0f, 1f);
            Opacity = arrive;
            Scale = _initScale * MathHelper.Lerp(0.6f, 1f, arrive);

            if (Time % 2 == 0)
                new ShinyOrbParticle(Position, Vector2.Zero, _initColor * 0.6f, 10, Scale * 0.5f).Spawn();
        }
    }
}
