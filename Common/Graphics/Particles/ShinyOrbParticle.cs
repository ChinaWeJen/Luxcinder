using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Terraria;
using Luxcinder.Core.ParticleSystem;
using Luxcinder.Assets.Register;

namespace Luxcinder.Common.Graphics.Particles
{
    public class ShinyOrbParticle : BaseParticle
    {
        public int BlendStateType;
        public override int UseBlendStateID => BlendStateType;
        public bool GlowCenter = true;
        public Color InitColor;
        private bool HardTex;
        public ShinyOrbParticle(Vector2 position, Vector2 velocity, Color color, int lifeTime, float scale, bool glowCenter = true, bool hardTex = false, int? blendStateType = null)
        {
            Position = position;
            Velocity = velocity;
            DrawColor = InitColor = color;
            Lifetime = lifeTime;
            Scale = scale;
            BlendStateType = blendStateType ?? BlendStateID.Additive;
            HardTex = hardTex;
            GlowCenter = glowCenter;
        }

        public override void Update()
        {
            Scale *= 0.93f;
            DrawColor = Color.Lerp(InitColor, InitColor * 0.2f, (float)Math.Pow(LifetimeRatio, 30));
            Velocity *= 0.95f;
        }
        public override void Draw(SpriteBatch spriteBatch)
        {
            Texture2D texture = HardTex ? LuxTexture.Particle_ShinyOrbHard.Value : LuxTexture.Particle_ShinyOrb.Value;
            spriteBatch.Draw(texture, Position - Main.screenPosition, null, DrawColor, Rotation, texture.Size() * 0.5f, Scale, 0, 0f);
            if (GlowCenter)
                spriteBatch.Draw(texture, Position - Main.screenPosition, null, Color.White, Rotation, texture.Size() * 0.5f, Scale * 0.5f, 0, 0f);
        }
    }
}
