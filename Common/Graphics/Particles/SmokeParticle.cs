using Luxcinder.Assets.Register;
using Luxcinder.Core.ParticleSystem;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using System;
using Terraria;

namespace Luxcinder.Common.Graphics.Particles
{
    public class SmokeParticle : BaseParticle
    {
        public override int UseBlendStateID => BlendStateID.Additive;
        public bool UseAlt;
        public float WindFactor;
        public SmokeParticle(Vector2 position, Vector2 velocity, Color color, int lifetime, float scale, float opacity, float Rot, bool useAlt = false, float windFactor = 0f)
        {
            Position = position;
            Velocity = velocity;
            DrawColor = color;
            Lifetime = lifetime;
            Rotation = Rot;
            Opacity = opacity;
            Scale = scale;
            UseAlt = useAlt;
            WindFactor = windFactor;
        }
        public override void OnSpawn()
        {
        }

        public override void Update()
        {
            Velocity *= 0.9f;
            if (WindFactor != 0f)
                Velocity.X += Main.WindForVisuals * 0.1f * WindFactor;
            Opacity = MathHelper.Lerp(Opacity, MathHelper.Lerp(Opacity, 0, 0.3f), 0.12f);
        }

        public override void Draw(SpriteBatch spriteBatch)
        {
            float brightness = (float)Math.Pow(Lighting.Brightness((int)(Position.X / 16f), (int)(Position.Y / 16f)), 0.15);
            Asset<Texture2D> texture = UseAlt ? LuxTexture.Particle_SmokeAlt.Texture : LuxTexture.Particle_Smoke.Texture;

            Rectangle frame = texture.Frame(4, 4, (int)(LifetimeRatio * 16) % 4, (int)(LifetimeRatio * 4));
            Vector2 origin = frame.Size() * 0.5f;
            spriteBatch.Draw(texture.Value, Position - Main.screenPosition, frame, DrawColor * brightness * Opacity, Rotation, origin, Scale, 0, 0f);
        }
    }
}
