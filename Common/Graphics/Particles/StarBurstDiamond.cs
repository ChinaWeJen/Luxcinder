using Luxcinder.Assets.Register;
using Luxcinder.Core.ParticleSystem;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Luxcinder.Common.Graphics.Particles
{
    public class StarBurstDiamond : BaseParticle
    {
        public override int UseBlendStateID => BlendStateID.Additive;
        private readonly Vector2 _dir;
        private readonly float _diamondRot;
        private float _progress;

        public StarBurstDiamond(Vector2 position, Vector2 dir, int lifetime = 42)
        {
            Position = position;
            _dir = dir.SafeNormalize(Vector2.UnitX);
            _diamondRot = _dir.ToRotation() + MathHelper.PiOver2;
            Lifetime = lifetime;
            Time = 0;
            Opacity = 1f;
            Scale = 1f;
            DrawColor = Color.White;
        }

        public override void OnSpawn() { }

        public override void Update()
        {
            _progress = MathHelper.Clamp(Time / (float)Lifetime, 0f, 1f);
        }

        public override void Draw(SpriteBatch spriteBatch)
        {
            Texture2D starTex = LuxTexture.Particle_CrossGlow.Value;
            Texture2D diamondTex = LuxTexture.Particle_DiamondBloom.Value;
            if (starTex == null || starTex.IsDisposed) return;

            float progress = MathHelper.Clamp(Time / (float)Lifetime, 0f, 1f);
            float breath = 1f + 0.08f * MathF.Sin(Main.GlobalTimeWrappedHourly * 18f + Position.X * 0.01f);
            float outerScale = MathHelper.Lerp(0.35f, 2.8f, MathF.Pow(progress, 0.55f)) * breath;
            float alpha = MathHelper.Clamp(progress * 1.5f, 0f, 1f) * (1f - progress) * Opacity;

            Vector2 drawPos = Position - Main.screenPosition;

            Vector2 starOrigin = starTex.Size() * 0.5f;
            spriteBatch.Draw(starTex, drawPos, null, new Color(80, 200, 255) * alpha * 0.25f, 0f, starOrigin, outerScale * 1.35f, SpriteEffects.None, 0f);

            if (diamondTex != null && !diamondTex.IsDisposed)
            {
                Vector2 diamondOrigin = diamondTex.Size() * 0.5f;
                float diamondScale = outerScale * 0.52f;
                spriteBatch.Draw(diamondTex, drawPos, null, Color.White * alpha * 0.54f, _diamondRot, diamondOrigin, diamondScale, SpriteEffects.None, 0f);
            }
        }
    }
}
