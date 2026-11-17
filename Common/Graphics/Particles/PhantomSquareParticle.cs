using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Luxcinder.Core.ParticleSystem;

namespace Luxcinder.Common.Graphics.Particles
{
    public class PhantomSquareParticle : BaseParticle
    {
        public override int UseBlendStateID => BlendStateID.Additive;
        private readonly Color _initColor;

        public PhantomSquareParticle(Vector2 position, Vector2 velocity, Color color, int lifeTime, float sizePx)
        {
            Position = position;
            Velocity = velocity;
            DrawColor = _initColor = color;
            Lifetime = lifeTime;
            Scale = sizePx;
        }

        public override void Update()
        {
            float fade = LifetimeRatio > 0.7f ? (1f - LifetimeRatio) / 0.3f : 1f;
            float k = 0.6f * fade;
            DrawColor = new Color((int)(_initColor.R * k), (int)(_initColor.G * k), (int)(_initColor.B * k), 255);
        }

        public override void Draw(SpriteBatch spriteBatch)
        {
            var size = (int)Scale;
            var screenPos = Position - Main.screenPosition;
            spriteBatch.Draw(TextureAssets.MagicPixel.Value,
                new Rectangle((int)(screenPos.X - size * 0.5f), (int)(screenPos.Y - size * 0.5f), size, size),
                DrawColor);
        }
    }
}

// 幽花酱ruaaaaaaaaaaa！！！！
