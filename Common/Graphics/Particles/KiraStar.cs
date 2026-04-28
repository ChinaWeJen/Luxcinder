using Luxcinder.Assets.Register;
using Luxcinder.Core.ParticleSystem;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Luxcinder.Common.Graphics.Particles
{
    public class KiraStar: BaseParticle
    {
        private float BeginScale;
        private int TheBlendStateID;
        private bool FadeIn;
        private float MaxOpacity;
        public override int UseBlendStateID => TheBlendStateID;
        public KiraStar(Vector2 position, Vector2 velocity, Color color, int lifetime, float scale,float opacity, bool fadeIn = false, int? blendstateID = null)
        {
            Position = position;
            Velocity = velocity;
            DrawColor = color; 
            Lifetime = lifetime;
            Opacity = opacity;
            Scale = BeginScale = scale;
            TheBlendStateID = blendstateID ?? BlendStateID.Additive;
            FadeIn = fadeIn;
        }
        public override void OnSpawn()
        {
            MaxOpacity = Opacity;
            Opacity = 0;
        }

        public override void Update()
        {
            if (FadeIn)
            {
                Opacity = MathHelper.Lerp(Opacity, MaxOpacity, 0.2f);
            }
            else
                Opacity = MaxOpacity;
            Velocity *= 0.96f;
            if(LifetimeRatio > 0.8f)
                Scale = MathHelper.Lerp(Scale, 0, 0.2f);
            //太小的情况下直接处死粒子就行了
            if (Scale < BeginScale * 0.15f)
                Time = Lifetime;
        }
        public override void Draw(SpriteBatch spriteBatch)
        {
            Texture2D star = LuxTexture.Particle_KiraStar.Value;
            Vector2 drawPos = Position - Main.screenPosition;

            spriteBatch.Draw(star, drawPos, null, DrawColor * Opacity, 0, star.Size()/2, Scale, SpriteEffects.None, 0);
        }
    }
}
