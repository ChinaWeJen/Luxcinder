using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Assets.Register;
using Luxcinder.Core.Handlers;
using Luxcinder.Core.ParticleSystem;

namespace Luxcinder.Common.Graphics.Particles
{
    public class CrossGlow : BaseParticle
    {
        public override int UseBlendStateID => BlendStateID.Additive;
        public float BeginScale;
        public SpriteEffects se = SpriteEffects.None;
        public bool UseBoomLight = false;
        public bool UseFadeIn = true;
        public int BlendstateID;
        public CrossGlow(Vector2 position, Color color, int lifetime, float scale, float opacity, bool useFadeIn = true)
        {
            Position = position;
            DrawColor = color;
            Lifetime = lifetime;
            Opacity = opacity;
            Scale = scale;
            BeginScale = scale;
            UseFadeIn = useFadeIn;
        }
        public override void OnSpawn()
        {
            if (Main.rand.NextBool())
                se = SpriteEffects.FlipHorizontally;

            if (UseFadeIn)
                Scale = BeginScale;
        }
        public override void Update()
        {
            if (LifetimeRatio < 0.5f)
            {
                if (UseFadeIn)
                    Scale = MathHelper.Lerp(0f, BeginScale, EasingHandler.EaseOutCubic(LifetimeRatio * 2));
            }
            else
            {
                float progress = LifetimeRatio - 0.5f;
                Scale = MathHelper.Lerp(BeginScale, 0f, EasingHandler.EaseOutCubic(progress * 2));
            }
        }
        // 这里采样没有问题，他贴图就是这样
        public override void Draw(SpriteBatch spriteBatch)
        {
            Texture2D texture = LuxTexture.Particle_CrossGlow.Value;
            spriteBatch.Draw(texture, Position - Main.screenPosition, null, DrawColor * Opacity, Rotation, texture.Size() / 2, Scale, se, 0f);
        }
    }
}
