using Luxcinder.Assets.Register;
using Luxcinder.Core.ParticleSystem;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Luxcinder.Common.Graphics.Particles
{
    /// <summary>
    /// 源灵星尘：检视演出消散用。每帧把当前风力（Main.WindForVisuals = windSpeedCurrent）
    /// 叠进横向速度 → 随风飘散；略带上浮与阻力，逐渐缩小淡出。
    /// 管理器（BaseParticleManager）负责 Position += Velocity 与 Time++，这里只管物理与外观。
    /// </summary>
    public class StarDustParticle : BaseParticle
    {
        public Color InitColor;
        private readonly float _shrink;

        public StarDustParticle(Vector2 position, Vector2 velocity, Color color, int lifeTime, float scale, float shrink = 0.984f)
        {
            Position = position;
            Velocity = velocity;
            DrawColor = InitColor = color;
            Lifetime = lifeTime;
            Scale = scale;
            _shrink = shrink;
        }

        public override void Update()
        {
            Velocity.X += Main.WindForVisuals * 0.045f; // 随风飘散
            Velocity.Y -= 0.010f;                        // 轻微上浮
            Velocity *= 0.984f;                          // 阻力
            Scale *= _shrink;
            Opacity = 1f - LifetimeRatio;                // 线性淡出
            DrawColor = Color.Lerp(InitColor, InitColor * 0.4f, LifetimeRatio);
        }

        public override void Draw(SpriteBatch spriteBatch)
        {
            Texture2D tex = LuxTexture.Particle_ShinyOrb.Value;
            Vector2 drawPos = Position - Main.screenPosition;
            Vector2 origin = tex.Size() * 0.5f;
            spriteBatch.Draw(tex, drawPos, null, DrawColor * Opacity, Rotation, origin, Scale, SpriteEffects.None, 0f);
            spriteBatch.Draw(tex, drawPos, null, Color.White * (Opacity * 0.6f), Rotation, origin, Scale * 0.45f, SpriteEffects.None, 0f);
        }
    }
}
