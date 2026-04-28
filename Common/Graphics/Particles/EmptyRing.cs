using Luxcinder.Assets.Register;
using Luxcinder.Core.ParticleSystem;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace HJScarletRework.Graphics.Particles
{
    public class EmptyRing : BaseParticle
    {
        public override string Texture => LuxTexture.InvisAsset.Path;
        private int SetBlendState;
        private bool AltRing;
        private bool FadeIn;
        private float TargetScale;
        public override int UseBlendStateID => SetBlendState;
        public EmptyRing(Vector2 position, Vector2 velocity, Color color, int lifeTime, float scale, float opacity, int? blendState = null, bool altRing = false, bool fadeIn = false)
        {
            Position = position;
            Velocity = velocity;
            DrawColor = color;
            Lifetime = lifeTime;
            Scale = TargetScale = scale;
            SetBlendState = blendState ?? BlendStateID.Additive;
            AltRing = altRing;
            Opacity = opacity;
            FadeIn = fadeIn;
        }
        public override void OnSpawn()
        {
            if (FadeIn)
                Scale = 0;
        }
        public override void Update()
        {
            Velocity *= 0.97f;
            if (Time > (int)(Lifetime * 0.75f))
            {
                Scale = MathHelper.Lerp(Scale, 0f, 0.15f);
                Opacity *= 0.99f;
            }
            else if (FadeIn)
                Scale = MathHelper.Lerp(Scale, TargetScale, 0.2f);
        }
        public override void Draw(SpriteBatch spriteBatch)
        {
            Texture2D texture = AltRing ? LuxTexture.Particle_RingHard.Value : LuxTexture.Particle_Ring.Value;
            spriteBatch.Draw(texture, Position - Main.screenPosition, null, DrawColor * Opacity, 0, texture.Size() * 0.5f, Scale, 0, 0f);
            base.Draw(spriteBatch);
        }
    }
}
